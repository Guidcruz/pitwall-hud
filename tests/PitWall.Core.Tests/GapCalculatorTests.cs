using PitWall.Core.Calc;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class GapCalculatorTests
{
    private static GapInfo[] Compute(bool countLaps, params Model.CarState[] cars)
    {
        var result = new GapInfo[cars.Length];
        GapCalculator.Compute(cars, countLaps, result);
        return result;
    }

    [Fact]
    public void Laps_behind_example_from_docs()
    {
        // docs/10: líder 50 voltas + 0,1; A 49 + 0,2 (0,9 volta atrás → segundos); B 48 + 0,05 (2,05 → "+2L").
        var r = Compute(true,
            Car(1, position: 1, lapCompleted: 50, pct: 0.1, gap: 0),
            Car(2, position: 2, lapCompleted: 49, pct: 0.2, gap: 120.5),
            Car(3, position: 3, lapCompleted: 48, pct: 0.05, gap: 255.0));

        r[0].IsLeader.Should().BeTrue();
        r[1].LapsBehind.Should().Be(0);
        r[1].GapSec.Should().BeApproximately(120.5, 1e-9);
        r[2].LapsBehind.Should().Be(2);
        r[2].IntervalLaps.Should().Be(1, "B está 1,15 volta atrás de A");
    }

    [Fact]
    public void Gap_is_to_the_class_leader_and_interval_to_the_car_ahead()
    {
        // Gaps do jogo são para o líder geral; na classe GT3 o líder geral é outro carro.
        var r = Compute(true,
            Car(5, position: 4, classPosition: 1, gap: 30.0),
            Car(7, position: 6, classPosition: 2, gap: 31.902),
            Car(9, position: 9, classPosition: 3, gap: 42.46));

        r[1].GapSec.Should().BeApproximately(1.902, 1e-9);
        r[2].GapSec.Should().BeApproximately(12.46, 1e-9);
        r[2].IntervalSec.Should().BeApproximately(10.558, 1e-9);
        r[0].IntervalSec.Should().BeNull("o líder não tem intervalo");
    }

    [Fact]
    public void Practice_does_not_count_laps()
    {
        var r = Compute(false,
            Car(1, position: 1, lapCompleted: 12, gap: 0),
            Car(2, position: 2, lapCompleted: 3, gap: 0.021));

        r[1].LapsBehind.Should().Be(0);
        r[1].GapSec.Should().BeApproximately(0.021, 1e-9);
    }

    [Fact]
    public void Car_without_position_has_no_gap()
    {
        var r = Compute(true,
            Car(1, position: 1, gap: 0),
            Car(2, position: 0, classPosition: 0, gap: null));

        r[1].GapSec.Should().BeNull();
        r[1].IntervalSec.Should().BeNull();
    }

    [Fact]
    public void Nobody_is_leader_without_a_position()
    {
        // Volta de saída num treino (visto no jogo): o único carro ainda não tem posição.
        var r = Compute(false, Car(1, position: 0, classPosition: 0, gap: null));
        r[0].IsLeader.Should().BeFalse();
        r[0].GapSec.Should().BeNull();
    }

    [Fact]
    public void Disconnected_car_with_negative_pct_uses_completed_laps()
    {
        var leader = Car(1, lapCompleted: 20, pct: 0.5);
        var dc = Car(2, lapCompleted: 17, pct: -1);
        GapCalculator.LapsBetween(leader, dc).Should().Be(3);
    }
}
