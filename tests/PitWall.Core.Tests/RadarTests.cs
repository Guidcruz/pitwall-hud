using FluentAssertions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using Xunit;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class RadarTests
{
    // Pista de 5 km: 0,001 da volta = 5 m.
    private static RaceSnapshot Snap(NearbyCars nearby, params CarState[] others)
    {
        var me = Car(0, pct: 0.5);
        var s = Snapshot(100, Session() with { TrackLengthKm = 5 }, SessionPhase.Racing, [me, .. others]);
        return s with { Player = s.Player with { NearbyCars = nearby } };
    }

    [Theory]
    [InlineData(NearbyCars.Clear, 0, 0)]
    [InlineData(NearbyCars.Left, 1, 0)]
    [InlineData(NearbyCars.LeftAndRight, 1, 1)]
    [InlineData(NearbyCars.TwoRight, 0, 2)]
    public void Sides_come_from_the_game(NearbyCars nearby, int left, int right) =>
        Radar.Sides(nearby).Should().Be((left, right));

    [Fact]
    public void Car_on_the_left_is_the_nearest_one_with_its_offset()
    {
        var snap = Snap(NearbyCars.Left, Car(3, pct: 0.5006), Car(4, pct: 0.5012), Car(5, pct: 0.7));
        var output = new RadarCar[4];
        var n = Radar.Alongside(snap, output);
        n.Should().Be(1);
        output[0].CarIdx.Should().Be(3);
        output[0].Left.Should().BeTrue();
        output[0].OffsetMeters.Should().BeApproximately(3, 1e-6);
    }

    [Fact]
    public void One_each_side_keeps_a_stable_order()
    {
        var output = new RadarCar[4];
        var a = Snap(NearbyCars.LeftAndRight, Car(9, pct: 0.4996), Car(2, pct: 0.5002));
        Radar.Alongside(a, output).Should().Be(2);
        output[0].Should().Be(new RadarCar(2, RadarSide.Left, output[0].OffsetMeters));
        output[1].CarIdx.Should().Be(9);
        output[1].Left.Should().BeFalse();
        output[1].OffsetMeters.Should().BeApproximately(-2, 1e-6);

        // Mesmo quando o carro 9 fica mais perto, cada um continua do seu lado.
        var b = Snap(NearbyCars.LeftAndRight, Car(9, pct: 0.5001), Car(2, pct: 0.5008));
        Radar.Alongside(b, output);
        output[0].CarIdx.Should().Be(2);
        output[1].CarIdx.Should().Be(9);
    }

    [Fact]
    public void Ignores_far_cars_cars_in_the_pits_and_wraps_the_line()
    {
        var output = new RadarCar[4];
        var me = Car(0, pct: 0.9995);
        var s = Snapshot(100, Session() with { TrackLengthKm = 5 }, SessionPhase.Racing,
            me, Car(1, pct: 0.0003), Car(2, pct: 0.9997, onPitRoad: true), Car(3, pct: 0.98));
        s = s with { Player = s.Player with { NearbyCars = NearbyCars.TwoRight } };
        Radar.Alongside(s, output).Should().Be(1);
        output[0].CarIdx.Should().Be(1);
        output[0].OffsetMeters.Should().BeApproximately(4, 1e-6);
        output[0].Left.Should().BeFalse();
    }
}
