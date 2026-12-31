using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

public class IRatingEstimatorTests
{
    // Grid fictício de 10 (docs/10), em ordem de chegada.
    private static readonly double[] Grid = [3200, 2900, 2750, 2600, 2412, 2300, 2100, 1950, 1700, 1400];

    private static double[] Estimate(double[] ratings)
    {
        var deltas = new double[ratings.Length];
        IRatingEstimator.Estimate(ratings, deltas);
        return deltas;
    }

    [Fact]
    public void Sum_of_changes_is_about_zero()
    {
        // O "fudge" da fórmula deixa a soma um pouco diferente de zero; fica bem abaixo de 1 iR por piloto.
        Estimate(Grid).Sum().Should().BeInRange(-Grid.Length, Grid.Length);
    }

    [Fact]
    public void Winner_gains_and_last_loses()
    {
        var d = Estimate(Grid);
        d[0].Should().BePositive();
        d[^1].Should().BeNegative();
    }

    [Fact]
    public void Equal_ratings_reward_better_positions()
    {
        var d = Estimate([2000, 2000, 2000, 2000, 2000, 2000]);
        d.Should().BeInDescendingOrder();
        d[0].Should().BePositive();
        d[^1].Should().BeNegative();
    }

    [Fact]
    public void Beating_stronger_drivers_gains_more()
    {
        // Mesmo resultado (venceu de 4), mas contra um grid mais forte.
        var weak = Estimate([2000, 1500, 1500, 1500, 1500])[0];
        var strong = Estimate([2000, 2500, 2500, 2500, 2500])[0];
        strong.Should().BeGreaterThan(weak);
    }

    [Fact]
    public void Two_equal_drivers()
    {
        // Esperado de cada um = 0,5. 1º: (2−1−0,5−0)·100 = 50. 2º: (2−2−0,5+0,01)·100 = −49.
        var d = Estimate([2000, 2000]);
        d[0].Should().BeApproximately(50, 1e-9);
        d[1].Should().BeApproximately(-49, 1e-9);
    }

    [Fact]
    public void Sof_of_equal_ratings_is_that_rating()
    {
        IRatingEstimator.StrengthOfField([2000, 2000, 2000, 2000]).Should().BeApproximately(2000, 1e-9);
    }

    [Fact]
    public void Sof_is_below_the_average_and_is_zero_when_empty()
    {
        // BR1·ln(2 / (e^(−1000/BR1) + e^(−3000/BR1))) ≈ 1790: a fórmula pesa mais os ratings menores.
        var sof = IRatingEstimator.StrengthOfField([1000, 3000]);
        sof.Should().BeApproximately(1790, 1);
        IRatingEstimator.StrengthOfField([]).Should().Be(0);
    }
}
