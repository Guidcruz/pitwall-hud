using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;

namespace PitWall.App.Tests;

/// <summary>
/// Critério do redesenho (docs/10, docs/03 §1): a tela Overlays cabe sem rolagem na janela de 1440×810, nos três
/// idiomas, com o "Mostrar em" em frase numa linha inteira sem corte (no Radar, também o modo). Medido com a tela de
/// verdade (o XAML, o tema e as fontes do app), fora da janela: sem HWND, nada aparece na tela.
/// </summary>
[Collection("Loc")]
public class OverlaysPageLayoutTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-layout-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>Folga para o arredondamento do layout (UseLayoutRounding).</summary>
    private const double Slack = 0.5;

    /// <summary>
    /// Folga mínima do "Mostrar em" (decisão do Guilherme de 2026-11-18: os três idiomas numa linha, com folga): a frase
    /// mais longa, a do Radar com o modo, precisa sobrar pelo menos isto, para uma fonte ou uma moldura um pouco
    /// diferente não cortar.
    /// </summary>
    private const double ShowInMargin = 8;

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Fits_without_scrolling_at_1440x810(string culture)
    {
        var report = WpfHost.Run(() => Measure(culture));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Fact]
    public void The_measurement_catches_a_cut_show_in()
    {
        // Prova do teste: numa janela estreita o "Mostrar em" do Radar não cabe e aparece como cortado; numa baixa, a
        // tela rola.
        var report = WpfHost.Run(() => Measure("es", clientWidth: 1100, clientHeight: 640));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("Mostrar em cortado", StringComparison.Ordinal));
        report.Problems.Should().Contain(p => p.StartsWith("rola", StringComparison.Ordinal));
    }

    private sealed record Report(List<string> Problems, string Log);

    private Report Measure(string culture, double? clientWidth = null, double? clientHeight = null)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var dir = Path.Combine(_root, culture + (clientWidth is null ? "" : "-small"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(dir)));
        var vm = new OverlaysPageViewModel(settings, (_, _) => { }, () => { }, new FakeHotkeys());

        // A janela de 1440×810 (MainWindow, Width/Height) menos a moldura do Windows; à esquerda a navegação de 208 px e
        // em cima a barra de 56 px (tokens do grupo layout). A moldura é a barra de título com a borda e, em volta, a
        // borda de redimensionar (no Windows 11 a 100 %: 8, 31, 8 e 8 px).
        var nonClient = SystemParameters.WindowNonClientFrameThickness;
        var resize = SystemParameters.WindowResizeBorderThickness;
        var frame = new Thickness(nonClient.Left + resize.Left, nonClient.Top + resize.Top,
            nonClient.Right + resize.Right, nonClient.Bottom + resize.Bottom);
        var app = Application.Current.Resources;
        var width = (clientWidth ?? 1440 - frame.Left - frame.Right) - (double)app["NavWidth"];
        var height = (clientHeight ?? 810 - frame.Top - frame.Bottom) - (double)app["AppBarHeight"];

        // O que a janela passa para a página (estilo AppWindow).
        var host = new Border
        {
            Width = width,
            Height = height,
            Child = new OverlaysPage { DataContext = vm },
        };
        host.SetResourceReference(TextElement.ForegroundProperty, "Text");
        TextElement.SetFontFamily(host, (FontFamily)app["FontUi"]);
        TextElement.SetFontSize(host, 15);
        TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
        host.UseLayoutRounding = true;
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();

        var problems = new List<string>();
        var log = new List<string> { $"{culture}: área {width:0}×{height:0} (moldura {frame})" };

        // As fontes são as do app (sem elas o WPF cairia numa do sistema e a medida não valeria).
        foreach (var key in new[] { "FontUi", "FontDisplay", "FontMono" })
        {
            var typeface = new Typeface((FontFamily)app[key], FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            if (!typeface.TryGetGlyphTypeface(out var glyphs) || !glyphs.FontUri.ToString().Contains("PitWall.UI", StringComparison.Ordinal))
                problems.Add($"fonte {key} não é a do app");
        }

        var page = (OverlaysPage)host.Child;
        var scroller = (ScrollViewer)page.FindName("Scroller");
        log.Add($"altura do conteúdo {scroller.ExtentHeight:0.#} na área de {scroller.ViewportHeight:0.#} (sobra {scroller.ViewportHeight - scroller.ExtentHeight:0.#})");
        if (scroller.ExtentHeight > scroller.ViewportHeight + Slack)
            problems.Add($"rola: {scroller.ExtentHeight:0.#} de conteúdo em {scroller.ViewportHeight:0.#}");

        var strip = (Border)page.FindName("RulesStrip");
        log.Add($"faixa das regras {strip.ActualHeight:0.#} px");
        if (strip.ActualHeight > 52 + Slack)
            problems.Add($"faixa das regras em duas linhas: {strip.ActualHeight:0.#} px");

        foreach (var text in Named<TextBlock>(page, "ShowIn"))
        {
            var card = (OverlayCard)text.DataContext;
            var (natural, shown) = Natural(text);
            log.Add($"Mostrar em {card.Short}: {natural:0.#} de {shown:0.#} px · {text.Text}");
            if (natural > shown + Slack)
                problems.Add($"Mostrar em cortado no {card.Short}: \"{text.Text}\" ({natural:0.#} px em {shown:0.#})");
            else if (shown - natural < ShowInMargin)
                problems.Add($"Mostrar em sem folga no {card.Short}: \"{text.Text}\" (sobram {shown - natural:0.#} px, " +
                             $"o mínimo é {ShowInMargin})");
            // A dica tem a frase longa: sem o corte, ela não some.
            if (string.IsNullOrEmpty(card.ShowInTip))
                problems.Add($"Mostrar em sem dica no {card.Short}");
        }
        foreach (var text in Named<TextBlock>(page, "Desc").Concat(Named<TextBlock>(page, "CardName")))
        {
            var (natural, shown) = Natural(text);
            if (natural > shown + Slack)
                problems.Add($"texto do cartão cortado: \"{text.Text}\" ({natural:0.#} px em {shown:0.#})");
        }
        foreach (var footer in Named<DockPanel>(page, "Footer"))
        {
            var used = footer.Children.OfType<FrameworkElement>().Where(c => c.Visibility == Visibility.Visible)
                .Sum(c => c.DesiredSize.Width);
            var card = (OverlayCard)footer.DataContext;
            log.Add($"rodapé {card.Short}: {used:0.#} de {footer.ActualWidth:0.#} px");
            if (used > footer.ActualWidth + Slack)
                problems.Add($"rodapé do {card.Short} não cabe: {used:0.#} px em {footer.ActualWidth:0.#}");
        }

        // A folga da faixa das regras numa linha só (medida por último: medir sem limite mexe no layout).
        var stripWidth = strip.ActualWidth - strip.Padding.Left - strip.Padding.Right - 2;
        var rules = (FrameworkElement)strip.Child;
        rules.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        log.Add($"faixa das regras numa linha: {rules.DesiredSize.Width:0.#} de {stripWidth:0.#} px");

        page.DataContext = null;
        host.Child = null;
        return new Report(problems, string.Join(Environment.NewLine, log));
    }

    /// <summary>A largura que o texto pede numa linha e a que ele ocupa na tela (menor = cortado com "…").</summary>
    private static (double Natural, double Shown) Natural(TextBlock text)
    {
        var shown = text.ActualWidth;
        var formatted = new FormattedText(text.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.White,
            null, TextOptions.GetTextFormattingMode(text), VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return (formatted.WidthIncludingTrailingWhitespace, shown);
    }

    private static IEnumerable<T> Named<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T element && element.Name == name)
                yield return element;
            foreach (var inner in Named<T>(child, name))
                yield return inner;
        }
    }
}
