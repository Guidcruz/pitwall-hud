using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tests;
using PitWall.Core.Tracking;
using PitWall.Overlays.Map;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Radar;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Radar "redondo esfumado" e "com carro chegando" (docs/04 §7, L.16): os carros que o desenho recebe, onde ficam no
/// círculo, a alocação por quadro do ViewModel e a borda do Mapa acesa sem traçado (docs/04 §8).
/// </summary>
public class RadarOverlayTests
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

    private static RadarViewModel Radar(Game game, RadarSettings settings) =>
        new(new Live(game), () => settings, () => new RelativeSettings());

    [Fact]
    public void Both_scene_draws_both_sides_and_the_car_coming_from_behind()
    {
        var game = new Game { Latest = SampleRace.Radar("both").Snapshot };
        var vm = Radar(game, new RadarSettings());
        vm.Update().Should().BeTrue();

        var dots = vm.Dots.ToArray();
        dots.Select(d => d.Side).Should().Equal(RadarSide.Left, RadarSide.Right, RadarSide.None);
        // Um de cada lado: o de menor CarIdx (o #3, 2 m à frente) fica à esquerda (docs/05 §5.16).
        dots.Select(d => Math.Round(d.OffsetMeters, 6)).Should().Equal(2, -3, -11);
        (vm.GlowLeft, vm.GlowRight, vm.Alert).Should().Be((true, true, RadarAlert.BothSides));
        vm.ShowWarning.Should().BeFalse("sem texto no padrão");
        (vm.Diameter, vm.PanelWidth).Should().Be((160, 160), "a janela tem o tamanho do círculo");
    }

    [Fact]
    public void Coming_scene_draws_one_car_in_your_lane_without_glow()
    {
        var game = new Game { Latest = SampleRace.Radar("coming").Snapshot };
        var vm = Radar(game, new RadarSettings());
        vm.Update();

        vm.DotCount.Should().Be(1);
        vm.Dots[0].Side.Should().Be(RadarSide.None);
        vm.Dots[0].OffsetMeters.Should().BeApproximately(-11, 1e-6);
        (vm.GlowLeft, vm.GlowRight, vm.Alert).Should().Be((false, false, RadarAlert.None));
        SampleRace.RadarScenarios.Should().Equal("free", "coming", "left", "both");
    }

    [Fact]
    public void Game_alongside_without_a_car_at_8_m_moves_the_nearest_in_your_lane_to_the_side()
    {
        // O jogo diz "à esquerda", mas pela posição o #01 está 11 m atrás (dados atrasados): ele vai para a esquerda, onde
        // está, em vez de aparecer de novo como reserva a 0 m.
        var coming = SampleRace.Radar("coming").Snapshot;
        var game = new Game { Latest = coming with { Player = coming.Player with { NearbyCars = NearbyCars.Left } } };
        var vm = Radar(game, new RadarSettings());
        vm.Update();

        vm.DotCount.Should().Be(1);
        vm.Dots[0].Side.Should().Be(RadarSide.Left);
        vm.Dots[0].OffsetMeters.Should().BeApproximately(-11, 1e-6);

        // Sem ninguém na sua coluna, a reserva de antes: ao lado, a 0 m.
        var free = SampleRace.Radar("free").Snapshot;
        game.Latest = free with { Sequence = free.Sequence + 1, Player = free.Player with { NearbyCars = NearbyCars.Right } };
        vm.Update().Should().BeTrue();
        vm.DotCount.Should().Be(1);
        (vm.Dots[0].Side, vm.Dots[0].OffsetMeters).Should().Be((RadarSide.Right, 0.0));
    }

    /// <summary>A cena "free" com o jogo dizendo <paramref name="nearby"/> e carros postos a tantos metros de você.</summary>
    private static RaceSnapshot Around(NearbyCars nearby, params (string Number, double Meters)[] placed)
    {
        var snap = SampleRace.Radar("free").Snapshot;
        var me = snap.PlayerCar!;
        var trackMeters = snap.Session.TrackLengthKm * 1000;
        var cars = snap.Cars.Select(c => placed.FirstOrDefault(p => p.Number == c.Driver.Number) is { Number: not null } p
            ? c with { LapDistPct = (me.LapDistPct + p.Meters / trackMeters + 1) % 1 }
            : c).ToArray();
        return snap with { Cars = cars, Player = snap.Player with { NearbyCars = nearby } };
    }

    [Theory]
    [InlineData(NearbyCars.LeftAndRight, RadarSide.Left, RadarSide.Right)]
    [InlineData(NearbyCars.TwoLeft, RadarSide.Left, RadarSide.Left)]
    public void Game_alongside_moves_the_car_behind_and_the_one_ahead_without_a_reserve(NearbyCars nearby,
        RadarSide first, RadarSide second)
    {
        // Ninguém a 8 m pela posição; na sua coluna, o #01 11 m atrás e o #3 12 m à frente: o mais perto vai para o
        // primeiro lado e o outro para o segundo, sem carro de reserva.
        var game = new Game { Latest = Around(nearby, ("01", -11), ("3", 12)) };
        var vm = Radar(game, new RadarSettings());
        vm.Update();

        vm.DotCount.Should().Be(2);
        (vm.Dots[0].Side, Math.Round(vm.Dots[0].OffsetMeters, 6)).Should().Be((first, -11.0));
        (vm.Dots[1].Side, Math.Round(vm.Dots[1].OffsetMeters, 6)).Should().Be((second, 12.0));
    }

    [Fact]
    public void A_car_still_coming_beyond_the_entry_distance_does_not_move_to_the_side()
    {
        // O jogo diz "à esquerda"; o #01 está 18 m atrás, além dos 15 m de entrada (3 carros): ele continua na sua
        // coluna, e a reserva entra ao lado, a 0 m.
        var game = new Game { Latest = Around(NearbyCars.Left, ("01", -18)) };
        var vm = Radar(game, new RadarSettings());
        vm.Update();

        vm.DotCount.Should().Be(2);
        (vm.Dots[0].Side, Math.Round(vm.Dots[0].OffsetMeters, 6)).Should().Be((RadarSide.None, -18.0));
        (vm.Dots[1].Side, vm.Dots[1].OffsetMeters).Should().Be((RadarSide.Left, 0.0));
    }

    [Fact]
    public void Nothing_around_does_not_redraw()
    {
        var free = SampleRace.Radar("free").Snapshot;
        var game = new Game { Latest = free };
        var vm = Radar(game, new RadarSettings());
        vm.Update().Should().BeTrue("o primeiro desenho");
        game.Latest = free with { Sequence = free.Sequence + 1 };
        vm.Update().Should().BeFalse("foto nova, o mesmo círculo vazio");
    }

    [Fact]
    public void Side_zones_off_shows_only_the_cars_and_the_warning_text_widens_the_panel()
    {
        var game = new Game { Latest = SampleRace.Radar("left").Snapshot };
        var vm = Radar(game, new RadarSettings { SideZones = false, WarningText = true, Size = RadarSize.Small });
        vm.Update();

        (vm.GlowLeft, vm.GlowRight).Should().Be((false, false));
        vm.Alert.Should().Be(RadarAlert.OneSide);
        vm.ShowWarning.Should().BeTrue();
        (vm.Diameter, vm.PanelWidth).Should().Be((128, RadarViewModel.SideBarsWidth));
    }

    [Fact]
    public void Layout_puts_cars_in_their_lane_and_holds_them_at_the_edge()
    {
        RadarLayout.UnitsPerMeter.Should().BeApproximately(66 / 14.0, 1e-9, "do centro à borda, 14 m");
        RadarLayout.LaneX(RadarSide.Left).Should().Be(44);
        RadarLayout.LaneX(RadarSide.None).Should().Be(66);
        RadarLayout.LaneX(RadarSide.Right).Should().Be(88);

        // Ao lado, 3 m à frente: 14,1 unidades acima do centro.
        RadarLayout.CarY(3, RadarSide.Left).Should().BeApproximately(66 - 3 * 66 / 14.0, 1e-9);
        // Chegando a 11 m: inteiro dentro do círculo; a 20 m, preso na borda por dentro (54,5 do centro).
        RadarLayout.CarY(-11, RadarSide.None).Should().BeApproximately(66 + 11 * 66 / 14.0, 1e-9);
        RadarLayout.CarY(-20, RadarSide.None).Should().Be(66 + 54.5);
        RadarLayout.CarY(25, RadarSide.None).Should().Be(66 - 54.5);
        // O carro ao lado vai até a borda e é cortado pelo círculo.
        RadarLayout.CarY(-20, RadarSide.Right).Should().Be(132);

        RadarLayout.Diameter(RadarSize.Small).Should().Be(128);
        RadarLayout.Diameter(RadarSize.Medium).Should().Be(160);
        RadarLayout.Diameter(RadarSize.Large).Should().Be(200);
    }

    [Fact]
    public void Thirty_hz_frames_do_not_allocate()
    {
        var baseSnap = SampleRace.Radar("free").Snapshot;
        var me = baseSnap.PlayerCar!;
        var trackMeters = baseSnap.Session.TrackLengthKm * 1000;
        // Um carro (o #55) vem de 25 m atrás, emparelha pela direita e vai embora 25 m à frente, ida e volta: 20 s a
        // 60 fotos por segundo. As fotos são montadas antes; no jogo é o conector que as cria.
        var frames = Enumerable.Range(0, 1200).Select(i =>
        {
            var meters = -25 + 50 * Math.Abs(i % 400 - 200) / 200.0;
            var cars = baseSnap.Cars.Select(c => c.Driver.Number == "55"
                ? c with { LapDistPct = (me.LapDistPct + meters / trackMeters + 1) % 1 }
                : c).ToArray();
            var nearby = Math.Abs(meters) <= 4 ? NearbyCars.Right : NearbyCars.Clear;
            return baseSnap with
            {
                Sequence = i + 1,
                SessionTime = 100 + i / 60.0,
                Cars = cars,
                Player = baseSnap.Player with { NearbyCars = nearby },
            };
        }).ToArray();

        var seen = new HashSet<int>();
        var redraws = 0;
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var game = new Game();
            var settings = new RadarSettings();
            var vm = Radar(game, settings);
            // Aquece (JIT, textos de aviso) com a primeira ida e volta, fora da medição.
            redraws = 0;
            for (var i = 0; i < 400; i++)
            {
                game.Latest = frames[i];
                if (vm.Update())
                    redraws++;
                seen.Add(vm.DotCount);
            }
            return () =>
            {
                for (var i = 400; i < frames.Length; i++)
                {
                    game.Latest = frames[i];
                    vm.Update();
                }
            };
        });
        bytes.Should().Be(0);
        seen.Should().Contain([0, 1], "o carro entrou e saiu do desenho");
        // Além dos 20 m, ninguém no desenho: foto nova não redesenha (só a primeira e as do carro em volta).
        redraws.Should().BeGreaterThan(100).And.BeLessThan(400);
    }

    [Fact]
    public void Map_without_a_track_lights_the_border_in_the_chosen_shape()
    {
        var game = new Game { Latest = SampleRace.Radar("left").Snapshot };
        var settings = new TrackMapSettings();
        var map = new TrackMapViewModel(new Live(game), () => settings);
        map.Update().Should().BeTrue();

        map.Map.Should().BeNull("pista sem mapa oficial, antes da primeira volta limpa");
        map.Waiting.Should().BeTrue();
        map.NextTurns.Should().BeFalse();
        map.Round.Should().BeTrue("a forma escolhida já vale, para não mudar quando o traçado chegar");
        map.Sides.Should().Be((1, 0));
        map.Alert.Should().Be(RadarAlert.OneSide);
    }

    [Fact]
    public void Map_without_a_track_and_out_of_the_car_or_in_whole_track_has_no_border()
    {
        var snap = SampleRace.Radar("left").Snapshot;
        var game = new Game { Latest = snap with { Player = snap.Player with { InGarage = true } } };
        var settings = new TrackMapSettings();
        var map = new TrackMapViewModel(new Live(game), () => settings);
        map.Update();
        (map.Round, map.Sides, map.Alert).Should().Be((false, (0, 0), RadarAlert.None));

        game.Latest = snap with { Sequence = snap.Sequence + 1 };
        settings = settings with { View = MapView.WholeTrack };
        map.Update();
        (map.Round, map.Sides, map.Alert).Should().Be((false, (0, 0), RadarAlert.None));

        game.Latest = snap with { Sequence = snap.Sequence + 2 };
        settings = settings with { View = MapView.NextTurns, Shape = MapShape.Rectangle };
        map.Update();
        (map.Round, map.Sides, map.Alert).Should().Be((false, (1, 0), RadarAlert.OneSide), "a retangular acende a barra");
    }
}
