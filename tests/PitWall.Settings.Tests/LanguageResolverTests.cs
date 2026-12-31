using System.Globalization;
using PitWall.Settings;

namespace PitWall.Settings.Tests;

public class LanguageResolverTests
{
    [Theory]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("es-MX", "es")]
    [InlineData("es-ES", "es")]
    [InlineData("en-US", "en")]
    [InlineData("de-DE", "en")]
    [InlineData("ja-JP", "en")]
    public void Auto_follows_windows_language(string windows, string expected)
    {
        LanguageResolver.Resolve(AppLanguage.Auto, CultureInfo.GetCultureInfo(windows))
            .Name.Should().Be(expected);
    }

    [Theory]
    [InlineData(AppLanguage.Portuguese, "pt-BR")]
    [InlineData(AppLanguage.English, "en")]
    [InlineData(AppLanguage.Spanish, "es")]
    public void Manual_choice_ignores_windows(AppLanguage language, string expected)
    {
        LanguageResolver.Resolve(language, CultureInfo.GetCultureInfo("de-DE"))
            .Name.Should().Be(expected);
    }

    [Fact]
    public void The_5_accent_colors_are_for_everyone()
    {
        // GR-020: antes só o laranja era grátis; agora as 5 são de todos, sem trava nenhuma no enum.
        Enum.GetValues<AccentColor>()
            .Should().Equal(AccentColor.Amber, AccentColor.Blue, AccentColor.Green, AccentColor.Pink, AccentColor.Violet);
    }
}
