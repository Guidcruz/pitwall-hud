using System.Globalization;

namespace PitWall.Settings;

/// <summary>Idioma escolhido em Configurações › Idioma e região.</summary>
public enum AppLanguage
{
    Auto,
    Portuguese,
    English,
    Spanish,
}

public static class LanguageResolver
{
    public static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    public static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es");

    /// <summary>
    /// Cultura da interface. No automático segue o Windows: pt* → pt-BR, es* → es, qualquer outro → en (docs/09).
    /// </summary>
    public static CultureInfo Resolve(AppLanguage language, CultureInfo windowsUiCulture) => language switch
    {
        AppLanguage.Portuguese => Portuguese,
        AppLanguage.English => English,
        AppLanguage.Spanish => Spanish,
        _ => windowsUiCulture.TwoLetterISOLanguageName switch
        {
            "pt" => Portuguese,
            "es" => Spanish,
            _ => English,
        },
    };
}
