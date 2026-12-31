using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using PitWall.App.Pages.Config;
using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;
using static PitWall.App.Tests.LayoutProbe;

namespace PitWall.App.Tests;

/// <summary>
/// Critério da L.22 (docs/03 §9, docs/10): nas telas de configurar os 9 overlays, a 1440×810 e nos três idiomas, a barra
/// do overlay cabe numa linha, o trilho de seções cabe sem rolar e cada seção, aberta uma por vez, cabe ou rola só dentro
/// do painel de 440 px, sem texto cortado nem nada mais largo que o painel. Medido com a tela de verdade (o XAML, o tema e
/// as fontes do app), fora da janela: sem HWND, nada aparece na tela. A prévia (o overlay de exemplo) tem os testes dela.
/// </summary>
[Collection("Loc")]
public class ConfigPageLayoutTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-cfglayout-" + Guid.NewGuid().ToString("N"));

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

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var id in OverlayIds.All)
        {
            foreach (var culture in new[] { "pt-BR", "en", "es" })
                data.Add(id, culture);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_section_fits_or_scrolls_inside_the_panel_at_1440x810(string id, string culture)
    {
        var report = WpfHost.Run(() => Measure(id, culture, OverlayPack.Complete));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Scale_pills_with_the_screen_one_fit_in_the_three_languages(string culture)
    {
        // D3 da L.34 (Guilherme, 27/11): com a tela a 60 % (a 1080p a 150 %), a Escala tem quatro pílulas, "Tela · 60%"
        // ("Screen · 60%", "Pantalla · 60%", a mais longa), 85, 100 e 115 %. A Aparência continua sem nada cortado nem
        // mais larga que o painel, nos 9 overlays.
        foreach (var id in OverlayIds.All)
        {
            var report = WpfHost.Run(() => Measure(id, culture, OverlayPack.Complete, screenScale: 0.60));
            output.WriteLine(report.Log);
            report.Problems.Should().BeEmpty($"{id} em {culture}");
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void With_every_line_changed_nothing_is_cut_and_the_preview_bar_fits(string id, string culture)
    {
        // Critério 6 da L.24: com o "alterada" em todas as linhas (e o botão de formato nelas), cada seção continua sem
        // nada cortado nem mais largo que o painel; a barra da prévia (Sessão, Cena e, no Standings, "Caber · N%") cabe numa
        // linha, e a sequência do Radar também.
        var report = WpfHost.Run(() => Measure(id, culture, OverlayPack.Complete, changeAll: true));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Fact]
    public void The_measurement_catches_a_preview_bar_in_two_lines()
    {
        // Prova do teste: numa janela estreita, a barra da prévia do Radar (Sessão e as quatro cenas) quebra.
        var report = WpfHost.Run(() => Measure(OverlayIds.Radar, "es", OverlayPack.Essential, clientWidth: 1100));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("barra da prévia", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(OverlayIds.Standings)]
    [InlineData(OverlayIds.Radar)]
    [InlineData(OverlayIds.Map)]
    public void The_canvas_overlays_also_fit_with_changed_options(string id)
    {
        // "N opções alteradas" é mais longo: a barra continua numa linha.
        var report = WpfHost.Run(() => Measure(id, "es", OverlayPack.Essential, change: true));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void The_radar_with_two_sessions_keeps_the_summary_in_one_line(string culture)
    {
        // Revisão da L.22: sem as três sessões, o resumo de "Quando aparece" do Radar diz as sessões; a mais longa ("Practice
        // and qualifying") também cabe numa linha do trilho.
        var report = WpfHost.Run(() => Measure(OverlayIds.Radar, culture, OverlayPack.Essential,
            sessions: ShowIn.Practice | ShowIn.Qualify));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
    }

    [Fact]
    public void The_measurement_catches_a_bar_that_does_not_fit_and_a_rail_that_scrolls()
    {
        // Prova do teste: numa janela estreita e baixa, a barra do overlay não cabe e o trilho rola.
        var report = WpfHost.Run(() => Measure(OverlayIds.Standings, "es", OverlayPack.Essential, change: true,
            clientWidth: 760, clientHeight: 420));
        output.WriteLine(report.Log);
        report.Problems.Should().Contain(p => p.StartsWith("barra", StringComparison.Ordinal));
        report.Problems.Should().Contain(p => p.StartsWith("trilho rola", StringComparison.Ordinal));
    }

    [Fact]
    public void The_measurement_catches_a_clipped_text()
    {
        // Prova do teste: um texto de uma linha num espaço menor que ele é recortado pelo WPF sem mudar o ActualWidth; a
        // medida pelo espaço que o pai deu acusa.
        var problems = WpfHost.Run(() =>
        {
            var text = new TextBlock { Text = "Um texto bem mais comprido que o espaço" };
            var root = new DockPanel { Width = 80, Height = 30, Children = { text } };
            Layout(root, 80, 30);
            return Cuts(root, "prova").ToList();
        });
        problems.Should().ContainSingle(p => p.StartsWith("prova: texto", StringComparison.Ordinal) && p.Contains(" cortado ("));
    }

    [Fact]
    public void The_section_summary_shows_next_to_the_title_only_when_it_fits()
    {
        // O resumo curto ("13 de 16 ligadas") fica ao lado do título, como no canvas; o longo fica só no trilho, inteiro.
        var standings = WpfHost.Run(() => Measure(OverlayIds.Standings, "pt-BR", OverlayPack.Essential));
        standings.HeaderShown["columns"].Should().BeTrue();
        var delta = WpfHost.Run(() => Measure(OverlayIds.Delta, "es", OverlayPack.Essential));
        output.WriteLine(delta.Log);
        delta.HeaderShown["reference"].Should().BeFalse("\"Tu mejor de la sesión\" não cabe ao lado de \"Referencia y escala\"");
    }

    private sealed record Report(List<string> Problems, string Log, Dictionary<string, bool> HeaderShown);

    private Report Measure(string id, string culture, OverlayPack pack, bool change = false,
        double? clientWidth = null, double? clientHeight = null, ShowIn? sessions = null, bool changeAll = false,
        double? screenScale = null)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var screens = new ConfigScreens(ConfigScreens.NewDir(_root), pack);
        if (changeAll)
        {
            // Todas as linhas diferentes do padrão, uma por uma (a visão do Mapa por último: as guardadas ficam na nota).
            var start = screens.Settings.Profile;
            var lines = OptionChanges.Lines(start, id).SelectMany(s => s.Value).OrderBy(l => l == "map.view").ToList();
            var profile = start;
            foreach (var line in lines)
                profile = PitWall.Settings.Tests.ProfileMutations.Change(profile, id, line);
            screens.Settings.SaveProfile(profile);
        }
        if (change)
        {
            screens.Settings.UpdateProfile(p => p with
            {
                Standings = p.Standings with { Flag = FlagFormat.Code, Car = CarFormat.Model, Density = Density.Compact },
                Radar = p.Radar with { Sound = true, Appear = RadarAppear.CarsNearby },
                Map = p.Map with { Shape = MapShape.Rectangle, Background = false },
            });
        }
        if (sessions is { } marked)
            screens.Settings.UpdateProfile(p => p.With(id, p.Overlay(id) with { ShowIn = marked }));
        var vm = screens.Create(id);
        if (screenScale is { } fixedScale)
            vm.ScreenScale = () => fixedScale;
        vm.SetActive(true);

        // A janela de 1440×810 (MainWindow) menos a moldura do Windows; à esquerda o trilho de ícones (56 px) e em cima a
        // barra do app (56 px), como nas telas de configurar (tokens do grupo layout).
        var nonClient = SystemParameters.WindowNonClientFrameThickness;
        var resize = SystemParameters.WindowResizeBorderThickness;
        var frame = new Thickness(nonClient.Left + resize.Left, nonClient.Top + resize.Top,
            nonClient.Right + resize.Right, nonClient.Bottom + resize.Bottom);
        var app = Application.Current.Resources;
        var width = (clientWidth ?? 1440 - frame.Left - frame.Right) - (double)app["NavRailWidth"];
        var height = (clientHeight ?? 810 - frame.Top - frame.Bottom) - (double)app["AppBarHeight"];

        var page = new OverlayConfigPage { DataContext = vm };
        var host = new Border { Width = width, Height = height, Child = page };
        host.SetResourceReference(TextElement.ForegroundProperty, "Text");
        TextElement.SetFontFamily(host, (FontFamily)app["FontUi"]);
        TextElement.SetFontSize(host, 15);
        TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
        host.UseLayoutRounding = true;

        var problems = new List<string>();
        var shown = new Dictionary<string, bool>();
        var log = new List<string> { $"{id} {culture}: área {width:0}×{height:0}" };
        try
        {
            Layout(host, width, height);
            var bar = (Border)page.FindName("OverlayBar");
            var barPanel = (DockPanel)bar.Child;
            var used = barPanel.Children.OfType<FrameworkElement>().Where(c => c.Visibility == Visibility.Visible)
                .Sum(c => c.DesiredSize.Width);
            log.Add($"barra: {used:0} de {barPanel.ActualWidth:0} px");
            if (used > barPanel.ActualWidth + Slack)
                problems.Add($"barra do overlay não cabe numa linha: {used:0} px em {barPanel.ActualWidth:0}");
            problems.AddRange(Cuts(bar, "barra"));

            // A barra da prévia (L.24): "Prévia" e a Sessão (e, no Standings, o tamanho à direita) sempre na primeira linha;
            // a Cena vai para a de baixo só quando não cabe ao lado.
            var previewBar = (FrameworkElement)page.FindName("PreviewBar");
            var groups = (Panel)page.FindName("PreviewBarGroups");
            var sizes = (FrameworkElement)page.FindName("SizeChoicesBar");
            // A linha de cada grupo: o topo do espaço que o WrapPanel deu a ele (o texto centrado não conta como outra linha).
            var rows = groups.Children.OfType<FrameworkElement>().Where(c => c.Visibility == Visibility.Visible)
                .Select(c => Math.Round(LayoutInformation.GetLayoutSlot(c).Top)).ToList();
            log.Add($"barra da prévia: {groups.ActualWidth:0}×{groups.ActualHeight:0} px em {rows.Distinct().Count()} linha(s)"
                    + (sizes.Visibility == Visibility.Visible ? $" + tamanho {sizes.ActualWidth:0} px" : "")
                    + $" em {previewBar.ActualWidth:0} px");
            if (rows.Count < 2 || rows[1] > rows[0] + Slack)
                problems.Add("barra da prévia: a Sessão não cabe ao lado de \"Prévia\"");
            if (vm.Scenarios.Count == 0 && rows.Distinct().Count() > 1)
                problems.Add($"barra da prévia em mais de uma linha: {groups.ActualHeight:0} px");
            problems.AddRange(Cuts(previewBar, "barra da prévia"));
            if (vm.HasSizeChoice)
            {
                // A página mede a prévia sozinha (SizeChanged, sem timer): a porcentagem é a conta do Core com as medidas.
                var area = (FrameworkElement)page.FindName("PreviewScroller");
                var frameBox = (FrameworkElement)page.FindName("PreviewFrame");
                var expected = PitWall.Core.Calc.PreviewFit.Percent(area.ActualWidth, area.ActualHeight, frameBox.ActualWidth,
                    frameBox.ActualHeight);
                log.Add($"Caber · {vm.FitPercent}% (área {area.ActualWidth:0}×{area.ActualHeight:0}, overlay "
                        + $"{frameBox.ActualWidth:0}×{frameBox.ActualHeight:0})");
                if (vm.FitPercent != expected)
                    problems.Add($"Caber · {vm.FitPercent}% não é a conta das medidas ({expected}%)");
            }
            if (vm.HasSequence)
            {
                // Na cena "Chegando", a sequência mais longa (os três passos).
                vm.Scenarios.Single(s => s.Key == "coming").IsSelected = true;
                Layout(host, width, height);
                var sequence = (FrameworkElement)page.FindName("RadarSequence");
                log.Add($"sequência do Radar: {sequence.ActualWidth:0}×{sequence.ActualHeight:0} px \"{vm.Sequence!.Spoken}\"");
                if (sequence.ActualHeight > 36 + Slack)
                    problems.Add($"sequência do Radar em mais de uma linha: {sequence.ActualHeight:0} px");
                problems.AddRange(Cuts(sequence, "sequência"));
            }

            var rail = (ScrollViewer)page.FindName("RailScroller");
            log.Add($"trilho: {rail.ExtentHeight:0} de {rail.ViewportHeight:0} px");
            if (rail.ExtentHeight > rail.ViewportHeight + Slack)
                problems.Add($"trilho rola: {rail.ExtentHeight:0} px em {rail.ViewportHeight:0}");
            problems.AddRange(Cuts((FrameworkElement)page.FindName("SectionRail"), "trilho"));
            // O resumo de cada seção numa linha (docs/02, componente 14; docs/03 §9), inteiro, sem "…".
            var widest = CheckRailSummaries(rail, problems);
            log.Add($"resumo mais largo do trilho: {widest:0} px");

            var panel = (FrameworkElement)page.FindName("SectionPanel");
            var scroller = (ScrollViewer)page.FindName("SectionScroller");
            var body = (FrameworkElement)page.FindName("SectionBody");
            var header = (TextBlock)page.FindName("HeaderSummary");
            var tallest = (Key: "", Height: 0.0);
            foreach (var section in vm.Sections.ToList())
            {
                vm.Select(section.Key);
                Layout(host, width, height);
                var scrolls = scroller.ExtentHeight > scroller.ViewportHeight + Slack;
                log.Add($"  {section.Key}: {scroller.ExtentHeight:0} de {scroller.ViewportHeight:0} px{(scrolls ? " (rola no painel)" : "")} · {section.Summary}");
                shown[section.Key] = header.Visibility == Visibility.Visible;
                log.Add($"    cabeçalho: {header.Visibility} {header.ActualWidth:0} px \"{header.Text}\"");
                if (scroller.ExtentHeight > tallest.Height)
                    tallest = (section.Key, scroller.ExtentHeight);
                if (body.DesiredSize.Width > scroller.ViewportWidth + Slack)
                    problems.Add($"{section.Key}: mais largo que o painel ({body.DesiredSize.Width:0} px em {scroller.ViewportWidth:0})");
                if (panel.ActualHeight > height + Slack || scroller.ViewportHeight <= 0)
                    problems.Add($"{section.Key}: o painel não ficou dentro da tela ({panel.ActualHeight:0} px)");
                problems.AddRange(Cuts(panel, section.Key));
            }
            log.Add($"seção mais alta: {tallest.Key} ({tallest.Height:0} px)");
        }
        finally
        {
            vm.SetActive(false);
            page.DataContext = null;
            host.Child = null;
        }
        return new Report(problems, string.Join(Environment.NewLine, log), shown);
    }
}
