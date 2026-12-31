using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>Carro próximo no Mapa (docs/05 §5.15): distância pela pista com a virada da linha, até 8 % da volta.</summary>
public class MapProximityTests
{
    [Fact]
    public void Across_the_line_is_near()
    {
        // 0,97 e 0,02: 0,05 pela linha de chegada.
        MapProximity.Distance(0.97, 0.02).Should().BeApproximately(0.05, 1e-9);
        MapProximity.IsNear(0.97, 0.02).Should().BeTrue();
        MapProximity.IsNear(0.02, 0.97).Should().BeTrue();
    }

    [Fact]
    public void Too_far_across_the_line_is_not_near()
    {
        // 0,92 e 0,04: 0,12.
        MapProximity.Distance(0.92, 0.04).Should().BeApproximately(0.12, 1e-9);
        MapProximity.IsNear(0.92, 0.04).Should().BeFalse();
        MapProximity.IsNear(0.04, 0.92).Should().BeFalse();
    }

    [Fact]
    public void Border_at_eight_percent_is_included()
    {
        MapProximity.NearPct.Should().Be(0.08);
        MapProximity.IsNear(0.08, 0.0).Should().BeTrue();
        MapProximity.IsNear(0.0, 0.08).Should().BeTrue();
        MapProximity.IsNear(0.0801, 0.0).Should().BeFalse();
        // Pelo outro lado da linha: 0,92 e 0,00 ficam a 0,08.
        MapProximity.IsNear(0.92, 0.0).Should().BeTrue();
        MapProximity.IsNear(0.9199, 0.0).Should().BeFalse();
    }

    [Fact]
    public void Same_side_of_the_line_uses_the_plain_difference()
    {
        MapProximity.Distance(0.50, 0.45).Should().BeApproximately(0.05, 1e-9);
        MapProximity.IsNear(0.50, 0.45).Should().BeTrue();
        MapProximity.IsNear(0.50, 0.40).Should().BeFalse();
    }

    [Fact]
    public void Invalid_position_counts_as_near_like_the_old_filter()
    {
        // O filtro antigo só escondia o carro com "distância > 0,08"; com NaN a comparação é falsa e ele aparecia.
        MapProximity.IsNear(double.NaN, 0.5).Should().BeTrue();
    }
}
