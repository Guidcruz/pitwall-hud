using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tests;
using PitWall.Core.Tracking;
using PitWall.Overlays.Inputs;
using PitWall.Overlays.Preview;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Barra de RPM do Inputs (docs/04 §4, docs/05 §5.22): aparece só com as luzes de troca do carro, muda de cor pelo
/// estado e, a 60 Hz, não aloca (o ViewModel e o que a View escreve nos elementos).
/// </summary>
public class InputsRpmBarTests
{
    private sealed class Game : ITelemetryConnector
    {
        public string GameId => "game";
        public string GameName => "Game";
        public ConnectorCapabilities Capabilities => ConnectorCapabilities.None;
        public ConnectionState State => ConnectionState.Connected;
        public RaceSnapshot? Latest { get; set; }
        public double UpdateRateHz => 60;
        public event EventHandler<RaceSnapshot>? SnapshotReady { add { } remove { } }
        public event EventHandler<ConnectionState>? StateChanged { add { } remove { } }
        public void Start() { }
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class Live(Game game) : ITelemetrySource
    {
        public ITelemetryConnector Current => game;
        public TrackingSnapshot Tracking => TrackingSnapshot.Empty;
        public LapHistory PlayerLaps => LapHistory.Empty;
        public TempTrend? TrackTempTrend => null;
        public double? FuelPerLapEstimate => null;
        public DeltaReferenceTimes DeltaReferenceTimes => DeltaReferenceTimes.Empty;
        public DeltaSectors DeltaSectors => DeltaSectors.Empty;
        public TrackMap? TrackMap => null;
        public SectorTimes SectorTimes => Core.Tracking.SectorTimes.Empty;
    }

    /// <summary>A corrida de exemplo com a Mercedes-AMG GT3 de Oulton Park (ou sem luzes de troca).</summary>
    private static RaceSnapshot Snapshot(ShiftLightRpm? lights)
    {
        var snap = SampleRace.Race().Snapshot;
        return snap with { Session = snap.Session with { PlayerCar = snap.Session.PlayerCar with { ShiftLights = lights } } };
    }

    private static readonly ShiftLightRpm Mercedes = ShiftLight.Create(1447, 6600, 7200, 7777, 7900)!;

    [Fact]
    public void Bar_follows_the_rpm_and_the_car_lights()
    {
        var game = new Game();
        var settings = new InputsSettings();
        var vm = new InputsViewModel(new Live(game), () => settings, () => new UnitSettings());
        var baseSnap = Snapshot(Mercedes);
        var seq = 0L;
        void Frame(double rpm, double time = 100)
        {
            game.Latest = baseSnap with { Sequence = ++seq, SessionTime = time, Player = baseSnap.Player with { Rpm = rpm } };
            vm.Update().Should().BeTrue();
        }

        Frame(6000);
        vm.ShowRpmBar.Should().BeTrue();
        vm.ShiftLight.Should().Be(ShiftLightState.Normal);
        vm.RpmFraction.Should().BeApproximately(0.705563, 1e-6);
        RpmBarPresenter.BrushFor(vm.ShiftLight, vm.RpmLit).Should().BeSameAs(RpmBarPresenter.Normal);

        Frame(6900);
        vm.ShiftLight.Should().Be(ShiftLightState.Near);
        RpmBarPresenter.BrushFor(vm.ShiftLight, vm.RpmLit).Should().BeSameAs(RpmBarPresenter.Near);

        Frame(7250);
        vm.ShiftLight.Should().Be(ShiftLightState.Shift);
        RpmBarPresenter.BrushFor(vm.ShiftLight, vm.RpmLit).Should().BeSameAs(RpmBarPresenter.Shift);

        Frame(7900, time: 100.0);
        vm.ShiftLight.Should().Be(ShiftLightState.Blink);
        vm.RpmLit.Should().BeTrue();
        vm.RpmFraction.Should().Be(1);
        Frame(7900, time: 100.2);
        vm.RpmLit.Should().BeFalse("o pisca apaga a cada 125 ms");
        RpmBarPresenter.BrushFor(vm.ShiftLight, vm.RpmLit).Should().BeSameAs(RpmBarPresenter.Off);

        // Sem as luzes de troca (o jogo não informou), a barra some: o app não inventa o ponto de troca.
        baseSnap = Snapshot(null);
        Frame(7250);
        vm.ShowRpmBar.Should().BeFalse();

        // Item desligado.
        baseSnap = Snapshot(Mercedes);
        settings = settings with { Items = settings.Items with { RpmBar = false } };
        Frame(7250);
        vm.ShowRpmBar.Should().BeFalse();
    }

    [Fact]
    public void Only_the_wheel_part_has_the_bar()
    {
        var game = new Game { Latest = Snapshot(Mercedes) with { Sequence = 1 } };
        var settings = new InputsSettings { Separate = true };
        var wheel = new InputsViewModel(new Live(game), () => settings, () => new UnitSettings(), InputsPart.Wheel);
        var trace = new InputsViewModel(new Live(game), () => settings, () => new UnitSettings(), InputsPart.Trace);
        wheel.Update();
        trace.Update();
        wheel.ShowRpmBar.Should().BeTrue();
        trace.ShowRpmBar.Should().BeFalse();
    }

    [Theory]
    [InlineData("brake")]
    [InlineData("exit")]
    public void Preview_bar_changes_color(string scenario)
    {
        var scene = SampleRace.Inputs(scenario);
        var lights = scene.Snapshot.Session.PlayerCar.ShiftLights;
        lights.Should().Be(SampleRace.SampleShiftLights);
        var states = Enumerable.Range(0, 120)
            .Select(i => ShiftLight.StateOf(scene.Animate!(i * 0.05, scene.Snapshot).Player.Rpm, lights!))
            .Distinct()
            .ToList();
        states.Should().Contain([ShiftLightState.Near, ShiftLightState.Shift], "a prévia mostra a barra mudando de cor");
    }

    [Fact]
    public void Presenter_reports_only_changes()
    {
        var bar = new RpmBarPresenter();
        bar.NextWidth(0.5).Should().Be(0.5);
        bar.NextWidth(0.5012).Should().BeNull("o mesmo passo de 0,5 %");
        bar.NextWidth(0.51).Should().Be(0.51);
        bar.NextWidth(double.NaN).Should().Be(0.0);
        bar.NextWidth(1.7).Should().Be(1.0);

        bar.NextBrush(ShiftLightState.Near, true).Should().BeSameAs(RpmBarPresenter.Near);
        bar.NextBrush(ShiftLightState.Near, true).Should().BeNull();
        bar.NextBrush(ShiftLightState.Shift, true).Should().BeSameAs(RpmBarPresenter.Shift);
        bar.NextBrush(ShiftLightState.Blink, true).Should().BeNull("o pisca aceso tem a cor da troca");
        bar.NextBrush(ShiftLightState.Blink, false).Should().BeSameAs(RpmBarPresenter.Off);
    }

    [Fact]
    public void Sixty_hz_frames_do_not_allocate()
    {
        var game = new Game();
        var settings = new InputsSettings();
        // As unidades vêm prontas, como no app (as Configurações guardam uma instância): criar uma por quadro alocaria.
        var units = new UnitSettings();
        var vm = new InputsViewModel(new Live(game), () => settings, () => units);
        var bar = new RpmBarPresenter();
        var baseSnap = Snapshot(Mercedes);
        // Vinte segundos a 60 Hz subindo de 4000 a 8000 RPM e voltando, com o pisca no topo. As fotos são montadas
        // antes, cada uma com a sua sequência: no jogo é o conector que as cria (o teto dele fica no
        // SnapshotAllocationTests).
        var frames = Enumerable.Range(0, 1200).Select(i => baseSnap with
        {
            Sequence = i + 1,
            SessionTime = 100 + i / 60.0,
            Player = baseSnap.Player with { Rpm = 4000 + 4000 * Math.Abs(i % 200 - 100) / 100.0 },
        }).ToArray();

        var changes = 0;
        var updates = 0;
        void Step(int i)
        {
            game.Latest = frames[i];
            if (vm.Update())
                updates++;
            if (bar.NextWidth(vm.RpmFraction) is not null)
                changes++;
            if (bar.NextBrush(vm.ShiftLight, vm.RpmLit) is not null)
                changes++;
        }

        for (var i = 0; i < 300; i++)
            Step(i);
        AllocationProbe.EnsureExactCounter();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 300; i < frames.Length; i++)
            Step(i);
        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
        updates.Should().Be(frames.Length, "cada foto é nova");
        changes.Should().BeGreaterThan(500, "a barra mudou de largura e de cor ao longo do teste");
    }
}
