using System.Globalization;
using System.Text.RegularExpressions;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Os degraus de texto dos overlays (L.17, PAD-GER-2, docs/02 › Tipografia): nada abaixo do rótulo, 10,4 px (0,8 em), e
/// nenhum texto em <c>text-faint</c> (#6C7380), abaixo do contraste de 4,5:1.
/// </summary>
public partial class OverlayTypographyTests
{
    private static readonly string Overlays = Path.Combine(FindSrc(), "PitWall.Overlays");

    private static string FindSrc()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PitWall.Overlays")))
            dir = dir.Parent;
        return dir is null ? "" : Path.Combine(dir.FullName, "src");
    }

    private static IEnumerable<string> Files(string pattern) =>
        Directory.EnumerateFiles(Overlays, pattern, SearchOption.AllDirectories)
            .Where(f => !RepositoryRulesTests.IsBuildOutput(Overlays, f));

    [GeneratedRegex("""FontSize(?:="|"\s+Value="|\s*=\s*)(?<size>[0-9]+(?:\.[0-9]+)?)""")]
    private static partial Regex XamlFontSize();

    [Fact]
    public void No_overlay_text_below_the_label_step()
    {
        var xaml = Files("*.xaml").ToList();
        xaml.Should().NotBeEmpty();
        var small = xaml
            .SelectMany(f => XamlFontSize().Matches(File.ReadAllText(f))
                .Select(m => (File: Path.GetFileName(f), Size: double.Parse(m.Groups["size"].Value, CultureInfo.InvariantCulture))))
            .Where(x => x.Size < 10.4)
            .ToList();
        small.Should().BeEmpty("o menor degrau dos overlays é o rótulo, 10,4 px (0,8 em)");
    }

    // No código: "size: 0.62" (StandingsCells.Text e Badge), "double size = 0.8" (o padrão deles), "FontSize = 0.8 * Em"
    // (em, sobre a base de 13 px) e "FontSize = 12" (px, a moldura do modo edição).
    [GeneratedRegex("""(?:\bsize:\s*|\bdouble size = |FontSize\s*=\s*)(?<size>[0-9]+(?:\.[0-9]+)?)(?<em>\s*\*\s*Em\b)?""")]
    private static partial Regex CodeFontSize();

    /// <summary>
    /// As únicas exceções: letras desenhadas como ícone, que não são texto para ler (a letra do composto no anel do pneu
    /// e as iniciais da marca no quadrado tracejado, sem logo), a 0,62 em. O número dentro do ponto do Mapa é desenhado
    /// no canvas (0,42 do ponto) e não passa por estas formas.
    /// </summary>
    private static readonly string[] IconLetters = ["nameof(RowItem.CarMonogram)", "nameof(RowItem.TireLetter)"];

    [Fact]
    public void No_overlay_text_below_the_label_step_in_code()
    {
        var found = Files("*.cs")
            .SelectMany(f => File.ReadAllLines(f).Select(l => (File: Path.GetFileName(f), Line: l)))
            .SelectMany(x => CodeFontSize().Matches(x.Line).Select(m => (x.File, x.Line,
                Px: double.Parse(m.Groups["size"].Value, CultureInfo.InvariantCulture)
                    * (m.Groups["em"].Success || !x.Line.Contains("FontSize", StringComparison.Ordinal) ? 13 : 1))))
            .ToList();
        found.Should().Contain(x => x.File == "StandingsRowView.cs", "a conferência acha os tamanhos das células");

        var icons = found.Where(x => IconLetters.Any(i => x.Line.Contains(i, StringComparison.Ordinal))).ToList();
        icons.Should().HaveCount(2).And.OnlyContain(x => Math.Abs(x.Px - 0.62 * 13) < 1e-9, "as duas letras-ícone, a 0,62 em");
        found.Except(icons).Where(x => x.Px < 10.4 - 1e-9)
            .Select(x => $"{x.File}: {x.Line.Trim()}")
            .Should().BeEmpty("o menor degrau dos overlays é o rótulo, 10,4 px (0,8 em)");
    }

    [Fact]
    public void The_code_check_reads_em_and_pixels()
    {
        CodeFontSize().Match("Text(nameof(RowItem.Gained), size: 0.62, foreground: x)").Groups["size"].Value.Should().Be("0.62");
        CodeFontSize().Match("internal static Grid Badge(string text, double size = 0.8,").Groups["size"].Value.Should().Be("0.8");
        var em = CodeFontSize().Match("FontSize = 0.75 * Em,");
        (em.Groups["size"].Value, em.Groups["em"].Success).Should().Be(("0.75", true));
        var px = CodeFontSize().Match("new TextBlock { FontSize = 12, FontWeight = x }");
        (px.Groups["size"].Value, px.Groups["em"].Success).Should().Be(("12", false));
    }

    [Fact]
    public void No_overlay_text_in_text_faint()
    {
        var faint = Files("*.xaml").Concat(Files("*.cs"))
            .Where(f => File.ReadAllText(f).Contains("6C7380", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileName)
            .ToList();
        faint.Should().BeEmpty("o texto mais apagado dos overlays é o text-muted (#9AA1AD), com contraste de 4,5:1");
    }

    [Fact]
    public void The_size_check_reads_the_three_ways_of_writing_it()
    {
        XamlFontSize().Match("""<TextBlock FontSize="9.75" />""").Groups["size"].Value.Should().Be("9.75");
        XamlFontSize().Match("""<Setter Property="FontSize" Value="9.1" />""").Groups["size"].Value.Should().Be("9.1");
        XamlFontSize().Match("""Property="FontSize"    Value="13" """).Groups["size"].Value.Should().Be("13");
    }
}
