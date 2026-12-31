using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using PitWall.App.Pages.Config;
using PitWall.Settings;
using PitWall.Settings.Tests;
using PitWall.UI.Controls;
using PitWall.UI.Localization;
using Xunit.Abstractions;
using static PitWall.App.Tests.LayoutProbe;

namespace PitWall.App.Tests;

/// <summary>
/// Critério 1 da L.24 (docs/03 §9): toda linha de opção diferente do padrão do pacote mostra "alterada", nos 9 overlays, e
/// a soma das marcas de uma seção bate com o "N alteradas" dela. Medido na tela de verdade (o XAML, o tema e as fontes do
/// app), sem janela: cada linha de cada seção (<see cref="OptionChanges.Lines"/>) muda sozinha, e a seção dela tem de
/// mostrar exatamente uma marca a mais (o <see cref="ChangedMark"/> ou, nas guardadas do Mapa, o trecho no acento).
/// </summary>
[Collection("Loc")]
public class ConfigChangedMarksTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-cfgmarks-" + Guid.NewGuid().ToString("N"));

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

    public static TheoryData<string, OverlayPack, MapView> Cases()
    {
        var data = new TheoryData<string, OverlayPack, MapView>();
        foreach (var id in OverlayIds.All)
        {
            data.Add(id, OverlayPack.Essential, MapView.NextTurns);
            data.Add(id, OverlayPack.Complete, MapView.NextTurns);
        }
        // Na Pista inteira, o "Destacar você" e o "Mostrar" contam em Carros e marcas, com a linha (L.24).
        data.Add(OverlayIds.Map, OverlayPack.Essential, MapView.WholeTrack);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Each_changed_line_shows_its_mark_and_the_marks_add_up_to_the_section(string id, OverlayPack pack, MapView view)
    {
        var report = WpfHost.Run(() => Check(id, pack, view));
        output.WriteLine(report.Log);
        report.Problems.Should().BeEmpty();
        report.Lines.Should().BeGreaterThan(3, "cada overlay tem linhas para mudar");
    }

    [Fact]
    public void Restoring_the_map_view_on_the_whole_track_clears_the_view_and_the_marks_still_add_up()
    {
        // Decisão 2b (21/11): na Pista inteira, com o "Destacar você" e o "Perto de mim" mudados, "Restaurar esta seção" da
        // Visão deixa a Visão zerada em Próximas curvas; as marcas de cada seção continuam iguais ao "N alteradas".
        var (before, after, problems, map) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root), OverlayPack.Essential);
            screens.Settings.UpdateProfile(p => p with
            {
                Map = p.Map with { View = MapView.WholeTrack, Filter = MapFilter.Near, Items = p.Map.Items with { HighlightMe = false } },
            });
            var vm = screens.Create(OverlayIds.Map);
            vm.SetActive(true);
            var frame = Frame();
            var app = Application.Current.Resources;
            var width = 1440 - frame.Left - frame.Right - (double)app["NavRailWidth"];
            var height = 810 - frame.Top - frame.Bottom - (double)app["AppBarHeight"];
            var page = new OverlayConfigPage { DataContext = vm };
            var host = Host(page, width, height);
            var panel = (FrameworkElement)page.FindName("SectionPanel");
            var found = new List<string>();
            Dictionary<string, int> Counts() => vm.Sections.ToDictionary(s => s.Key, s => s.ChangedCount);
            void CheckMarks(string when)
            {
                foreach (var section in vm.Sections.ToList())
                {
                    vm.Select(section.Key);
                    Layout(host, width, height);
                    var marks = CountMarks(panel);
                    if (marks != section.ChangedCount)
                        found.Add($"{when}, {section.Key}: {marks} marcas e {section.ChangedCount} alteradas");
                }
            }
            try
            {
                var b = Counts();
                CheckMarks("antes");
                vm.Select("view");
                vm.RestoreSectionCommand.Execute(null);
                var a = Counts();
                CheckMarks("depois");
                return (b, a, found, screens.Settings.Profile.Map);
            }
            finally
            {
                vm.SetActive(false);
                page.DataContext = null;
                host.Child = null;
            }
        });
        problems.Should().BeEmpty();
        before["view"].Should().Be(1);
        before["cars"].Should().Be(2);
        after["view"].Should().Be(0);
        after["cars"].Should().Be(0);
        map.View.Should().Be(MapView.NextTurns);
        map.Filter.Should().Be(MapFilter.All);
        map.Items.HighlightMe.Should().BeTrue();
    }

    [Fact]
    public void The_check_catches_a_line_without_a_mark()
    {
        // Prova do teste: com o "alterada" de uma linha escondido, a seção conta 1 e a tela mostra 0.
        var report = WpfHost.Run(() => Check(OverlayIds.Delta, OverlayPack.Essential, MapView.NextTurns, hideMarkOf: "delta.colorNumber"));
        report.Problems.Should().ContainSingle(p => p.Contains("delta.colorNumber", StringComparison.Ordinal));
    }

    private sealed record Report(List<string> Problems, string Log, int Lines);

    private Report Check(string id, OverlayPack pack, MapView view, string? hideMarkOf = null)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var screens = new ConfigScreens(ConfigScreens.NewDir(_root), pack);
        if (view != MapView.NextTurns)
            screens.Settings.UpdateProfile(p => p with { Map = p.Map with { View = view } });
        var vm = screens.Create(id);
        vm.SetActive(true);
        var frame = Frame();
        var app = Application.Current.Resources;
        var width = 1440 - frame.Left - frame.Right - (double)app["NavRailWidth"];
        var height = 810 - frame.Top - frame.Bottom - (double)app["AppBarHeight"];
        var page = new OverlayConfigPage { DataContext = vm };
        var host = Host(page, width, height);
        var panel = (FrameworkElement)page.FindName("SectionPanel");
        var problems = new List<string>();
        var log = new List<string> { $"{id} {pack} {view}" };
        var count = 0;
        try
        {
            var start = screens.Settings.Profile;

            int Marks(string section, string? hidden)
            {
                vm.Select(section);
                if (hidden is not null)
                    HideMark(vm, hidden);
                Layout(host, width, height);
                return CountMarks(panel);
            }

            // Sem mudança: as marcas de cada seção (no Mapa da Pista inteira, a visão já é uma) batem com o "N alteradas".
            foreach (var section in vm.Sections.ToList())
            {
                var marks = Marks(section.Key, null);
                if (marks != section.ChangedCount)
                    problems.Add($"{section.Key} sem mudança: {marks} marcas, {section.ChangedCount} alteradas");
            }

            foreach (var (sectionKey, lines) in OptionChanges.Lines(start, id))
            {
                foreach (var line in lines)
                {
                    count++;
                    screens.Settings.SaveProfile(ProfileMutations.Change(start, id, line));
                    // Mudar a visão do Mapa muda a seção de outras linhas: confere todas; senão, só a da linha.
                    var sections = line == "map.view" ? vm.Sections.ToList() : [vm.Sections.Single(s => s.Key == sectionKey)];
                    foreach (var section in sections)
                    {
                        var marks = Marks(section.Key, line == hideMarkOf ? line : null);
                        if (marks != section.ChangedCount)
                            problems.Add($"{line}: {section.Key} mostra {marks} marcas e conta {section.ChangedCount}");
                    }
                    var own = vm.Sections.Single(s => s.Key == sectionKey);
                    if (line != "map.view" && own.ChangedCount < 1)
                        problems.Add($"{line}: a mudança não contou em {sectionKey}");
                    log.Add($"  {sectionKey} · {line}: {own.Changed}");
                }
            }
            screens.Settings.SaveProfile(start);
        }
        finally
        {
            vm.SetActive(false);
            page.DataContext = null;
            host.Child = null;
        }
        return new Report(problems, string.Join(Environment.NewLine, log), count);
    }

    /// <summary>As marcas que aparecem: os <see cref="ChangedMark"/> e os trechos no acento (as guardadas do Mapa).</summary>
    internal static int CountMarks(FrameworkElement root) =>
        Descendants<ChangedMark>(root).Count(m => m.Visibility == Visibility.Visible && Shown(m, root))
        + Descendants<TextBlock>(root).Where(t => Shown(t, root))
            .Sum(t => t.Inlines.OfType<Run>().Count(r => Equals(r.Tag, Emphasis.AccentTag)));

    /// <summary>Para a prova: esconde o "alterada" da linha (como se a tela esquecesse de ligá-lo).</summary>
    private static void HideMark(OverlayConfigViewModel vm, string line)
    {
        if (vm is GenericConfigViewModel generic && generic.CurrentGroup is { } group)
        {
            foreach (var row in group.Rows.OfType<IChangeLine>().Where(r => r.Line == line))
                row.IsChanged = false;
        }
    }
}
