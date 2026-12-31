using System.Windows.Media;

namespace PitWall.App.Tests;

/// <summary>A razão de contraste do WCAG 2 (docs/02 §Acessibilidade): 4,5:1 para texto, 3:1 para bordas e elementos gráficos.</summary>
internal static class Wcag
{
    /// <summary>O mínimo do WCAG AA para texto normal.</summary>
    public const double Text = 4.5;

    /// <summary>O mínimo do WCAG AA para bordas e elementos gráficos (1.4.11).</summary>
    public const double Graphic = 3.0;

    /// <summary>A razão de contraste entre duas cores opacas.</summary>
    public static double Contrast(Color a, Color b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}
