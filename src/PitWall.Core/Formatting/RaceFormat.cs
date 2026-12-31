using System.Globalization;

namespace PitWall.Core.Formatting;

/// <summary>Formatos de tempo usados em telas e overlays (docs/11 §Unidades e formatos).</summary>
public static class RaceFormat
{
    /// <summary>Tempo de volta "m:ss.mmm"; pt/es usam vírgula nos milésimos ("2:17,500"). Nulo → "—".</summary>
    public static string LapTime(double? seconds, CultureInfo culture)
    {
        if (seconds is not { } s || s <= 0 || double.IsNaN(s) || double.IsInfinity(s))
            return "—";
        var totalMs = (long)Math.Round(s * 1000, MidpointRounding.AwayFromZero);
        var minutes = totalMs / 60000;
        var secs = totalMs / 1000 % 60;
        var ms = totalMs % 1000;
        var sep = culture.NumberFormat.NumberDecimalSeparator;
        return minutes > 0
            ? $"{minutes}:{secs:00}{sep}{ms:000}"
            : $"{secs}{sep}{ms:000}";
    }

    /// <summary>Duração "h:mm:ss" ou "m:ss" (tempo restante de sessão). Nulo → "—".</summary>
    public static string Duration(double? seconds)
    {
        if (seconds is not { } s || s < 0 || double.IsNaN(s) || double.IsInfinity(s))
            return "—";
        var t = TimeSpan.FromSeconds(Math.Floor(s));
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>iRating/SOF abreviado: 2412 → "2.4k" (pt/es "2,4k"); abaixo de 1000 sem abreviar.</summary>
    public static string Thousands(double value, CultureInfo culture) =>
        Math.Abs(value) >= 1000
            ? (value / 1000).ToString("0.0", culture) + "k"
            : Math.Round(value).ToString("0", culture);

    /// <summary>±iR arredondado com sinal: "+27", "−8", "0".</summary>
    public static string Signed(double value, CultureInfo culture)
    {
        var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        return rounded switch
        {
            > 0 => "+" + rounded.ToString("0", culture),
            < 0 => "−" + (-rounded).ToString("0", culture),
            _ => "0",
        };
    }

    /// <summary>Gap/delta com sinal e casas fixas: "+1.902" / "+1,902". Nulo → "—".</summary>
    public static string Gap(double? seconds, int decimals, CultureInfo culture)
    {
        if (seconds is not { } s || double.IsNaN(s) || double.IsInfinity(s))
            return "—";
        var format = decimals is >= 1 and <= 3 ? GapFormats[decimals - 1]
            : "+0." + new string('0', decimals) + ";-0." + new string('0', decimals);
        return s.ToString(format, culture);
    }

    /// <summary>Formatos de 1 a 3 casas montados uma vez: o Standings formata o gap de cada linha ~2 vezes por segundo.</summary>
    private static readonly string[] GapFormats = ["+0.0;-0.0", "+0.00;-0.00", "+0.000;-0.000"];

    /// <summary>
    /// Casas do gap e do intervalo do Standings (docs/04 §1): 3 se a pessoa escolheu 3, senão 1 (o padrão; um valor
    /// estranho num perfil editado à mão também vira 1). +13,312 → "+13,3".
    /// </summary>
    public static int TableGapDecimals(int setting) => setting >= 3 ? 3 : 1;
}
