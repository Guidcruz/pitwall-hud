using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using PitWall.App.Pages;
using PitWall.Settings;
using PitWall.UI.Theme;

namespace PitWall.App.Tests;

/// <summary>
/// A rodada "tema claro" (2026-11-23, docs/02 §Na rodada "tema claro"): as cores fixas, escuras no tema claro, viraram tokens por
/// tema. No escuro, cada token novo tem a cor fixa de antes (a interface não muda); no claro, o texto tem contraste de pelo
/// menos 4,5:1 e as bordas de 3:1 sobre as superfícies em que aparecem. O acento da interface (<c>AppAcc*</c>) tem um valor
/// por tema e acento; as chaves <c>Acc*</c>, que os overlays também usam, ficam iguais nos dois temas. Sem janela: o tema de
/// cada caso fica num contêiner por cima do tema do app.
/// </summary>
[Collection("Loc")]
public class ThemeColorTests
{
    private const string Base = "pack://application:,,,/PitWall.UI;component/Theme/";

    private static readonly AccentColor[] Accents = Enum.GetValues<AccentColor>();

    // ---- O escuro igual ao de antes -------------------------------------------------------------------------------------

    [Theory]
    [InlineData("ErrorBg", "#2A1414")]          // o fundo das mensagens de erro (faixas da janela, Backup, Ajuda)
    [InlineData("DangerBg", "#3A1414")]         // o "Confirmar exclusão" e o "Restaurar padrões"
    [InlineData("DangerText", "#FF9A9A")]       // o texto do Button.Danger
    [InlineData("DangerBd", "#7A2E2E")]         // a borda do Button.Danger
    [InlineData("ControlBd", "#5A6170")]        // a caixa e o anel desmarcados
    [InlineData("Text2", "#C9CED6")]            // o texto do selo "Em breve"
    [InlineData("TextMuted", "#9AA1AD")]        // os passos da introdução, a etiqueta do Backup
    [InlineData("TextFaint", "#6C7380")]        // o passo que ainda vem na introdução
    [InlineData("SwitchOff", "#3A404C")]        // o trilho da chave desligada (o claro mudou na decisão de 23/11)
    public void The_dark_tokens_are_the_fixed_colors_of_before(string key, string before) =>
        WpfHost.Run(() => ColorOf(Load("Themes/Dark.xaml"), key)).Should().Be(Hex(before), $"no escuro, {key} é a cor fixa de antes");

    [Theory]
    [InlineData("ChipBg", "NeutralChipBg")]     // "Em breve", o chip "Classe"
    [InlineData("ChipSuccessBg", "SuccessBg")]  // "Ativo", a faixa "Agora", as mensagens de sucesso
    [InlineData("ChipSuccessBd", "SuccessBd")]  // a borda da faixa "Agora"
    [InlineData("SuccessText", "Success")]      // o verde de texto, bolinha e marca
    [InlineData("ErrorText", "Danger")]         // o vermelho das mensagens de erro
    [InlineData("FastestLapText", "RaceFastestLap")] // a melhor volta no painel de diagnóstico
    public void The_dark_tokens_are_the_fixed_resources_of_before(string key, string fixedKey)
    {
        var (dark, before) = WpfHost.Run(() => (ColorOf(Load("Themes/Dark.xaml"), key), ColorOf(Load("Colors.xaml"), fixedKey)));
        dark.Should().Be(before, $"no escuro, {key} é o {fixedKey} de antes");
    }

    [Fact]
    public void The_app_accent_in_the_dark_theme_is_the_accent_of_before()
    {
        var pairs = new[] { ("AppAccText", "Acc"), ("AppAccHi", "AccHi"), ("AppAccBg", "AccBg"), ("AppAccBd", "AccBd"), ("AppAccBd2", "AccBd2") };
        foreach (var accent in Accents)
        {
            var (app, overlay) = WpfHost.Run(() => (Load(ThemeManager.AppAccentUri(AppTheme.Dark, accent)), Load($"Accents/{accent}.xaml")));
            foreach (var (appKey, key) in pairs)
                WpfHost.Run(() => ColorOf(app, appKey)).Should().Be(WpfHost.Run(() => ColorOf(overlay, key)),
                    $"no escuro, {appKey} do {accent} é o {key} de antes");
        }
    }

    [Fact]
    public void The_light_app_accent_is_not_the_dark_one()
    {
        // Antes, o AccBg (#261916 no laranja) pintava as siglas dos cartões e o selo de apoiador de escuro também no claro.
        foreach (var accent in Accents)
        {
            var (dark, light) = WpfHost.Run(() => (Load(ThemeManager.AppAccentUri(AppTheme.Dark, accent)),
                Load(ThemeManager.AppAccentUri(AppTheme.Light, accent))));
            foreach (var key in new[] { "AppAccText", "AppAccHi", "AppAccBg", "AppAccBd", "AppAccBd2" })
                WpfHost.Run(() => ColorOf(light, key)).Should().NotBe(WpfHost.Run(() => ColorOf(dark, key)), $"{key} do {accent} muda no claro");
        }
    }

    // ---- O contraste no claro -------------------------------------------------------------------------------------------

    /// <summary>As superfícies do tema em que o texto do app aparece.</summary>
    private static readonly string[] Surfaces = ["Bg", "Surface1", "Surface2", "Surface3", "Inset", "NavActive"];

    public static TheoryData<string, string, string, double> LightPairs()
    {
        var data = new TheoryData<string, string, string, double>();
        foreach (var accent in Accents)
        {
            // O acento como texto (siglas, mensagens, "alterada", o título da seção escolhida).
            foreach (var surface in Surfaces.Append("AppAccBg"))
            {
                data.Add(accent.ToString(), "AppAccText", surface, Wcag.Text);
                data.Add(accent.ToString(), "AppAccHi", surface, Wcag.Text);
            }
            // As bordas no acento (banners, cartão marcado).
            foreach (var surface in new[] { "Bg", "Surface2", "AppAccBg" })
            {
                data.Add(accent.ToString(), "AppAccBd", surface, Wcag.Graphic);
                data.Add(accent.ToString(), "AppAccBd2", surface, Wcag.Graphic);
            }
        }
        const string amber = nameof(AccentColor.Amber);
        data.Add(amber, "Text", "ErrorBg", Wcag.Text);              // a mensagem de erro
        foreach (var surface in new[] { "Bg", "Surface2", "ErrorBg" })
            data.Add(amber, "ErrorText", surface, Wcag.Text);        // o texto de erro
        data.Add(amber, "DangerText", "DangerBg", Wcag.Text);        // a confirmação de excluir e restaurar
        data.Add(amber, "DangerBd", "DangerBg", Wcag.Graphic);
        foreach (var surface in new[] { "Bg", "Surface2" })
        {
            data.Add(amber, "DangerText", surface, Wcag.Text);       // o Button.Danger sem fundo
            data.Add(amber, "DangerBd", surface, Wcag.Graphic);
            data.Add(amber, "SuccessText", surface, Wcag.Text);      // as bolinhas e o "Grátis"
            data.Add(amber, "FastestLapText", surface, Wcag.Text);   // o painel de diagnóstico
        }
        data.Add(amber, "Text2", "ChipBg", Wcag.Text);               // "Em breve"
        data.Add(amber, "TextMuted", "ChipBg", Wcag.Text);           // o chip "Classe"
        data.Add(amber, "SuccessText", "ChipSuccessBg", Wcag.Text);  // "Ativo", a faixa "Agora"
        data.Add(amber, "Text", "ChipSuccessBg", Wcag.Text);         // a frase da faixa "Agora" e a mensagem de sucesso
        data.Add(amber, "TextMuted", "Surface3", Wcag.Text);         // o número do passo e a marca do jogo não achado
        foreach (var surface in new[] { "Bg", "Surface2", "Surface3", "Inset" })
        {
            data.Add(amber, "ControlBd", surface, Wcag.Graphic);     // a caixa e o anel desmarcados
            data.Add(amber, "TextFaint", surface, Wcag.Graphic);     // bordas desmarcadas, o "⋮⋮", o desabilitado
        }
        foreach (var surface in new[] { "Bg", "Surface1", "Surface2", "Surface3", "Inset" })
            data.Add(amber, "SwitchOff", surface, Wcag.Graphic);     // o trilho da chave desligada
        return data;
    }

    [Theory]
    [MemberData(nameof(LightPairs))]
    public void The_light_theme_has_the_minimum_contrast(string accent, string foreground, string background, double minimum)
    {
        var (fg, bg) = WpfHost.Run(() =>
        {
            var resources = Light(Enum.Parse<AccentColor>(accent));
            return (ColorOf(resources, foreground), ColorOf(resources, background));
        });
        Wcag.Contrast(fg, bg).Should().BeGreaterThanOrEqualTo(minimum, $"{foreground} sobre {background} no claro ({accent})");
    }

    [Fact]
    public void The_contrast_check_catches_the_old_light_colors()
    {
        // Prova do teste: no claro, o AccBg de antes (fixo, #261916) era escuro, e o acento laranja (#FF6A2B) como texto no
        // branco não chegava a 4,5:1; o text-muted claro sobre o neutralChipBg fixo (#262B35) também não.
        Wcag.Contrast(Hex("#FF6A2B"), Hex("#FFFFFF")).Should().BeLessThan(Wcag.Text);
        Wcag.Contrast(Hex("#5A6170"), Hex("#262B35")).Should().BeLessThan(Wcag.Text);
        Wcag.Contrast(Hex("#3DD68C"), Hex("#FFFFFF")).Should().BeLessThan(Wcag.Graphic);
        // E os da decisão de 23/11: o trilho da chave desligada (#C9CED6) contra o botão branco e o text-faint (#8A919D) no bg.
        Wcag.Contrast(Hex("#C9CED6"), Hex("#FFFFFF")).Should().BeLessThan(Wcag.Graphic);
        Wcag.Contrast(Hex("#8A919D"), Hex("#F4F5F7")).Should().BeLessThan(Wcag.Graphic);
    }

    [Fact]
    public void The_light_text_faint_is_not_weaker_than_the_dark_one()
    {
        // Decisão de 23/11: o text-faint claro passa a #6C7380 (4,4:1 sobre o bg), pelo menos o contraste do escuro (4,0:1).
        var ((darkFaint, darkBg), (lightFaint, lightBg)) = WpfHost.Run(() =>
        {
            var (dark, light) = (Load("Themes/Dark.xaml"), Load("Themes/Light.xaml"));
            return ((ColorOf(dark, "TextFaint"), ColorOf(dark, "Bg")), (ColorOf(light, "TextFaint"), ColorOf(light, "Bg")));
        });
        Wcag.Contrast(lightFaint, lightBg).Should().BeGreaterThanOrEqualTo(Wcag.Contrast(darkFaint, darkBg));
    }

    [Fact]
    public void The_light_switch_track_stands_out_from_the_white_knob()
    {
        // O botão da chave é branco nos dois temas (docs/02, componente 3); no claro, o trilho desligado tem 3:1 contra ele.
        var track = WpfHost.Run(() => ColorOf(Load("Themes/Light.xaml"), "SwitchOff"));
        Wcag.Contrast(track, Colors.White).Should().BeGreaterThanOrEqualTo(Wcag.Graphic);
        // Ligada (decisão de 23/11), nos 5 acentos: o trilho no AppAccText contra o botão branco.
        foreach (var accent in Accents)
        {
            var on = WpfHost.Run(() => ColorOf(Light(accent), "AppAccText"));
            Wcag.Contrast(on, Colors.White).Should().BeGreaterThanOrEqualTo(Wcag.Graphic, $"a chave ligada no {accent}");
        }
        // Prova: o acc cheio de antes, no verde, contra o botão branco.
        Wcag.Contrast(Hex("#3DD68C"), Colors.White).Should().BeLessThan(Wcag.Graphic);
    }

    // ---- Os elementos corrigidos pegam a cor do tema --------------------------------------------------------------------

    [Theory]
    [InlineData("Light", "Amber", "Badge.Soon", "ChipBg", "Text2")]
    [InlineData("Light", "Amber", "Badge.Active", "ChipSuccessBg", "SuccessText")]
    [InlineData("Dark", "Amber", "Badge.Soon", "ChipBg", "Text2")]
    [InlineData("Dark", "Amber", "Badge.Active", "ChipSuccessBg", "SuccessText")]
    public void The_badges_take_their_colors_from_the_theme(string theme, string accent, string style, string background, string text)
    {
        var (paint, expected) = WpfHost.Run(() =>
        {
            var resources = Resources(Enum.Parse<AppTheme>(theme), Enum.Parse<AccentColor>(accent));
            var badge = new Border { Style = (Style)Application.Current.Resources[style], Child = new TextBlock { Text = "x" } };
            var host = new Border { Resources = resources, Child = badge };
            LayoutProbe.Layout(host, 200, 40);
            var colors = (Solid(badge.Background), Solid(TextElement.GetForeground(badge)));
            host.Child = null;
            return (colors, (ColorOf(resources, background), ColorOf(resources, text)));
        });
        paint.Should().Be(expected, $"o {style} usa {background} e {text} do tema {theme}");
        Wcag.Contrast(paint.Item2, paint.Item1).Should().BeGreaterThanOrEqualTo(Wcag.Text, $"o texto do {style} no tema {theme}");
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void The_deactivate_button_takes_its_colors_from_the_theme(string theme)
    {
        // A confirmação de excluir o perfil e de restaurar os padrões: Button.Danger com o fundo DangerBg (antes,
        // #3A1414 fixo e a borda #7A2E2E; nasceu no "Desativar" da antiga tela de Ativação).
        var (paint, expected) = WpfHost.Run(() =>
        {
            var resources = Resources(Enum.Parse<AppTheme>(theme), AccentColor.Amber);
            var button = new Button { Style = (Style)Application.Current.Resources["Button.Danger"], Content = "x" };
            button.SetResourceReference(Control.BackgroundProperty, "DangerBg");
            var host = new Border { Resources = resources, Child = button };
            LayoutProbe.Layout(host, 200, 60);
            var colors = (Solid(button.Background), Solid(button.BorderBrush), Solid(button.Foreground));
            host.Child = null;
            return (colors, (ColorOf(resources, "DangerBg"), ColorOf(resources, "DangerBd"), ColorOf(resources, "DangerText")));
        });
        paint.Should().Be(expected);
        Wcag.Contrast(paint.Item3, paint.Item1).Should().BeGreaterThanOrEqualTo(Wcag.Text);
        Wcag.Contrast(paint.Item2, paint.Item1).Should().BeGreaterThanOrEqualTo(theme == "Light" ? Wcag.Graphic : 1.5,
            "a borda aparece sobre o fundo (no escuro, a de antes)");
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void The_now_strip_takes_its_colors_from_the_theme(string theme)
    {
        // A faixa "Agora" da Tela dos overlays (Configurações): antes, SuccessBg e SuccessBd fixos, escuros no claro.
        var (paint, expected) = WpfHost.Run(() =>
        {
            var resources = Resources(Enum.Parse<AppTheme>(theme), AccentColor.Amber);
            var section = new ScreenSection();
            var host = LayoutProbe.Host(section, 1100, 700);
            host.Resources = resources;
            LayoutProbe.Layout(host, 1100, 700);
            var strip = (Border)section.FindName("NowStrip");
            var colors = (Solid(strip.Background), Solid(strip.BorderBrush));
            host.Child = null;
            return (colors, (ColorOf(resources, "ChipSuccessBg"), ColorOf(resources, "ChipSuccessBd")));
        });
        paint.Should().Be(expected);
    }

    [Theory]
    [InlineData("Light", "Amber")]
    [InlineData("Light", "Green")]
    [InlineData("Dark", "Amber")]
    [InlineData("Dark", "Green")]
    public void The_checked_radio_card_draws_the_ring_and_the_dot_in_the_accent_of_the_theme(string theme, string accent)
    {
        // Decisão de 23/11: o acento como linha e ícone sobre as superfícies é o AppAccText (no escuro, o próprio acc; no
        // claro, pelo menos 4,5:1). O RadioCard marcado: o anel e a bolinha.
        var (paint, expected, surface) = WpfHost.Run(() =>
        {
            var (themeValue, accentValue) = (Enum.Parse<AppTheme>(theme), Enum.Parse<AccentColor>(accent));
            var resources = Resources(themeValue, accentValue);
            var radio = new RadioButton { Style = (Style)Application.Current.Resources["RadioCard"], Content = "x", IsChecked = true };
            var host = new Border { Resources = resources, Child = radio };
            LayoutProbe.Layout(host, 300, 80);
            var ring = (Border)radio.Template.FindName("Ring", radio);
            var dot = (System.Windows.Shapes.Ellipse)radio.Template.FindName("Dot", radio);
            var colors = (Solid(ring.BorderBrush), Solid(dot.Fill));
            host.Child = null;
            var acc = themeValue == AppTheme.Dark
                ? ColorOf(Load($"Accents/{accentValue}.xaml"), "Acc")
                : ColorOf(resources, "AppAccText");
            return (colors, (acc, acc), ColorOf(resources, "AppAccBg"));
        });
        paint.Should().Be(expected, theme == "Dark" ? "no escuro, o acento de antes" : "no claro, o AppAccText");
        if (theme == "Light")
            Wcag.Contrast(paint.Item1, surface).Should().BeGreaterThanOrEqualTo(Wcag.Graphic, "o anel sobre o fundo do cartão marcado");
    }

    [Theory]
    [InlineData("Switch", "Light", "Amber")]
    [InlineData("SwitchRow", "Light", "Green")]
    [InlineData("SwitchCompact", "Light", "Green")]
    [InlineData("SwitchCompact", "Light", "Violet")]
    [InlineData("Switch", "Dark", "Amber")]
    [InlineData("SwitchCompact", "Dark", "Green")]
    public void The_switch_track_on_is_the_accent_of_the_theme(string style, string theme, string accent)
    {
        // Decisão do Guilherme de 23/11: a chave ligada usa o AppAccText (no escuro, o próprio acc, como antes; no claro, pelo
        // menos 3:1 contra o botão branco e contra a superfície; antes, o acc cheio dava 1,9:1 no verde).
        var (track, knob, expected, surface) = WpfHost.Run(() =>
        {
            var (themeValue, accentValue) = (Enum.Parse<AppTheme>(theme), Enum.Parse<AccentColor>(accent));
            var resources = Resources(themeValue, accentValue);
            var toggle = new CheckBox { Style = (Style)Application.Current.Resources[style], IsChecked = true };
            var host = new Border { Resources = resources, Child = toggle };
            LayoutProbe.Layout(host, 400, 80);
            var colors = (Solid(((Border)toggle.Template.FindName("Track", toggle)).Background),
                Solid(((System.Windows.Shapes.Ellipse)toggle.Template.FindName("Knob", toggle)).Fill));
            host.Child = null;
            var acc = themeValue == AppTheme.Dark
                ? ColorOf(Load($"Accents/{accentValue}.xaml"), "Acc")
                : ColorOf(resources, "AppAccText");
            return (colors.Item1, colors.Item2, acc, ColorOf(resources, "Surface2"));
        });
        track.Should().Be(expected, theme == "Dark" ? "no escuro, o acento de antes" : "no claro, o AppAccText");
        if (theme == "Light")
        {
            Wcag.Contrast(track, knob).Should().BeGreaterThanOrEqualTo(Wcag.Graphic, "o botão branco sobre o trilho ligado");
            Wcag.Contrast(track, surface).Should().BeGreaterThanOrEqualTo(Wcag.Graphic, "o trilho ligado sobre o cartão");
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void The_switch_track_off_takes_its_color_from_the_theme(string theme)
    {
        var (track, knob, expected) = WpfHost.Run(() =>
        {
            var resources = Resources(Enum.Parse<AppTheme>(theme), AccentColor.Amber);
            var toggle = new CheckBox { Style = (Style)Application.Current.Resources["SwitchCompact"], IsChecked = false };
            var host = new Border { Resources = resources, Child = toggle };
            LayoutProbe.Layout(host, 200, 60);
            var colors = (Solid(((Border)toggle.Template.FindName("Track", toggle)).Background),
                Solid(((System.Windows.Shapes.Ellipse)toggle.Template.FindName("Knob", toggle)).Fill));
            host.Child = null;
            return (colors.Item1, colors.Item2, ColorOf(resources, "SwitchOff"));
        });
        track.Should().Be(expected);
        if (theme == "Light")
            Wcag.Contrast(track, knob).Should().BeGreaterThanOrEqualTo(Wcag.Graphic, "o botão branco sobre o trilho desligado");
    }

    [Theory]
    [InlineData("Amber")]
    [InlineData("Green")]
    public void The_intro_preview_row_follows_the_accent_like_the_overlay(string accent)
    {
        // A sua linha na prévia da introdução (o desenho do overlay): o acento a 20 % e o contorno a 0x8C/255 (antes, o laranja
        // fixo #33FF6A2B e #8CFF6A2B), e o nome no AccHi (#FF8A57), como no overlay. O acento fica nos recursos da janela, por
        // cima do do app: os pincéis PreviewMeBg e PreviewMeBd pegam o AccColor de lá.
        var (row, expected) = WpfHost.Run(() =>
        {
            var accentDictionary = Load($"Accents/{accent}.xaml");
            var window = new PitWall.App.Onboarding.OnboardingWindow();
            window.Resources.MergedDictionaries.Add(accentDictionary);
            var template = (DataTemplate)window.Resources["PreviewRowTemplate"];
            var presenter = new ContentPresenter
            {
                ContentTemplate = template,
                Content = new PitWall.App.Onboarding.PreviewRow("1", "7", "Você", "+0.4", IsMe: true),
            };
            var host = new Border { Child = presenter };
            host.Resources.MergedDictionaries.Add(window.Resources);
            LayoutProbe.Layout(host, 400, 40);
            var border = (Border)template.FindName("Row", presenter);
            var name = (TextBlock)template.FindName("Name", presenter);
            var background = (SolidColorBrush)border.Background;
            var outline = (SolidColorBrush)border.BorderBrush;
            var paint = (background.Color, background.Opacity, outline.Color, outline.Opacity, Solid(name.Foreground));
            host.Child = null;
            window.Close();
            return (paint, (Acc: ColorOf(accentDictionary, "Acc"), AccHi: ColorOf(accentDictionary, "AccHi")));
        });
        row.Item1.Should().Be(expected.Acc, "o fundo da sua linha é o acento");
        row.Item2.Should().BeApproximately(0.2, 0.001);
        row.Item3.Should().Be(expected.Acc, "o contorno também");
        Math.Round(row.Item4 * 255).Should().Be(0x8C, "o contorno a 55 %, como o #8CFF6A2B de antes");
        row.Item5.Should().Be(expected.AccHi, "o nome no AccHi, como no overlay");
    }

    // ---- Ajudantes -------------------------------------------------------------------------------------------------------

    private static ResourceDictionary Load(string relative) => Load(new Uri(Base + relative, UriKind.Absolute));

    private static ResourceDictionary Load(Uri uri) => new() { Source = uri };

    private static ResourceDictionary Light(AccentColor accent) => Resources(AppTheme.Light, accent);

    /// <summary>O tema e o acento da interface de um caso, como o ThemeManager monta (o acento dos overlays fica o do app).</summary>
    private static ResourceDictionary Resources(AppTheme theme, AccentColor accent)
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(Load(ThemeManager.ThemeUri(theme)));
        resources.MergedDictionaries.Add(Load(ThemeManager.AppAccentUri(theme, accent)));
        return resources;
    }

    private static Color ColorOf(ResourceDictionary dictionary, string key) => ((SolidColorBrush)dictionary[key]).Color;

    private static Color Solid(Brush brush) => ((SolidColorBrush)brush).Color;

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
