using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Onboarding;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;
using static PitWall.App.Tests.LayoutProbe;

namespace PitWall.App.Tests;

/// <summary>
/// Critério da L.23 (docs/03 §2 e §7, docs/10): as Configurações a 1440×810, nos três idiomas, com o trilho de 252 px sem
/// rolar, cada resumo numa linha e cada seção dentro do painel (a Tela dos overlays sem rolar; as outras cabem ou rolam só
/// no painel), sem nada cortado; e o passo 4 da introdução a 1100×720 num passo só, sem rolagem e sem corte. Medido com as
/// telas de verdade (o XAML, o tema e as fontes do app), fora da janela: sem HWND, nada aparece na tela. As telas são as do
/// PC do Guilherme (2K principal, ultrawide embaixo, 1080p à direita).
/// </summary>
[Collection("Loc")]
public class SettingsLayoutTests(ITestOutputHelper output) : IDisposable
{
    private static readonly MonitorInfo Qhd = new(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
    private static readonly MonitorInfo Ultrawide = new(@"\\.\DISPLAY2", new(-343, 1440, 5120, 1440), new(-343, 1440, 5120, 1392), 1.0, false);
    private static readonly MonitorInfo Full = new(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Ultrawide, Full, Qhd];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-setlayout-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            return 0;
        });
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("pt-BR", false, true)]
    [InlineData("en", false, true)]
    [InlineData("es", false, true)]
    [InlineData("pt-BR", true, false)]
    [InlineData("en", true, false)]
    [InlineData("es", true, false)]
    public void Settings_fit_at_1440x810(string culture, bool supporter, bool gameOpen)
    {
        // Com o jogo aberto, a frase "Agora" é a curta e o cartão da Tela 2 diz "o jogo está aqui"; fechado, a frase é a mais
        // longa (duas linhas).
        var report = WpfHost.Run(() => MeasureSettings(culture, supporter, gameOpen));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR", 1152, 648, true)]
    [InlineData("en", 1152, 648, true)]
    [InlineData("es", 1152, 648, true)]
    [InlineData("pt-BR", 1152, 648, false)]
    [InlineData("en", 1152, 648, false)]
    [InlineData("es", 1152, 648, false)]
    [InlineData("pt-BR", 980, 640, true)]
    [InlineData("en", 980, 640, true)]
    [InlineData("es", 980, 640, true)]
    [InlineData("pt-BR", 980, 640, false)]
    [InlineData("en", 980, 640, false)]
    [InlineData("es", 980, 640, false)]
    public void Settings_fit_in_the_small_window_sizes(string culture, int windowWidth, int windowHeight, bool gameOpen)
    {
        // Revisão 1 da L.23: a 1152×648 (Aparência do app; a janela encolhe sozinha num monitor 1366×768) e na largura mínima
        // da janela (980×640), a Tela dos overlays fica numa coluna só (a miniatura embaixo dos cartões), com os cartões
        // largos o bastante e nada cortado; rolar na vertical dentro do painel vale.
        var report = WpfHost.Run(() => MeasureSettings(culture, supporter: false, gameOpen, windowWidth, windowHeight));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("es", 1280, 720, true)]
    [InlineData("es", 1600, 900, false)]
    public void Settings_fit_at_1280x720_and_1600x900(string culture, int windowWidth, int windowHeight, bool narrow)
    {
        // A 1280×720 a seção tem 738 px, 4 abaixo do limite de 742: uma coluna; a 1600×900, duas colunas, como no canvas.
        var report = WpfHost.Run(() => MeasureSettings(culture, supporter: false, gameOpen: false, windowWidth, windowHeight));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
        report.Narrow.Should().Be(narrow);
    }

    [Fact]
    public void The_settings_measurement_catches_a_rail_that_scrolls_and_a_cut()
    {
        // Prova do teste: numa área baixa e estreita o trilho rola, e na largura padrão com a altura curta a Tela dos
        // overlays deixa de caber.
        var report = WpfHost.Run(() => MeasureSettings("es", supporter: false, gameOpen: false, clientWidth: 900, clientHeight: 420));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("trilho rola", StringComparison.Ordinal));
        report.Problems.Should().Contain(p => p.StartsWith("screens", StringComparison.Ordinal));
    }

    [Fact]
    public void The_measurement_catches_cards_squeezed_beside_the_thumbnail()
    {
        // Prova do teste: com a miniatura forçada ao lado dos cartões a 1152×648 (o leiaute de antes da revisão), os cartões
        // ficam com menos que o mínimo.
        var report = WpfHost.Run(() => MeasureSettings("es", supporter: false, gameOpen: true, 1152, 648, forceWide: true));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("cartões espremidos", StringComparison.Ordinal));
    }

    [Fact]
    public void Another_section_starts_at_the_top()
    {
        // Revisão 1 da L.23: trocar de seção volta a rolagem do painel para o topo, como nas telas de configurar.
        var (scrolled, after) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var dir = Path.Combine(_root, Guid.NewGuid().ToString("N"));
            var settings = new SettingsService(new SettingsStore(new AppPaths(dir)));
            var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
            var vm = new SettingsPageViewModel(settings, backups, Screens(settings, gameOpen: false), CultureInfo.GetCultureInfo("pt-BR"),
                NullLogger.Instance);
            var page = new SettingsPage { DataContext = vm };
            // Uma área baixa, em que a Tela dos overlays e a Aparência rolam.
            var host = Host(page, 1000, 280);
            vm.Select(SettingsSummaries.Screens);
            Layout(host, 1000, 280);
            var scroller = (ScrollViewer)page.FindName("SectionScroller");
            scroller.ScrollToVerticalOffset(100);
            Layout(host, 1000, 280);
            var before = scroller.VerticalOffset;
            vm.Select(SettingsSummaries.Appearance);
            Layout(host, 1000, 280);
            var extent = scroller.ExtentHeight - scroller.ViewportHeight;
            var offset = scroller.VerticalOffset;
            page.DataContext = null;
            host.Child = null;
            extent.Should().BeGreaterThan(100, "a Aparência também rola nessa altura, senão o teste não prova nada");
            return (before, offset);
        });
        scrolled.Should().Be(100);
        after.Should().Be(0);
    }

    [Theory]
    [InlineData("pt-BR", true)]
    [InlineData("en", true)]
    [InlineData("es", true)]
    [InlineData("pt-BR", false)]
    [InlineData("en", false)]
    [InlineData("es", false)]
    public void Intro_step_4_fits_at_1100x720_without_scrolling(string culture, bool firstRun)
    {
        var report = WpfHost.Run(() => MeasureIntro(culture, firstRun));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Intro_step_4_has_nothing_cut_in_the_smallest_intro_window(string culture)
    {
        // Revisão 1 da L.23: na janela mínima da introdução (900×620) o passo 4 pode rolar e as descrições ir a 3 linhas,
        // mas nada fica cortado nem mais largo que a janela.
        var report = WpfHost.Run(() => MeasureIntro(culture, firstRun: true, windowWidth: 900, windowHeight: 620, strict: false));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Intro_step_4_has_nothing_cut_on_the_1080p_at_150_percent(string culture)
    {
        // L.34 (decisão do Guilherme de 27/11): na 1080p a 150 % a introdução encolhe para 1026×672 lógicos
        // (WindowSizes.FitOnScreen). Ali o passo 4 pode rolar (o registro diz quanto), mas nada fica cortado.
        var report = WpfHost.Run(() => MeasureIntro(culture, firstRun: true, windowWidth: 1026, windowHeight: 672, strict: false));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Fact]
    public void The_intro_measurement_catches_scrolling()
    {
        // Prova do teste: na janela mínima da introdução (900×620) o passo 4 rola.
        var report = WpfHost.Run(() => MeasureIntro("es", firstRun: true, windowWidth: 900, windowHeight: 620));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("o passo 4 rola", StringComparison.Ordinal));
    }

    /// <param name="Narrow">A Tela dos overlays numa coluna só (só nas Configurações).</param>
    private sealed record Report(List<string> Problems, string Log, bool? Narrow = null);

    private OverlayScreenService Screens(SettingsService settings, bool gameOpen)
    {
        var game = new GameConnector { Window = gameOpen ? new ScreenRect(-343, 1440, 5120, 1440) : null };
        return new OverlayScreenService(settings, () => game, NullLogger.Instance, () => Three);
    }

    /// <param name="forceWide">Prende a Tela dos overlays no leiaute de duas colunas (só para a prova do teste).</param>
    private Report MeasureSettings(string culture, bool supporter, bool gameOpen, double windowWidth = 1440, double windowHeight = 810,
        double? clientWidth = null, double? clientHeight = null, bool forceWide = false)
    {
        // O tamanho padrão é o do canvas: lá a Tela dos overlays cabe sem rolar e a miniatura fica ao lado dos cartões.
        var standard = windowWidth == 1440 && windowHeight == 810;
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        // A pasta de dados com o nome de sempre, para o resumo "Documents\PitWallHUD" ter o tamanho de verdade.
        var dir = Path.Combine(_root, Guid.NewGuid().ToString("N"), "Documents", "PitWallHUD");
        var settings = new SettingsService(new SettingsStore(new AppPaths(dir)));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        var vm = new SettingsPageViewModel(settings, backups, Screens(settings, gameOpen), CultureInfo.GetCultureInfo("pt-BR"),
            NullLogger.Instance);

        // A janela (MainWindow) menos a moldura do Windows; à esquerda a navegação de 208 px e em cima a barra do app (56 px),
        // tokens do grupo layout.
        var frame = Frame();
        var app = Application.Current.Resources;
        var width = (clientWidth ?? windowWidth - frame.Left - frame.Right) - (double)app["NavWidth"];
        var height = (clientHeight ?? windowHeight - frame.Top - frame.Bottom) - (double)app["AppBarHeight"];
        var page = new SettingsPage { DataContext = vm };
        var host = Host(page, width, height);
        bool? narrow = null;

        var problems = new List<string>();
        var log = new List<string>
        {
            $"Configurações {culture} {windowWidth}×{windowHeight}{(supporter ? " apoiador" : "")}{(gameOpen ? " jogo aberto" : "")}: área {width:0}×{height:0}",
        };
        try
        {
            Layout(host, width, height);
            var rail = (ScrollViewer)page.FindName("RailScroller");
            log.Add($"trilho: {rail.ExtentHeight:0} de {rail.ViewportHeight:0} px");
            // O trilho cabe sem rolar no tamanho padrão; numa janela mais baixa ele rola (como a tela Overlays, docs/03 §1).
            if ((standard || clientHeight is not null) && rail.ExtentHeight > rail.ViewportHeight + Slack)
                problems.Add($"trilho rola: {rail.ExtentHeight:0} px em {rail.ViewportHeight:0}");
            problems.AddRange(Cuts((FrameworkElement)page.FindName("SectionRail"), "trilho"));
            var widest = CheckRailSummaries(rail, problems);
            log.Add($"resumo mais largo do trilho: {widest:0} px · " + string.Join(" | ", vm.Sections.Select(s => s.Summary)));

            var panel = (FrameworkElement)page.FindName("SectionPanel");
            var scroller = (ScrollViewer)page.FindName("SectionScroller");
            var body = (FrameworkElement)page.FindName("SectionBody");
            foreach (var key in SettingsSummaries.Keys)
            {
                vm.Select(key);
                // O "?" aberto também cabe (a explicação entra em cima do corpo).
                foreach (var help in new[] { false, true })
                {
                    vm.IsHelpOpen = help;
                    Layout(host, width, height);
                    var scrolls = scroller.ExtentHeight > scroller.ViewportHeight + Slack;
                    var where = key + (help ? " com o ?" : "");
                    log.Add($"  {where}: {scroller.ExtentHeight:0} de {scroller.ViewportHeight:0} px{(scrolls ? " (rola no painel)" : "")}");
                    // A Tela dos overlays cabe sem rolar (como no canvas), com o "?" fechado; as outras podem rolar no painel.
                    if (standard && key == SettingsSummaries.Screens && !help && scrolls)
                        problems.Add($"{where}: rola ({scroller.ExtentHeight:0} px em {scroller.ViewportHeight:0})");
                    if (body.DesiredSize.Width > scroller.ViewportWidth + Slack)
                        problems.Add($"{where}: mais largo que o painel ({body.DesiredSize.Width:0} px em {scroller.ViewportWidth:0})");
                    if (panel.ActualHeight > height + Slack || scroller.ViewportHeight <= 0)
                        problems.Add($"{where}: o painel não ficou dentro da tela ({panel.ActualHeight:0} px)");
                    problems.AddRange(Cuts(panel, where));
                }
            }

            // A faixa "Agora": a escala à direita numa linha, a frase quebra se precisar.
            vm.Select(SettingsSummaries.Screens);
            vm.IsHelpOpen = false;
            Layout(host, width, height);
            var section = LayoutProbe.Descendants<ScreenSection>(page).Single();
            narrow = section.IsNarrow;
            var thumbs = (FrameworkElement)section.FindName("ThumbBox");
            if (forceWide)
            {
                // O leiaute de antes da revisão, preso à mão (a largura não muda, então a seção não o desfaz).
                ((ColumnDefinition)section.FindName("GapColumn")).Width = new GridLength(ScreenSection.Gap);
                ((ColumnDefinition)section.FindName("ThumbColumn")).Width = new GridLength(ScreenSection.ThumbBoxWidth);
                Grid.SetRow(thumbs, 0);
                Grid.SetColumn(thumbs, 2);
                Layout(host, width, height);
            }
            var scale = (TextBlock)section.FindName("ScaleNote");
            var now = (TextBlock)section.FindName("NowText");
            var cards = (FrameworkElement)section.FindName("Cards");
            var sectionWidth = ((FrameworkElement)section.FindName("Root")).ActualWidth;
            log.Add($"Tela dos overlays: {sectionWidth:0} px de largura, {(section.IsNarrow ? "uma coluna" : "duas colunas")}; " +
                    $"cartões {cards.ActualWidth:0} px; miniatura {thumbs.ActualWidth:0}×{thumbs.ActualHeight:0} px");
            log.Add($"Agora: \"{now.Text}\" {now.ActualWidth:0}×{now.ActualHeight:0} · escala {Natural(scale):0} px");
            if (now.ActualWidth < 200)
                problems.Add($"Agora: a frase ficou espremida ({now.ActualWidth:0} px)");
            if (!forceWide && section.IsNarrow != sectionWidth < ScreenSection.WideMinWidth)
                problems.Add($"leiaute errado para {sectionWidth:0} px: {(section.IsNarrow ? "uma coluna" : "duas colunas")}");
            if (cards.ActualWidth < ScreenSection.CardsMinWidth)
                problems.Add($"cartões espremidos: {cards.ActualWidth:0} px (o mínimo é {ScreenSection.CardsMinWidth})");
            if (thumbs.ActualWidth > sectionWidth + Slack)
                problems.Add($"a miniatura passa do painel: {thumbs.ActualWidth:0} px em {sectionWidth:0}");
            if (standard && Math.Abs(thumbs.ActualWidth - ScreenSection.ThumbBoxWidth) > Slack)
                problems.Add($"a caixa da miniatura tem {thumbs.ActualWidth:0} px, e não 458");
            problems.AddRange(Cuts(section, "screens (final)"));
        }
        finally
        {
            page.DataContext = null;
            host.Child = null;
        }
        return new Report(problems, string.Join(Environment.NewLine, log), narrow);
    }

    /// <param name="strict">Sem rolagem e as descrições em 2 linhas (a 1100×720); fora dele, só nada cortado.</param>
    private Report MeasureIntro(string culture, bool firstRun, double windowWidth = 1100, double windowHeight = 720, bool strict = true)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var dir = Path.Combine(_root, Guid.NewGuid().ToString("N"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(dir)));
        // Com o jogo fechado: a frase do que vale é a mais longa ("Com o jogo fechado, os overlays nascem…").
        var picker = new ScreenPickerViewModel(Screens(settings, gameOpen: false));
        var vm = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun, NullLogger.Instance,
            screens: picker);
        vm.NextCommand.Execute(null);
        vm.NextCommand.Execute(null);
        vm.NextCommand.Execute(null);
        vm.Step.Should().Be(4);

        // A janela de 1100×720 menos a moldura do Windows; o conteúdo sai da janela (que nunca é mostrada) e é medido fora.
        var window = new OnboardingWindow { DataContext = vm };
        var content = (FrameworkElement)window.Content;
        // Os nomes ficam no escopo da janela: achados antes de o conteúdo sair dela.
        var scroller = (ScrollViewer)window.FindName("StepScroller");
        var step = (FrameworkElement)window.FindName("PacksStep");
        window.Content = null;
        // Fora da janela o conteúdo não herda mais o DataContext dela.
        content.DataContext = vm;
        var frame = Frame();
        var width = windowWidth - frame.Left - frame.Right;
        var height = windowHeight - frame.Top - frame.Bottom;
        var host = Host(content, width, height);
        host.Resources.MergedDictionaries.Add(window.Resources);

        var problems = new List<string>();
        var log = new List<string> { $"Introdução, passo 4, {culture}{(firstRun ? " primeira abertura" : " revendo")}: área {width:0}×{height:0}" };
        try
        {
            Layout(host, width, height);
            log.Add($"passo 4: {scroller.ExtentHeight:0.#} de {scroller.ViewportHeight:0.#} px (sobram {scroller.ViewportHeight - scroller.ExtentHeight:0.#})");
            if (strict && scroller.ExtentHeight > scroller.ViewportHeight + Slack)
                problems.Add($"o passo 4 rola: {scroller.ExtentHeight:0} px em {scroller.ViewportHeight:0}");
            problems.AddRange(Cuts(step, "passo 4"));
            if (step.DesiredSize.Width > scroller.ViewportWidth + 20 + Slack)
                problems.Add($"o passo 4 é mais largo que a janela ({step.DesiredSize.Width:0} px)");

            // A descrição de cada pacote em até 2 linhas (docs/03 §7) e as 9 siglas numa linha.
            foreach (var text in LayoutProbe.Descendants<TextBlock>(step).Where(t => t.Name == "PackDescription"))
            {
                var lines = Math.Round(text.ActualHeight / text.LineHeight);
                log.Add($"  pacote: {lines} linha(s), {text.ActualWidth:0} px · {text.Text}");
                if (strict && lines > 2)
                    problems.Add($"descrição do pacote em {lines} linhas: \"{text.Text}\"");
            }
            foreach (var chips in LayoutProbe.Descendants<WrapPanel>(step).Where(w => w.Children.Count == 9))
            {
                log.Add($"  siglas: {chips.ActualWidth:0}×{chips.ActualHeight:0} px");
                if (strict && chips.ActualHeight > 20 + Slack)
                    problems.Add($"as 9 siglas em mais de uma linha ({chips.ActualHeight:0} px)");
            }
            var pills = (FrameworkElement)LayoutProbe.Descendants<ScreenPicker>(step).Single().FindName("ScreenPills");
            log.Add($"pílulas das telas: {pills.ActualWidth:0}×{pills.ActualHeight:0} px");
        }
        finally
        {
            host.Child = null;
        }
        return new Report(problems, string.Join(Environment.NewLine, log));
    }
}
