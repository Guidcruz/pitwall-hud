using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>
/// Radar "com carro chegando" (docs/05 §5.16, L.16): os carros em volta para o desenho, a distância do mais perto, a
/// folga 15/20 m e a espera de 2 s, com os exemplos do docs/05. Pista de 5 km: 0,001 da volta = 5 m.
/// </summary>
public class RadarApproachTests
{
    private static readonly VisibilitySettings Defaults = new();

    private static RaceSnapshot Snap(double myPct, NearbyCars nearby, params CarState[] others) =>
        Snap(Car(0, pct: myPct), nearby, 5, others);

    private static RaceSnapshot Snap(CarState me, NearbyCars nearby, double trackKm, params CarState[] others)
    {
        var s = Snapshot(100, Session() with { TrackLengthKm = trackKm }, SessionPhase.Racing, [me, .. others]);
        return s with { Player = s.Player with { NearbyCars = nearby } };
    }

    [Theory]
    [InlineData(2, 10, 15)]
    [InlineData(3, 15, 20)]
    [InlineData(5, 25, 30)]
    public void Distance_choices_in_meters(int cars, double enter, double exit)
    {
        Radar.ApproachMeters(cars).Should().Be(enter);
        Radar.ApproachExitMeters(cars).Should().Be(exit);
    }

    [Fact]
    public void Around_has_the_car_alongside_then_the_nearest_behind_and_ahead()
    {
        // Você em 0,5; o #3 à esquerda 3 m à frente; atrás o #4 a 11 m e o #6 a 15 m; à frente o #5 a 12 m.
        var snap = Snap(0.5, NearbyCars.Left,
            Car(3, pct: 0.5006), Car(4, pct: 0.4978), Car(5, pct: 0.5024), Car(6, pct: 0.4970));
        var output = new RadarCar[4];
        var n = Radar.Around(snap, 20, output);

        n.Should().Be(3);
        output[0].Should().Be(new RadarCar(3, RadarSide.Left, output[0].OffsetMeters));
        output[0].OffsetMeters.Should().BeApproximately(3, 1e-6);
        output[1].CarIdx.Should().Be(4);
        output[1].Side.Should().Be(RadarSide.None, "o jogo só diz o lado de quem está ao lado");
        output[1].OffsetMeters.Should().BeApproximately(-11, 1e-6);
        output[2].CarIdx.Should().Be(5);
        output[2].Side.Should().Be(RadarSide.None);
        output[2].OffsetMeters.Should().BeApproximately(12, 1e-6);
    }

    [Fact]
    public void Around_counts_the_turn_of_the_finish_line()
    {
        // Você em 0,999: o carro em 0,002 está 15 m à frente (0,003 da volta) e o de 0,997, 10 m atrás.
        var snap = Snap(0.999, NearbyCars.Clear, Car(1, pct: 0.002), Car(2, pct: 0.997));
        var output = new RadarCar[4];
        Radar.Around(snap, 20, output).Should().Be(2);
        output[0].CarIdx.Should().Be(2);
        output[0].OffsetMeters.Should().BeApproximately(-10, 1e-6);
        output[1].CarIdx.Should().Be(1);
        output[1].OffsetMeters.Should().BeApproximately(15, 1e-6);
        Radar.NearestMeters(snap).Should().BeApproximately(10, 1e-6);
    }

    [Fact]
    public void Leaves_out_cars_in_the_pits_out_of_the_world_without_position_or_beyond_the_range()
    {
        var snap = Snap(0.5, NearbyCars.Clear,
            Car(1, pct: 0.4990, onPitRoad: true),
            Car(2, pct: 0.5010, surface: TrackSurface.NotInWorld),
            Car(3, pct: -1),
            Car(4, pct: 0.5042),
            Car(5, pct: 0.4955));
        var output = new RadarCar[4];
        // O #4 está a 21 m e o #5 a 22,5 m: fora dos 20 m.
        Radar.Around(snap, 20, output).Should().Be(0);
        Radar.NearestMeters(snap).Should().BeApproximately(21, 1e-6);
    }

    [Fact]
    public void In_the_pit_lane_or_without_the_track_length_only_alongside_counts()
    {
        var output = new RadarCar[4];
        var inPits = Snap(Car(0, pct: 0.5, onPitRoad: true), NearbyCars.Clear, 5, Car(1, pct: 0.4980));
        Radar.CanMeasureApproach(inPits).Should().BeFalse();
        Radar.Around(inPits, 20, output).Should().Be(0);
        Radar.NearestMeters(inPits).Should().Be(double.PositiveInfinity);

        var noLength = Snap(Car(0, pct: 0.5), NearbyCars.Clear, 0, Car(1, pct: 0.4980));
        Radar.CanMeasureApproach(noLength).Should().BeFalse();
        Radar.NearestMeters(noLength).Should().Be(double.PositiveInfinity);
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, noLength,
            requiresDriving: true, appear: RadarAppear.CarsApproaching, approachMeters: 15).Should().BeFalse("sem o comprimento, vale o \"com carro ao lado\"");
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected,
            noLength with { Player = noLength.Player with { NearbyCars = NearbyCars.Right } },
            requiresDriving: true, appear: RadarAppear.CarsApproaching, approachMeters: 15).Should().BeTrue();
    }

    [Fact]
    public void Two_cars_on_one_side_fill_the_output_without_the_ones_behind_and_ahead()
    {
        var snap = Snap(0.5, NearbyCars.TwoRight, Car(1, pct: 0.5004), Car(2, pct: 0.4994), Car(3, pct: 0.4980));
        var output = new RadarCar[2];
        Radar.Around(snap, 20, output).Should().Be(2);
        output[0].Side.Should().Be(RadarSide.Right);
        output[1].Side.Should().Be(RadarSide.Right);
    }

    [Theory]
    [InlineData(0.4970, true)]  // 15 m atrás: a borda conta
    [InlineData(0.4969, false)] // 15,5 m
    [InlineData(0.5030, true)]  // 15 m à frente
    public void Shows_with_a_car_up_to_the_distance(double pct, bool expected)
    {
        var snap = Snap(0.5, NearbyCars.Clear, Car(1, pct: pct));
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, snap,
            requiresDriving: true, appear: RadarAppear.CarsApproaching, approachMeters: Radar.ApproachMeters(3)).Should().Be(expected);
    }

    [Fact]
    public void Enters_at_15_leaves_above_20_and_hides_2_seconds_later()
    {
        var hold = new ApproachHold();
        var enter = Radar.ApproachMeters(3);
        bool At(double meters, double now)
        {
            var snap = Snap(0.5, NearbyCars.Clear, Car(1, pct: 0.5 - meters / 5000));
            var rule = VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, snap,
                requiresDriving: true, appear: RadarAppear.CarsApproaching, approachMeters: hold.Threshold(enter));
            return hold.Apply(rule, now);
        }

        At(18, 0).Should().BeFalse("18 m ainda não entra");
        At(15, 1).Should().BeTrue("entra a 15 m");
        At(19, 2).Should().BeTrue("com carro dentro, só sai acima de 20 m");
        At(20, 3).Should().BeTrue("20 m ainda está dentro");
        At(21, 4).Should().BeTrue("saiu, mas espera 2 s");
        At(18, 4.5).Should().BeTrue("1,5 s depois do último quadro dentro");
        At(18, 5.5).Should().BeFalse("2 s depois some, e 18 m não entra de novo");
        At(15, 6).Should().BeTrue();
    }

    [Fact]
    public void Reset_drops_the_margin_and_the_wait()
    {
        // A troca de perfil (OverlayManager.ReloadProfile) zera a folga e a espera: o perfil novo não herda os 20 m nem
        // os 2 s do anterior.
        var hold = new ApproachHold();
        hold.Apply(true, 10).Should().BeTrue();
        hold.Threshold(15).Should().Be(20);

        hold.Reset();
        hold.Threshold(15).Should().Be(15);
        hold.Apply(false, 10.5).Should().BeFalse("sem a espera de 2 s");
    }

    [Fact]
    public void Car_alongside_shows_even_far_by_position()
    {
        var snap = Snap(0.5, NearbyCars.Left, Car(1, pct: 0.6));
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, snap,
            requiresDriving: true, appear: RadarAppear.CarsApproaching, approachMeters: 15).Should().BeTrue();
    }

    [Fact]
    public void Around_and_nearest_do_not_allocate()
    {
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var cars = Enumerable.Range(1, 31).Select(i => Car(i, pct: (0.5 + i * 0.0011) % 1)).ToArray();
            var snap = Snap(0.5, NearbyCars.LeftAndRight, cars);
            var output = new RadarCar[4];
            _ = Radar.Around(snap, 20, output);
            _ = Radar.NearestMeters(snap);
            return () =>
            {
                var sum = 0.0;
                for (var i = 0; i < 10_000; i++)
                {
                    sum += Radar.Around(snap, 20, output);
                    sum += Radar.NearestMeters(snap);
                }
                if (sum <= 0)
                    throw new InvalidOperationException("o Radar não achou ninguém");
            };
        });
        bytes.Should().Be(0, "o Radar roda a 30 Hz e a regra de visibilidade a 10 Hz (regra 6)");
    }
}
