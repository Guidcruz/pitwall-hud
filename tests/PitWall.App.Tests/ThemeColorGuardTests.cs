using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace PitWall.App.Tests;

/// <summary>
/// A guarda da rodada "tema claro" (2026-11-23, docs/02 §Na rodada "tema claro"): na interface do app (<c>src/PitWall.App</c> e
/// <c>src/PitWall.UI</c>), toda cor vem dos tokens do tema por <c>DynamicResource</c>. Reprova, nos XAML: cor em hexadecimal, cor
/// com nome (<c>White</c>…), as cores fixas de <c>Colors.xaml</c> (<c>Success</c>, <c>Danger</c>, <c>NeutralChipBg</c>, <c>Race*</c>…;
/// as amostras do acento ficam), as chaves do acento dos overlays (<c>AccHi</c>, <c>AccBg</c>, <c>AccBd</c>, <c>AccBd2</c>, iguais
/// nos dois temas) e o <c>Acc</c> como cor de texto, de linha ou de ícone (no claro, o acento sobre as superfícies é o
/// <c>AppAccText</c>; o <c>Acc</c> fica para o preenchimento com o <c>acc-on</c> por cima). No C#: cor montada
/// (<c>Color.FromRgb</c>, <c>Brushes.X</c>…) e essas chaves por nome. Os XAML gerados do tema ficam de fora. As exceções têm o
/// número exato e o motivo: uma cor fixa nova, ou uma exceção que sumiu, reprova o teste.
/// </summary>
public class ThemeColorGuardTests
{
    /// <summary>As exceções, com o arquivo (a partir de <c>src/</c>), o achado, quantas vezes e por quê.</summary>
    private static readonly (string File, string Finding, int Count, string Why)[] Allowed =
    [
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "#0D0F13", 2,
            "o fundo da prévia do Standings e do Relative na introdução: o desenho do overlay, escuro nos dois temas, como sobre o jogo"),
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "#E8EAEE", 4, "o texto da prévia do overlay (título, nome e diferença)"),
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "#9AA1AD", 1, "a posição na prévia do overlay"),
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "#FF5C8A", 2, "a cor de classe de exemplo (GT3) na prévia do overlay"),
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "#2B0712", 2, "o texto sobre a cor de classe na prévia do overlay"),
        ("PitWall.App/Onboarding/OnboardingWindow.xaml", "AccHi", 1, "o nome da sua linha na prévia do overlay, como no overlay"),
        ("PitWall.App/Pages/Config/OverlayConfigPage.xaml", "AccBd", 2,
            "a marca da coluna do \"?\" aberto sobre a prévia do overlay, e a legenda dela com a mesma cor"),
        ("PitWall.App/Pages/Config/OverlayConfigPage.xaml", "Acc (linha)", 2,
            "o contorno da mesma marca sobre a prévia do overlay e o da legenda, como o overlay"),
        ("PitWall.UI/Theme/Styles.xaml", "Acc (linha)", 6,
            "a borda igual ao próprio preenchimento no acento (botão principal, caixas marcadas, pílula escolhida), com o acc-on por cima"),
        ("PitWall.UI/Theme/Styles.xaml", "White", 3, "o botão das chaves (docs/02, componente 3: \"botão branco\")"),
        ("PitWall.App/Pages/Config/OverlayConfigViewModel.cs", "Color.FromArgb", 1,
            "o fundo do overlay na prévia (docs/02, overlayBg com a opacidade escolhida)"),
        ("PitWall.App/Services/TrayIcon.cs", "Color.FromArgb", 2, "o ícone da bandeja (System.Drawing), o logo no laranja"),
        ("PitWall.UI/Controls/FitOrHide.cs", "Brushes.White", 1, "só mede o texto, não pinta"),
    ];

    [Fact]
    public void The_app_interface_has_no_fixed_color_outside_the_exceptions()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var found = Files(src).SelectMany(file =>
        {
            var relative = Path.GetRelativePath(src, file).Replace('\\', '/');
            var text = File.ReadAllText(file);
            var findings = file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ? XamlFindings(text) : CodeFindings(text);
            return findings.Select(f => (File: relative, Finding: f));
        }).GroupBy(f => f).ToDictionary(g => g.Key, g => g.Count());

        var allowed = Allowed.ToDictionary(a => (a.File, a.Finding), a => a.Count);
        var fresh = found.Where(f => !allowed.TryGetValue(f.Key, out var n) || f.Value > n)
            .Select(f => $"{f.Key.File}: {f.Key.Finding} ({f.Value}x)").ToList();
        var stale = allowed.Where(a => !found.TryGetValue(a.Key, out var n) || n < a.Value)
            .Select(a => $"{a.Key.File}: {a.Key.Finding} (esperado {a.Value}x)").ToList();

        fresh.Should().BeEmpty("a interface do app pega as cores do tema por DynamicResource (design/tokens.json → tools/gen-theme.py); " +
            "uma cor fixa de propósito entra na lista de exceções com o motivo");
        stale.Should().BeEmpty("uma exceção que não existe mais sai da lista");
    }

    [Theory]
    [InlineData("<Border Background=\"#2A1414\" />", "#2A1414")]
    [InlineData("<Setter Property=\"Background\" Value=\"#33ff6a2b\" />", "#33FF6A2B")]
    [InlineData("<Ellipse Fill=\"White\" />", "White")]
    [InlineData("<Setter Property=\"TextElement.Foreground\" Value=\"Black\" />", "Black")]
    [InlineData("<Border Background=\"{StaticResource NeutralChipBg}\" />", "NeutralChipBg")]
    [InlineData("<Path Stroke=\"{DynamicResource Success}\" />", "Success")]
    [InlineData("<TextBlock Foreground=\"{StaticResource RaceFastestLap}\" />", "RaceFastestLap")]
    [InlineData("<Border Background=\"{DynamicResource AccBg}\" />", "AccBg")]
    [InlineData("<Setter Property=\"Foreground\" Value=\"{DynamicResource AccHi}\" />", "AccHi")]
    [InlineData("<SolidColorBrush Color=\"{DynamicResource AccBdColor}\" />", "AccBd")]
    [InlineData("<TextBlock Foreground=\"{DynamicResource Acc}\" />", "Acc (texto)")]
    [InlineData("<Setter TargetName=\"X\" Property=\"Foreground\" Value=\"{DynamicResource Acc}\" />", "Acc (texto)")]
    [InlineData("<Run Text=\"HUD\" Foreground=\"{DynamicResource Acc}\" />", "Acc (texto)")]
    [InlineData("<Border BorderBrush=\"{DynamicResource Acc}\" />", "Acc (linha)")]
    [InlineData("<Path Stroke=\"{DynamicResource Acc}\" />", "Acc (linha)")]
    [InlineData("<Setter TargetName=\"Ring\" Property=\"BorderBrush\" Value=\"{DynamicResource Acc}\" />", "Acc (linha)")]
    [InlineData("<Setter TargetName=\"Dot\" Property=\"Fill\" Value=\"{DynamicResource Acc}\" />", "Acc (linha)")]
    [InlineData("<Border Background=\"{x:Static Brushes.Red}\" />", "Brushes.Red")]
    [InlineData("<Setter Property=\"Foreground\" Value=\"{x:Static SystemColors.HighlightBrush}\" />", "SystemColors.HighlightBrush")]
    public void The_xaml_check_finds_fixed_colors(string xaml, string finding) =>
        XamlFindings(xaml).Should().Contain(finding);

    [Theory]
    [InlineData("<Border Background=\"{DynamicResource ChipBg}\" BorderBrush=\"Transparent\" />")]
    [InlineData("<Button Background=\"{DynamicResource Acc}\" Foreground=\"{DynamicResource AccOn}\" />")]
    [InlineData("<Border BorderBrush=\"{DynamicResource AppAccText}\" Background=\"{DynamicResource AppAccBg}\" />")]
    [InlineData("<Setter TargetName=\"Box\" Property=\"Background\" Value=\"{DynamicResource Acc}\" />")]
    [InlineData("<TextBlock Foreground=\"{DynamicResource AppAccText}\" Text=\"&#x2026;\" />")]
    [InlineData("<RadioButton Tag=\"{StaticResource AccentSwatchBlue}\" />")]
    [InlineData("<FontFamily x:Key=\"FontUi\">pack://application:,,,/PitWall.UI;component/Fonts/#Barlow</FontFamily>")]
    [InlineData("<!-- antes, #262B35 fixo --><Border />")]
    [InlineData("<TextBlock Text=\"{Binding Name}\" Tag=\"Red\" />")]
    public void The_xaml_check_allows_theme_colors(string xaml) =>
        XamlFindings(xaml).Should().BeEmpty();

    [Theory]
    [InlineData("var c = Color.FromRgb(1, 2, 3);", "Color.FromRgb")]
    [InlineData("brush = Brushes.Black;", "Brushes.Black")]
    [InlineData("x.SetResourceReference(ForegroundProperty, \"AccHi\");", "AccHi")]
    [InlineData("var b = (Brush)FindResource(\"Success\");", "Success")]
    [InlineData("var s = \"#FF6A2B\";", "#FF6A2B")]
    [InlineData("x.SetResourceReference(ForegroundProperty, \"Acc\");", "Acc")]
    [InlineData("var c = (Color)FindResource(\"AccOnColor\");", "AccOn")]
    [InlineData("var u = new Uri(\"pack://application:,,,/PitWall.UI;component/x.xaml\"); brush = Brushes.Black;", "Brushes.Black")]
    [InlineData("var c = SystemColors.HighlightBrush;", "SystemColors.HighlightBrush")]
    public void The_code_check_finds_fixed_colors(string code, string finding) =>
        CodeFindings(code).Should().Contain(finding);

    [Theory]
    [InlineData("brush = Brushes.Transparent;")]
    [InlineData("x.SetResourceReference(ForegroundProperty, \"AppAccHi\");")]
    [InlineData("// antes: Color.FromRgb(1, 2, 3)")]
    [InlineData("var s = \"a // b\"; var t = '\"';")]
    [InlineData("var c = (Brush)FindResource(\"AppAccText\");")]
    public void The_code_check_allows_theme_colors(string code) =>
        CodeFindings(code).Should().BeEmpty();

    // ---- A procura --------------------------------------------------------------------------------------------------------

    /// <summary>As chaves de cor que não mudam com o tema: as de Colors.xaml (menos as amostras do acento) e o acento dos overlays.</summary>
    private static readonly Lazy<HashSet<string>> FixedKeys = new(() =>
    {
        var colors = File.ReadAllText(Path.Combine(RepoRoot(), "src", "PitWall.UI", "Theme", "Colors.xaml"));
        var keys = Regex.Matches(colors, "<SolidColorBrush x:Key=\"(\\w+)\"").Select(m => m.Groups[1].Value)
            .Where(k => !k.StartsWith("AccentSwatch", StringComparison.Ordinal));
        return [.. keys, "AccHi", "AccBg", "AccBd", "AccBd2"];
    });

    private static readonly HashSet<string> ColorNames = typeof(Colors).GetProperties(BindingFlags.Public | BindingFlags.Static)
        .Select(p => p.Name).Where(n => n != nameof(Colors.Transparent)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private const string ColorProperty = "(?:Background|Foreground|BorderBrush|Fill|Stroke|Color|CaretBrush|SelectionBrush|OpacityMask)";

    private static readonly Regex Hex = new("(?<![&\\w])#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3,4})\\b");
    private static readonly Regex Comment = new("<!--.*?-->", RegexOptions.Singleline);
    private static readonly Regex NamedAttribute = new(ColorProperty + "=\"(\\w+)\"");
    private static readonly Regex NamedSetter = new("Property=\"[\\w.:]*" + ColorProperty + "\"\\s+Value=\"(\\w+)\"");
    private static readonly Regex ResourceKey = new("\\{(?:Dynamic|Static)Resource\\s+(\\w+?)(?:Color)?\\}");
    private static readonly Regex AccAsText = new("Foreground\"?(?:\\s+Value=)?=?\"\\{DynamicResource Acc\\}\"");
    private static readonly Regex AccAsLine = new("(?:Stroke|Fill|BorderBrush)\"?(?:\\s+Value=)?=?\"\\{DynamicResource Acc\\}\"");

    internal static List<string> XamlFindings(string xaml)
    {
        var text = Comment.Replace(xaml, "");
        var findings = new List<string>();
        findings.AddRange(Hex.Matches(text).Select(m => m.Value.ToUpperInvariant()));
        findings.AddRange(NamedAttribute.Matches(text).Concat(NamedSetter.Matches(text))
            .Select(m => m.Groups[1].Value).Where(ColorNames.Contains));
        findings.AddRange(ResourceKey.Matches(text).Select(m => m.Groups[1].Value).Where(FixedKeys.Value.Contains));
        findings.AddRange(AccAsText.Matches(text).Select(_ => "Acc (texto)"));
        findings.AddRange(AccAsLine.Matches(text).Select(_ => "Acc (linha)"));
        findings.AddRange(StaticBrush.Matches(text).Select(m => m.Groups[1].Value).Where(v => !v.EndsWith(".Transparent", StringComparison.Ordinal)));
        return findings;
    }

    private static readonly Regex StaticBrush = new("\\{x:Static\\s+(?:\\w+:)?((?:System)?(?:Brushes|Colors)\\.\\w+)\\}");

    /// <summary>Os textos e os caracteres ficam; o comentário de linha sai (um <c>"pack://…"</c> não é comentário).</summary>
    private static readonly Regex StringOrComment = new("@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\\\n])*\"|'(?:\\\\.|[^'\\\\\\n])+'|//.*$",
        RegexOptions.Multiline);
    private static readonly Regex Built = new("\\b(?:Color\\.From(?:Rgb|Argb|ScRgb)|(?:System)?Colors\\.\\w+|Brushes\\.\\w+)");
    private static readonly Regex QuotedHex = new("\"(#[0-9A-Fa-f]{6,8})\"");
    private static readonly Regex QuotedKey = new("\"(\\w+?)(?:Color)?\"");

    /// <summary>
    /// No C#, além das chaves fixas, as do acento dos overlays por nome (<c>Acc</c>, <c>AccOn</c>): a interface pega o acento pelas
    /// <c>AppAcc*</c> (no XAML, o <c>Acc</c> de preenchimento é conferido à parte).
    /// </summary>
    private static readonly Lazy<HashSet<string>> CodeKeys = new(() => [.. FixedKeys.Value, "Acc", "AccOn"]);

    internal static List<string> CodeFindings(string code)
    {
        var text = StringOrComment.Replace(code, m => m.Value.StartsWith("//", StringComparison.Ordinal) ? "" : m.Value);
        var findings = new List<string>();
        findings.AddRange(Built.Matches(text).Select(m => m.Value)
            .Where(v => !v.EndsWith(".Transparent", StringComparison.Ordinal)));
        findings.AddRange(QuotedHex.Matches(text).Select(m => m.Groups[1].Value.ToUpperInvariant()));
        findings.AddRange(QuotedKey.Matches(text).Select(m => m.Groups[1].Value).Where(CodeKeys.Value.Contains));
        return findings;
    }

    private static IEnumerable<string> Files(string src)
    {
        var generated = Path.Combine(src, "PitWall.UI", "Theme");
        foreach (var project in new[] { "PitWall.App", "PitWall.UI" })
        {
            var folder = Path.Combine(src, project);
            foreach (var file in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    continue;
                var relative = Path.GetRelativePath(folder, file);
                var first = relative.Split(Path.DirectorySeparatorChar)[0];
                if (first.Equals("bin", StringComparison.OrdinalIgnoreCase) || first.Equals("obj", StringComparison.OrdinalIgnoreCase))
                    continue;
                // Os XAML gerados do tema (tools/gen-theme.py) são a fonte das cores.
                if (file.StartsWith(generated, StringComparison.OrdinalIgnoreCase) && file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(file).Equals("Styles.xaml", StringComparison.OrdinalIgnoreCase))
                    continue;
                yield return file;
            }
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CLAUDE.md) não encontrada");
    }
}
