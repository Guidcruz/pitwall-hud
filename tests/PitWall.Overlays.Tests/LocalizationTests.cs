using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PitWall.Overlays.Tests;

/// <summary>Os três arquivos de idioma (docs/09) têm as mesmas chaves, sem repetição e sem texto vazio.</summary>
public class LocalizationTests
{
    private static readonly string Folder = FindFolder();

    private static string FindFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "PitWall.UI", "Localization", "Strings.resx")))
            dir = dir.Parent;
        return dir is null ? "" : Path.Combine(dir.FullName, "src", "PitWall.UI", "Localization");
    }

    private static Dictionary<string, string> Read(string file) =>
        XDocument.Load(Path.Combine(Folder, file)).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "");

    [Fact]
    public void Keys_are_unique_ignoring_case()
    {
        // O ResourceManager não acha uma de duas chaves que só mudam em maiúsculas ("Dots" e "DotS").
        var keys = Read("Strings.resx").Keys;
        keys.GroupBy(k => k, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key)
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("Strings.en.resx")]
    [InlineData("Strings.es.resx")]
    public void Every_language_has_the_same_keys(string file)
    {
        var pt = Read("Strings.resx").Keys.ToHashSet();
        var other = Read(file).Keys.ToHashSet();
        pt.Except(other).Should().BeEmpty("faltam em {0}", file);
        other.Except(pt).Should().BeEmpty("sobram em {0}", file);
    }

    [Fact]
    public void Placeholders_match_in_every_language()
    {
        // Um {1} que falta em um idioma vira exceção no string.Format daquele idioma.
        static string Holes(string text) =>
            string.Join(",", Regex.Matches(text, @"\{(\d+)[^}]*\}").Select(m => m.Groups[1].Value).Distinct().Order());
        var pt = Read("Strings.resx");
        foreach (var file in new[] { "Strings.en.resx", "Strings.es.resx" })
        {
            var other = Read(file);
            pt.Where(kv => other.TryGetValue(kv.Key, out var o) && Holes(o) != Holes(kv.Value))
                .Select(kv => kv.Key).Should().BeEmpty("placeholders diferentes em {0}", file);
        }
    }

    [Fact]
    public void Game_name_only_in_help_and_credits()
    {
        // CLAUDE.md: textos de interface não citam o jogo fora da Ajuda e dos Créditos (o status vem do conector).
        Read("Strings.resx").Where(kv => kv.Value.Contains("iRacing", StringComparison.Ordinal))
            .Select(kv => kv.Key)
            .Where(k => !k.StartsWith("Help.", StringComparison.Ordinal) && !k.StartsWith("About.", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    /// <summary>Propriedades que mostram texto à pessoa (ou ao leitor de tela: o nome acessível de docs/10 › Acessibilidade).</summary>
    private static readonly HashSet<string> TextProperties = new(StringComparer.Ordinal)
    {
        "Text", "Content", "Header", "ToolTip", "Title", "ToolTipService.ToolTip",
        "AutomationProperties.Name", "AutomationProperties.HelpText",
    };

    /// <summary>Elementos cujo conteúdo é dado, não texto de interface (cor, desenho de ícone, fonte, medidas).</summary>
    private static readonly HashSet<string> ValueElements = new(StringComparer.Ordinal)
    {
        "Color", "Geometry", "FontFamily", "Double", "Int32", "Boolean", "Thickness", "CornerRadius", "GridLength",
        "Duration", "KeyTime", "TimeSpan", "Point", "Rect", "Size",
    };

    /// <summary>Atributos e elementos de tempo de design (d:Text…): só aparecem no editor, nunca para a pessoa.</summary>
    private static readonly XNamespace Designer = "http://schemas.microsoft.com/expression/blend/2008";

    /// <summary>
    /// "Text", "AutomationProperties.Name" ou a forma qualificada pelo dono ("TextBlock.Text", "FrameworkElement.ToolTip").
    /// O trecho depois do último ponto só conta se for uma propriedade de texto sozinha: "Foo.Name" não conta.
    /// </summary>
    private static bool IsTextProperty(string name) =>
        TextProperties.Contains(name) || (name.LastIndexOf('.') is var dot and > 0 && TextProperties.Contains(name[(dot + 1)..]));

    /// <summary>
    /// Os textos fixos de um XAML: atributos de texto (inclusive o Run Text e o AutomationProperties.Name), o Value de um
    /// Setter dessas propriedades e o texto solto entre tags. Bindings e extensões ({Binding}, {ui:Tr}, {x:Static},
    /// {DynamicResource}…) não contam; o escape "{}" conta como texto.
    /// Limitação conhecida: um texto escrito dentro de um binding (StringFormat, FallbackValue, TargetNullValue) não é
    /// visto, porque o valor inteiro começa com "{".
    /// </summary>
    internal static IEnumerable<string> FixedTexts(string xaml)
    {
        static string? Literal(string value) =>
            value.StartsWith("{}", StringComparison.Ordinal) ? value[2..]
            : value.StartsWith('{') ? null
            : value;

        var doc = XDocument.Parse(xaml);
        foreach (var element in doc.Descendants().Where(e => e.Name.Namespace != Designer))
        {
            foreach (var attribute in element.Attributes()
                         .Where(a => a.Name.Namespace != Designer && IsTextProperty(a.Name.LocalName)))
                if (Literal(attribute.Value) is { } text)
                    yield return text;

            if (element.Name.LocalName == "Setter" && IsTextProperty((string?)element.Attribute("Property") ?? "")
                && element.Attribute("Value") is { } setterValue && Literal(setterValue.Value) is { } setterText)
                yield return setterText;

            if (!ValueElements.Contains(element.Name.LocalName))
                foreach (var node in element.Nodes().OfType<XText>())
                    if (Literal(node.Value.Trim()) is { Length: > 0 } inner)
                        yield return inner;
        }
    }

    [Fact]
    public void Xaml_has_no_fixed_texts()
    {
        // Textos de interface sempre via recurso de idioma; aqui só marca, unidades e símbolos.
        string[] allowed =
        [
            "PITWALL", "HUD", "GT3", "ABS", "°C", "°F", "km/h", "mph", "5 Hz", "10 Hz", "20 Hz", "1×", "4×", "10×",
            " .pwhud", "JetBrains Mono", "−", "·  ·  ·",
        ];
        var src = Path.GetFullPath(Path.Combine(Folder, "..", ".."));
        var files = Directory.EnumerateFiles(src, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !RepositoryRulesTests.IsBuildOutput(src, f))
            .ToList();
        files.Should().NotBeEmpty();

        var found = files
            .SelectMany(f => FixedTexts(File.ReadAllText(f))
                .Where(v => Regex.IsMatch(v, @"\p{L}{2,}") && !allowed.Contains(v))
                .Select(v => $"{Path.GetFileName(f)}: {v}"))
            .ToList();
        string.Join(Environment.NewLine, found).Should().BeEmpty("texto de interface só via .resx, nos três idiomas (regra 5)");
    }

    [Theory]
    [InlineData("<TextBlock Text=\"Salvar\" />", "Salvar")]
    [InlineData("<TextBlock><Run Text=\"Voltas\" /></TextBlock>", "Voltas")]
    [InlineData("<TextBlock><Run>Voltas restantes</Run></TextBlock>", "Voltas restantes")]
    [InlineData("<Button>Cancelar</Button>", "Cancelar")]
    [InlineData("<TextBox AutomationProperties.Name=\"Seu nome\" />", "Seu nome")]
    [InlineData("<Style><Setter Property=\"ToolTip\" Value=\"Ajuda\" /></Style>", "Ajuda")]
    [InlineData("<Style><Setter Property=\"TextBlock.Text\" Value=\"Pronto\" /></Style>", "Pronto")]
    [InlineData("<Style><Setter Property=\"ContentControl.Content\" Value=\"Abrir\" /></Style>", "Abrir")]
    [InlineData("<Style><Setter Property=\"FrameworkElement.ToolTip\" Value=\"Dica\" /></Style>", "Dica")]
    [InlineData("<Style><Setter Property=\"AutomationProperties.Name\" Value=\"Fechar\" /></Style>", "Fechar")]
    [InlineData("<TextBlock Text=\"{}{0} voltas\" />", "{0} voltas")]
    public void The_xaml_check_finds_fixed_texts(string xaml, string text) =>
        FixedTexts(Wrap(xaml)).Should().Contain(text);

    [Theory]
    [InlineData("<TextBlock Text=\"{Binding Name}\" />")]
    [InlineData("<TextBlock Text=\"{ui:Tr Cfg.Profile}\" AutomationProperties.Name=\"{ui:Tr Cfg.Profile}\" />")]
    [InlineData("<TextBlock Text=\"{x:Static local:Glyphs.Check}\" ToolTip=\"{DynamicResource Tip}\" />")]
    [InlineData("<Geometry x:Key=\"IconLogo\">M4 18h16 M4 12h10</Geometry>")]
    [InlineData("<Color x:Key=\"AccColor\">#FF6A2B</Color>")]
    [InlineData("<FontFamily x:Key=\"FontUi\">pack://application:,,,/PitWall.UI;component/Fonts/#Barlow</FontFamily>")]
    [InlineData("<TextBlock d:Text=\"Exemplo no editor\" Text=\"{Binding Name}\" />")]
    [InlineData("<Style><Setter Property=\"Grid.Name\" Value=\"Painel\" /></Style>")]
    public void The_xaml_check_allows_bindings_and_values(string xaml) =>
        FixedTexts(Wrap(xaml)).Should().BeEmpty();

    private static string Wrap(string inner) =>
        "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
        "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:ui=\"clr-namespace:PitWall.UI\" " +
        "xmlns:d=\"http://schemas.microsoft.com/expression/blend/2008\" " +
        "xmlns:local=\"clr-namespace:PitWall\">" + inner + "</Grid>";

    /// <summary>
    /// As chaves escritas inteiras no código: <c>loc["X"]</c>, <c>Loc.Instance["X"]</c>, <c>.Format("X", …)</c> e
    /// <c>.Get("X")</c> em C#, e <c>{ui:Tr X}</c> no XAML. Uma chave montada (<c>loc["Session." + kind]</c>,
    /// <c>$"Ovl.Feat.{id}"</c>) não entra: ela tem os próprios testes, por tela.
    /// </summary>
    internal static IEnumerable<string> LiteralKeys(string source, bool xaml) =>
        (xaml ? XamlKey : CodeKey).Matches(source).Select(m => m.Groups[1].Value);

    private static readonly Regex CodeKey =
        new(@"\b(?:Loc\.Instance|loc)\s*(?:\[\s*|\.Format\(\s*|\.Get\(\s*)""([^""{}\\]+)""\s*[\]),]");

    private static readonly Regex XamlKey = new(@"\{(?:\w+:)?Tr\s+(?:Key=)?([\w.]+)\s*\}");

    [Fact]
    public void Literal_keys_in_code_exist_in_the_resx()
    {
        // Uma chave que falta só aparece na tela, como "‹chave›" (auditoria de 2026-11-23, C10).
        var keys = Read("Strings.resx").Keys.ToHashSet(StringComparer.Ordinal);
        var src = Path.GetFullPath(Path.Combine(Folder, "..", ".."));
        var files = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".xaml", StringComparison.Ordinal))
                        && !RepositoryRulesTests.IsBuildOutput(src, f))
            .ToList();
        var used = files
            .SelectMany(f => LiteralKeys(File.ReadAllText(f), f.EndsWith(".xaml", StringComparison.Ordinal))
                .Select(k => (File: Path.GetFileName(f), Key: k)))
            .ToList();
        used.Should().HaveCountGreaterThan(500, "a busca acha as chaves do código");
        string.Join(Environment.NewLine, used.Where(u => !keys.Contains(u.Key)).Select(u => $"{u.File}: {u.Key}"))
            .Should().BeEmpty("toda chave escrita no código existe no .resx (regra 5)");
    }

    [Theory]
    [InlineData("var t = loc[\"Fuel.Add\"];", "Fuel.Add")]
    [InlineData("Loc.Instance[ \"Badge.AllFree\" ]", "Badge.AllFree")]
    [InlineData("loc.Format(\"Fuel.LapOf\", lap, total)", "Fuel.LapOf")]
    [InlineData("Loc.Instance.Format(\"Profiles.Count\", n)", "Profiles.Count")]
    [InlineData("Loc.Instance.Get(\"Debug.PitServiceNone\")", "Debug.PitServiceNone")]
    public void The_code_check_finds_literal_keys(string code, string key) =>
        LiteralKeys(code, xaml: false).Should().Equal(key);

    [Theory]
    [InlineData("loc[\"Session.\" + kind]")]
    [InlineData("loc[$\"Ovl.Feat.{id}.{n}\"]")]
    [InlineData("Loc.Instance[key]")]
    [InlineData("string.Format(\"{0} min\", m)")]
    public void The_code_check_skips_keys_built_at_run_time(string code) =>
        LiteralKeys(code, xaml: false).Should().BeEmpty();

    [Theory]
    [InlineData("<TextBlock Text=\"{ui:Tr Nav.Overlays}\" />", "Nav.Overlays")]
    [InlineData("<Button Content=\"{loc:Tr Key=About.Source}\" />", "About.Source")]
    public void The_xaml_key_check_finds_tr_keys(string xaml, string key) =>
        LiteralKeys(xaml, xaml: true).Should().Equal(key);

    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.en.resx")]
    [InlineData("Strings.es.resx")]
    public void No_empty_texts(string file) =>
        Read(file).Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => kv.Key).Should().BeEmpty();
}
