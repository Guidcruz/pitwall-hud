using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Inputs;
using PitWall.Overlays.Preview;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>Pílula do nível de TC no Inputs (docs/04 §4): o número com o TC ligado, apagada com o X.</summary>
public class InputsTractionControlTests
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

    [Fact]
    public void Pill_follows_the_level_and_keeps_the_text_while_it_does_not_change()
    {
        var game = new Game();
        var vm = new InputsViewModel(new Live(game), () => new InputsSettings(), () => new UnitSettings());
        var baseSnap = SampleRace.Race().Snapshot;
        var seq = 0L;
        void Frame(int? level)
        {
            game.Latest = baseSnap with { Sequence = ++seq, Player = baseSnap.Player with { TractionControlLevel = level } };
            vm.Update().Should().BeTrue();
        }

        Frame(3);
        vm.TractionControlOn.Should().BeTrue();
        vm.TractionControlLevel.Should().Be("3");
        var three = vm.TractionControlLevel;

        Frame(3);
        vm.TractionControlLevel.Should().BeSameAs(three, "o nível não mudou: o texto não é refeito");

        Frame(4);
        vm.TractionControlOn.Should().BeTrue();
        vm.TractionControlLevel.Should().Be("4");

        Frame(0);
        vm.TractionControlOn.Should().BeFalse("TC desligado");
        vm.TractionControlLevel.Should().Be(TractionControl.OffMark);

        Frame(null);
        vm.TractionControlOn.Should().BeFalse("carro sem TC");
        vm.TractionControlLevel.Should().Be(TractionControl.OffMark);
    }

    [Fact]
    public void Sample_race_shows_the_level() =>
        SampleRace.Race().Snapshot.Player.TractionControlLevel.Should().Be(3);
}
