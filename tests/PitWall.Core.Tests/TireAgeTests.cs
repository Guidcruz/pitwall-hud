using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>O pneu laranja no Standings a partir de 30 voltas (docs/05 §5.9; decisão 30 da auditoria de 2026-11-27).</summary>
public class TireAgeTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(12, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(80, true)]
    public void Tire_turns_orange_from_30_laps(int laps, bool old) =>
        TireAge.IsOld(laps).Should().Be(old);

    [Fact]
    public void The_limit_is_30_laps() => TireAge.OldFromLaps.Should().Be(30);
}
