using System.Globalization;
using PitWall.Core.Formatting;

namespace PitWall.Core.Tests;

public class RaceFormatTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en");
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es");

    [Fact]
    public void Lap_time_uses_comma_in_pt_and_es() =>
        (RaceFormat.LapTime(137.5, Pt), RaceFormat.LapTime(137.5, Es), RaceFormat.LapTime(137.5, En))
            .Should().Be(("2:17,500", "2:17,500", "2:17.500"));

    [Theory]
    [InlineData(59.9996, "1:00.000")]
    [InlineData(47.123, "47.123")]
    [InlineData(83.0015, "1:23.002")]
    public void Lap_time_rounds_to_milliseconds(double seconds, string expected) =>
        RaceFormat.LapTime(seconds, En).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(0.0)]
    public void Missing_lap_time_is_a_dash(double? seconds) =>
        RaceFormat.LapTime(seconds, Pt).Should().Be("—");

    [Theory]
    [InlineData(2700.0, "45:00")]
    [InlineData(3723.9, "1:02:03")]
    [InlineData(5.0, "0:05")]
    public void Duration(double seconds, string expected) =>
        RaceFormat.Duration(seconds).Should().Be(expected);

    [Theory]
    [InlineData(2412, "en", "2.4k")]
    [InlineData(2412, "pt-BR", "2,4k")]
    [InlineData(950, "en", "950")]
    [InlineData(10560, "en", "10.6k")]
    public void Thousands(double value, string culture, string expected) =>
        RaceFormat.Thousands(value, CultureInfo.GetCultureInfo(culture)).Should().Be(expected);

    [Theory]
    [InlineData(26.6, "+27")]
    [InlineData(-8.4, "−8")]
    [InlineData(0.3, "0")]
    public void Signed_irating_delta(double value, string expected) =>
        RaceFormat.Signed(value, En).Should().Be(expected);

    [Fact]
    public void Gap_has_sign_and_fixed_decimals()
    {
        RaceFormat.Gap(1.902, 3, Pt).Should().Be("+1,902");
        RaceFormat.Gap(-0.36, 1, En).Should().Be("-0.4");
        RaceFormat.Gap(null, 1, En).Should().Be("—");
        RaceFormat.Gap(1.25, 2, En).Should().Be("+1.25");
        RaceFormat.Gap(1.25, 4, En).Should().Be("+1.2500", "fora de 1 a 3 casas, o formato é montado na hora");
    }

    [Theory]
    // Standings na corrida de Oulton Park (2026-11-14): "+13,312 / +0,993" nas 33 linhas; com 1 casa, "+13,3 / +1,0".
    [InlineData(1, 13.312, "+13,3")]
    [InlineData(1, 0.993, "+1,0")]
    [InlineData(3, 13.312, "+13,312")]
    [InlineData(3, 0.993, "+0,993")]
    [InlineData(0, 13.312, "+13,3")]   // valor estranho num perfil editado à mão: 1 casa
    [InlineData(2, 13.312, "+13,3")]
    [InlineData(5, 13.312, "+13,312")]
    public void Standings_gap_has_one_or_three_decimals(int setting, double gap, string expected) =>
        RaceFormat.Gap(gap, RaceFormat.TableGapDecimals(setting), Pt).Should().Be(expected);
}
