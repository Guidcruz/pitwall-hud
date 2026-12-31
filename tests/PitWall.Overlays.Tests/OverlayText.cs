using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Medida de texto com as fontes do app (Barlow, JetBrains Mono e Barlow Condensed, lidas de
/// <c>src/PitWall.UI/Resources/Fonts</c>), em <see cref="TextFormattingMode.Display"/>, como os overlays: usada pelos
/// testes que conferem se um texto cabe (barras, colunas, legendas).
/// </summary>
internal static class OverlayText
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly string Fonts = Path.Combine(RepoRoot(), "src", "PitWall.UI", "Resources", "Fonts");

    public static readonly FontFamily Ui = Font("Barlow", "Barlow");
    public static readonly FontFamily Mono = Font("JetBrainsMono", "JetBrains Mono");
    public static readonly FontFamily Display = Font("BarlowCondensed", "Barlow Condensed");

    /// <summary>Largura em pixels lógicos a 100 % do texto desenhado em <paramref name="scale"/>, como o overlay (Display).</summary>
    public static double Width(string text, FontFamily family, FontWeight weight, double size, double scale = 1)
    {
        if (text.Length == 0)
            return 0;
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal), size * scale, Brushes.White, null,
            TextFormattingMode.Display, 1.0);
        return formatted.WidthIncludingTrailingWhitespace / scale;
    }

    private static FontFamily Font(string folder, string name)
    {
        var dir = Path.Combine(Fonts, folder);
        var family = new FontFamily(new Uri(dir + Path.DirectorySeparatorChar), "./#" + name);
        // Sem a fonte do app o WPF cairia numa do sistema e a medida não valeria. Os dois pesos que os overlays usam: o
        // Medium e o Bold (que na Barlow vira o SemiBold, o mais pesado que o app embute).
        foreach (var weight in new[] { FontWeights.Medium, FontWeights.Bold })
        {
            new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal)
                .TryGetGlyphTypeface(out var glyphs).Should().BeTrue($"a fonte {name} ({weight}) precisa carregar");
            glyphs.FontUri.LocalPath.Should().StartWithEquivalentOf(dir, $"a fonte {name} ({weight}) é a do app, não uma do sistema");
        }
        return family;
    }

    private static string RepoRoot()
    {
        var start = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir?.FullName
               ?? throw new InvalidOperationException($"Raiz do repositório (CLAUDE.md) não encontrada a partir de {start}");
    }

    /// <summary>WPF numa thread STA, como na interface; o idioma volta ao pt-BR no fim.</summary>
    public static T OnSta<T>(Func<T> body)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = body();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                Loc.Instance.SetCulture(Pt);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
        return result;
    }
}
