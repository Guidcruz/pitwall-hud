using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>Nível de TC do Inputs (docs/04 §4, docs/05 §5.21): regulagem arredondada e a regra da pílula.</summary>
public class TractionControlTests
{
    [Theory]
    [InlineData(3.0, 3)]
    [InlineData(4.0, 4)]
    [InlineData(2.4, 2)]
    [InlineData(2.5, 3)]
    [InlineData(2.6, 3)]
    [InlineData(2.9999999, 3)]
    [InlineData(1.0, 1)]
    [InlineData(0.6, 1)]
    [InlineData(0.4, 0)]
    [InlineData(0.0, 0)]
    [InlineData(-1.0, 0)]
    [InlineData(250.0, TractionControl.MaxLevel)]
    public void Level_rounds_the_setting(double setting, int expected) =>
        TractionControl.Level(setting).Should().Be(expected);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Level_is_null_for_a_non_number(double setting) =>
        TractionControl.Level(setting).Should().BeNull();

    [Fact]
    public void Level_is_null_without_traction_control() =>
        TractionControl.Level(null).Should().BeNull("a variável não existe nesse carro");

    [Theory]
    [InlineData(3, true, "3")]
    [InlineData(1, true, "1")]
    [InlineData(12, true, "12")]
    [InlineData(0, false, TractionControl.OffMark)]
    [InlineData(null, false, TractionControl.OffMark)]
    public void Pill_shows_the_level_or_dark_with_the_mark(int? level, bool on, string text)
    {
        TractionControl.IsOn(level).Should().Be(on);
        TractionControl.LevelText(level).Should().Be(text);
    }

    [Theory]
    [InlineData(3.0, true, "3")]
    [InlineData(2.5, true, "3")]
    [InlineData(0.4, false, TractionControl.OffMark)]
    public void From_setting_to_pill(double setting, bool on, string text)
    {
        var level = TractionControl.Level(setting);
        TractionControl.IsOn(level).Should().Be(on);
        TractionControl.LevelText(level).Should().Be(text);
    }
}
