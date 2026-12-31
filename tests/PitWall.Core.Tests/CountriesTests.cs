using PitWall.Core.Formatting;

namespace PitWall.Core.Tests;

public class CountriesTests
{
    [Theory]
    [InlineData("Brazil", "BRA")]
    [InlineData("brazil", "BRA")]
    [InlineData("Germany", "DEU")]
    [InlineData("United Kingdom", "GBR")]
    [InlineData("Great Britain", "GBR")]
    [InlineData("Netherlands", "NLD")]
    [InlineData("Czech Republic", "CZE")]
    [InlineData("BR", "BRA")]
    [InlineData("ARG", "ARG")]
    public void Name_or_code_becomes_three_letters(string input, string expected)
    {
        Countries.Alpha3(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("None")]
    [InlineData("Atlantic")]
    public void Unknown_is_null(string? input)
    {
        Countries.Alpha3(input).Should().BeNull();
    }
}
