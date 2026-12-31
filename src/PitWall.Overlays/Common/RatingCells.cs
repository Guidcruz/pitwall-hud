using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Overlays.Standings;
using PitWall.Settings;

namespace PitWall.Overlays.Common;

/// <summary>Linha que mostra o bloco iRating · ±iR · Licença (Standings e Relative usam a mesma configuração).</summary>
public interface IRatingRow
{
    string License { get; set; }
    Brush LicenseBackground { get; set; }
    Brush LicenseForeground { get; set; }
    Brush LicenseTextColor { get; set; }
    string IRating { get; set; }
    string IRatingDelta { get; set; }
    Brush IRatingDeltaForeground { get; set; }

    /// <summary>Os três textos da linha, guardados até o valor mudar.</summary>
    RatingTexts RatingTexts { get; }
}

/// <summary>Textos do bloco iRating · ±iR · Licença de uma linha, só formatados de novo quando o valor muda (L.8).</summary>
public sealed class RatingTexts
{
    internal CachedText<(LicenseClass Class, double SafetyRating, LicenseFormat Format)> License { get; } = new();
    internal CachedText<(int IRating, IRatingFormat Format)> IRating { get; } = new();
    internal CachedText<double> Delta { get; } = new();
}

internal static class RatingCells
{
    private static readonly SolidColorBrush Text = StandingsCells.Brush(0xE8EAEE);
    private static readonly SolidColorBrush Muted = StandingsCells.Brush(0x9AA1AD);
    private static readonly SolidColorBrush Neutral = StandingsCells.Brush(0x2C323D);

    /// <summary>Chaves dos recursos de cor de cada licença ("LicenseBBg"…), montadas uma vez.</summary>
    private static readonly Dictionary<LicenseClass, (string Bg, string Fg, string Text)> ResourceKeys =
        Enum.GetValues<LicenseClass>().ToDictionary(c => c, c => ($"License{c}Bg", $"License{c}Fg", $"License{c}Text"));

    /// <summary>Licença na cor da licença (docs/02), iRating e ±iR com cor de ganho/perda.</summary>
    /// <param name="generation">Muda quando o idioma muda (os textos são refeitos).</param>
    public static void Fill(IRatingRow row, Driver driver, double? iRatingDelta, StandingsSettings s, CultureInfo culture,
        int generation)
    {
        var texts = row.RatingTexts;
        if (driver.License is { } lic)
        {
            row.License = texts.License.Get((lic.Class, lic.SafetyRating, s.License), generation, lic,
                static (raw, l) => StandingsFormat.License(l, raw.Format));
            var keys = ResourceKeys[lic.Class];
            row.LicenseBackground = InfoBar.Resource(keys.Bg);
            row.LicenseForeground = InfoBar.Resource(keys.Fg);
            row.LicenseTextColor = Application.Current.TryFindResource(keys.Text) as Brush ?? row.LicenseBackground;
        }
        else
        {
            row.License = "—";
            row.LicenseBackground = Neutral;
            row.LicenseForeground = Text;
            row.LicenseTextColor = Muted;
        }
        row.IRating = driver.IRating is { } ir
            ? texts.IRating.Get((ir, s.IRating), generation, culture, static (raw, c) => StandingsFormat.IRating(raw.IRating, raw.Format, c))
            : "—";
        // Arredondado como o texto ("+27"): o ±iR estimado muda nas casas decimais a cada atualização.
        row.IRatingDelta = iRatingDelta is { } delta
            ? texts.Delta.Get(Math.Round(delta, MidpointRounding.AwayFromZero), generation, culture, static (rounded, c) => RaceFormat.Signed(rounded, c))
            : "—";
        row.IRatingDeltaForeground = InfoBar.GainBrush(iRatingDelta is { } dd ? Math.Round(dd) : 0);
    }
}
