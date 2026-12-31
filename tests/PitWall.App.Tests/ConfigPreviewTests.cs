using System.Globalization;
using System.IO;
using PitWall.App.Pages.Config;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// A prévia das telas de configurar na L.24 (docs/03 §9): o seletor de Sessão (Treino · Quali · Corrida) com o que muda
/// de verdade em cada overlay, o overlay apagado numa sessão desmarcada, a sequência do Radar ("Corrida está marcada →
/// Carro a 11 m, dentro dos 15 m → O Radar aparece"), o "Caber · N%" do Standings e o botão de formato na linha.
/// </summary>
[Collection("Loc")]
public class ConfigPreviewTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-cfgpreview-" + Guid.NewGuid().ToString("N"));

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

    private ConfigScreens Screens(OverlayPack? pack = OverlayPack.Essential) => new(ConfigScreens.NewDir(_root), pack);

    private static void Culture(string name) => Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(name));

    private static T Open<T>(OverlayConfigViewModel vm, Func<T> body)
    {
        vm.SetActive(true);
        try
        {
            return body();
        }
        finally
        {
            vm.SetActive(false);
        }
    }

    private static void Session(OverlayConfigViewModel vm, SessionKind kind) =>
        vm.PreviewSessions.Single(s => s.Key == kind.ToString()).IsSelected = true;

    public static TheoryData<string> Overlays()
    {
        var data = new TheoryData<string>();
        foreach (var id in OverlayIds.All)
            data.Add(id);
        return data;
    }

    [Theory]
    [MemberData(nameof(Overlays))]
    public void The_preview_starts_in_the_race_and_switches_the_session_of_the_scene(string id)
    {
        // O seletor aparece nos 9: o "Mostrar em" é igual em todos, e a prévia diz se o overlay aparece na sessão.
        var (labels, start, practice, qualify) = WpfHost.Run(() =>
        {
            Culture("es");
            var vm = Screens().Create(id);
            return Open(vm, () =>
            {
                var first = vm.Preview.Scene.Snapshot.Session.Kind;
                Session(vm, SessionKind.Practice);
                var p = vm.Preview.Scene.Snapshot.Session.Kind;
                Session(vm, SessionKind.Qualify);
                return (vm.PreviewSessions.Select(s => s.Label).ToList(), first, p, vm.Preview.Scene.Snapshot.Session.Kind);
            });
        });
        labels.Should().Equal("Práctica", "Clasificación", "Carrera");
        start.Should().Be(SessionKind.Race);
        practice.Should().Be(SessionKind.Practice);
        qualify.Should().Be(SessionKind.Qualify);
    }

    [Fact]
    public void In_practice_the_tables_drop_the_race_columns_and_show_the_best()
    {
        // O que muda de verdade (docs/04 §1, TableSessionRules): a cena da prévia em treino tira as colunas de corrida.
        var (race, practice, selected) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = Screens().Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                var r = TableSessionRules.For(vm.Preview.Scene.Snapshot.Session);
                Session(vm, SessionKind.Practice);
                var p = TableSessionRules.For(vm.Preview.Scene.Snapshot.Session);
                return (r, p, vm.PreviewSessions.Single(s => s.IsSelected).Key);
            });
        });
        race.ShowInterval.Should().BeTrue();
        practice.ShowInterval.Should().BeFalse();
        practice.ShowPitStops.Should().BeFalse();
        practice.ShowPositionsGained.Should().BeFalse();
        practice.BestLap(chosen: false, outsideRace: true).Should().BeTrue();
        selected.Should().Be("Practice");
    }

    [Fact]
    public void A_session_that_is_not_marked_dims_the_preview_and_says_why()
    {
        var (dimmed, text, back, startOnlyPractice) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            screens.Settings.UpdateProfile(p => p.With(OverlayIds.Delta, p.Overlay(OverlayIds.Delta) with { ShowIn = ShowIn.Race }));
            var vm = screens.Create(OverlayIds.Delta);
            var result = Open(vm, () =>
            {
                Session(vm, SessionKind.Practice);
                var d = (vm.PreviewDimmed, vm.PreviewHiddenText);
                Session(vm, SessionKind.Race);
                return (d.PreviewDimmed, d.PreviewHiddenText, vm.PreviewDimmed);
            });
            // Sem a Corrida marcada, a prévia abre na sessão marcada.
            screens.Settings.UpdateProfile(p => p.With(OverlayIds.Sectors, p.Overlay(OverlayIds.Sectors) with { ShowIn = ShowIn.Practice }));
            var sectors = screens.Create(OverlayIds.Sectors);
            var kind = Open(sectors, () => sectors.PreviewSession);
            return (result.Item1, result.Item2, result.Item3, kind);
        });
        dimmed.Should().BeTrue();
        text.Should().Be("Não aparece em treino: Treino não está marcado em Quando aparece.");
        back.Should().BeFalse();
        startOnlyPractice.Should().Be(SessionKind.Practice);
    }

    [Fact]
    public void The_radar_sequence_follows_the_session_the_appear_and_the_distance()
    {
        var steps = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (RadarConfigViewModel)screens.Create(OverlayIds.Radar);
            return Open(vm, () =>
            {
                string Now() => string.Join(" → ", vm.Sequence!.Steps.Select(s => s.Text)) + (vm.PreviewDimmed ? " [apagado]" : "");
                var list = new List<string>();
                vm.Scenarios.Single(s => s.Key == "coming").IsSelected = true;
                list.Add(Now());
                screens.Settings.UpdateProfile(p => p with { Radar = p.Radar with { ApproachCars = 2 } });
                list.Add(Now());
                vm.Scenarios.Single(s => s.Key == "left").IsSelected = true;
                screens.Settings.UpdateProfile(p => p with { Radar = p.Radar with { Appear = RadarAppear.CarsNearby } });
                list.Add(Now());
                vm.Scenarios.Single(s => s.Key == "coming").IsSelected = true;
                list.Add(Now());
                screens.Settings.UpdateProfile(p => p with { Radar = p.Radar with { Appear = RadarAppear.Always } });
                screens.Settings.UpdateProfile(p => p.With(OverlayIds.Radar, p.Overlay(OverlayIds.Radar) with { ShowIn = ShowIn.Race }));
                list.Add(Now());
                Session(vm, SessionKind.Practice);
                list.Add(Now());
                return list;
            });
        });
        steps.Should().Equal(
            "Corrida está marcada → Carro a 11 m, dentro dos 15 m → O Radar aparece",
            "Corrida está marcada → Carro a 11 m, além dos 10 m → O Radar não aparece [apagado]",
            "Corrida está marcada → Carro ao seu lado → O Radar aparece",
            "Corrida está marcada → Ninguém ao seu lado → O Radar não aparece [apagado]",
            "Corrida está marcada → Aparecer: sempre → O Radar aparece",
            "Treino não está marcado → O Radar não aparece [apagado]");
    }

    [Theory]
    [InlineData("pt-BR", "Corrida está marcada → Carro a 11 m, dentro dos 15 m → O Radar aparece")]
    [InlineData("en", "Race is checked → Car 11 m away, within 15 m → The Radar shows")]
    [InlineData("es", "Carrera está marcada → Coche a 11 m, dentro de los 15 m → El Radar aparece")]
    public void The_radar_sequence_in_each_language(string culture, string expected)
    {
        var (spoken, kinds, legend) = WpfHost.Run(() =>
        {
            Culture(culture);
            var vm = (RadarConfigViewModel)Screens().Create(OverlayIds.Radar);
            return Open(vm, () =>
            {
                vm.Scenarios.Single(s => s.Key == "coming").IsSelected = true;
                return (vm.Sequence!.Spoken, vm.Sequence.Steps.Select(s => s.Kind).ToList(), vm.PreviewLegend);
            });
        });
        spoken.Should().Be(expected);
        kinds.Should().Equal(PreviewStepKind.Passed, PreviewStepKind.Passed, PreviewStepKind.Shows);
        legend.Should().NotContain("iRacing");
    }

    [Fact]
    public void Only_the_standings_has_the_size_choice_and_the_fit_says_the_percentage()
    {
        var (sizes, labels, afterReal) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var has = OverlayIds.All.Where(id => screens.Create(id).HasSizeChoice).ToList();
            var vm = screens.Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                // O exemplo do canvas: 656 px de área para uma tabela de 800 px = 82 %.
                vm.SetPreviewFit(656, 600, 800, 300);
                var l = vm.SizeChoices.Select(c => c.Label).ToList();
                vm.SizeChoices[1].IsSelected = true;
                return (has, l, (vm.FitPreview, vm.SizeChoices[0].IsSelected));
            });
        });
        sizes.Should().Equal(OverlayIds.Standings);
        labels.Should().Equal("Caber · 82%", "Tamanho real");
        afterReal.Should().Be((false, false));
        PreviewFit.Percent(656, 600, 800, 300).Should().Be(82);
    }

    [Fact]
    public void The_format_button_shows_the_format_and_choosing_one_closes_the_list()
    {
        var (before, name, after, open, saved, english) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (StandingsConfigViewModel)screens.Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                var flag = vm.Columns["flag"];
                var b = flag.FormatLabel;
                var n = flag.FormatName;
                flag.IsFormatOpen = true;
                flag.Formats.Single(f => Equals(f.Value, FlagFormat.Code)).IsSelected = true;
                var a = flag.FormatLabel;
                var o = flag.IsFormatOpen;
                Culture("en");
                return (b, n, a, o, screens.Settings.Profile.Standings.Flag, flag.FormatLabel);
            });
        });
        before.Should().Be("Bandeira");
        name.Should().Be("Formato de Bandeira / país: Bandeira");
        after.Should().Be("Código (BRA)");
        open.Should().BeFalse("escolher fecha a lista");
        saved.Should().Be(FlagFormat.Code, "o perfil guarda como antes (as pílulas gravavam o mesmo)");
        english.Should().StartWith("Code", "o botão segue o idioma");
    }

    [Fact]
    public void The_name_is_a_line_with_its_format_in_both_tables()
    {
        var (standings, relative, changed) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var std = (StandingsConfigViewModel)screens.Create(OverlayIds.Standings);
            var rel = (RelativeConfigViewModel)screens.Create(OverlayIds.Relative);
            return Open(std, () => Open(rel, () =>
            {
                var s = (std.DriverColumns.Select(c => c.Key).ToList(), std.NameEntry.IsChecked, std.NameEntry.CanChange, std.NameEntry.FormatLabel);
                var r = rel.Columns.Single(c => c.Key == "name");
                var relTuple = (r.IsChecked, r.CanChange, r.FormatLabel, r.HasFormats);
                screens.Settings.UpdateProfile(p => p with { Standings = p.Standings with { Name = NameFormat.Last } });
                return (s, relTuple, (std.NameEntry.IsChanged, std.NameEntry.FormatLabel));
            }));
        });
        standings.Item1.Should().Equal("num", "flag", "name", "car");
        standings.Item2.Should().BeTrue();
        standings.Item3.Should().BeFalse("o nome sempre aparece: só o formato muda");
        standings.Item4.Should().Be("L. Pereira");
        relative.Should().Be((true, false, "L. Pereira", true));
        changed.Should().Be((true, "Pereira"));
    }

    [Fact]
    public void A_format_alone_marks_its_column_line()
    {
        // O formato é o botão na linha da coluna: mudar só ele põe o "alterada" na linha (L.24).
        var (flag, car, count) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (StandingsConfigViewModel)screens.Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                screens.Settings.UpdateProfile(p => p with { Standings = p.Standings with { Flag = FlagFormat.Code } });
                return (vm.Columns["flag"].IsChanged, vm.Columns["car"].IsChanged, vm.Sections.Single(s => s.Key == "columns").ChangedCount);
            });
        });
        flag.Should().BeTrue();
        car.Should().BeFalse();
        count.Should().Be(1);
    }

    [Fact]
    public void A_rotation_saved_only_for_another_track_says_so_next_to_the_mark()
    {
        // NIT da revisão 1: sem sessão a tela mostra a rotação geral (0°), mas a linha conta a de outra pista; a frase diz
        // por quê, em vez de "Rotação (0°, alterada)", que parecia o padrão com a marca.
        var (stored, plain, description, changed) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (MapConfigViewModel)screens.Create(OverlayIds.Map);
            return Open(vm, () =>
            {
                var before = vm.CurrentGroup!.VisibleRows.OfType<NoteRow>().Single().Text;
                screens.Settings.UpdateProfile(p => p with { Map = p.Map.WithRotation("outra-pista", 90) });
                var note = vm.CurrentGroup!.VisibleRows.OfType<NoteRow>().Single().Text;
                screens.Settings.UpdateProfile(p => p with { Map = p.Map with { View = MapView.WholeTrack } });
                var rotation = vm.CurrentGroup!.VisibleRows.OfType<PillRow>().Single(r => r.Line == "map.rotation");
                return (PitWall.UI.Controls.Emphasis.Plain(note), PitWall.UI.Controls.Emphasis.Plain(before), rotation.Description,
                    rotation.IsChanged);
            });
        });
        plain.Should().Contain("Rotação (0°)").And.NotContain("alterada");
        stored.Should().Contain("Rotação (0°, outras pistas com rotação própria, alterada)");
        description.Should().EndWith("Outras pistas têm rotação própria guardada.");
        changed.Should().BeTrue();

        // A regra (revisão 2): o que a linha conta e a tela não mostra.
        const string Track = "interlagos-gp";
        var map = new TrackMapSettings();
        MapConfigViewModel.RotationOutside(map, null).Should().Be(new RotationContext(false, null, false));
        MapConfigViewModel.RotationOutside(map.WithRotation(null, 90), null).Should().Be(new RotationContext(false, null, false),
            "sem sessão a tela mostra a geral");
        MapConfigViewModel.RotationOutside(map.WithRotation(null, 90), Track).Should().Be(new RotationContext(false, null, false),
            "a pista aberta não tem a própria: a tela mostra a geral, que é a que vale");
        // 1. Outra pista com rotação própria.
        MapConfigViewModel.RotationOutside(map.WithRotation("spa", 0), Track).Should().Be(new RotationContext(true, null, false));
        // 2. A pista aberta com a própria e a geral outra.
        var general = map.WithRotation(null, 90).WithRotation(Track, 180);
        MapConfigViewModel.RotationOutside(general, Track).Should().Be(new RotationContext(false, 90, false));
        // Os dois juntos.
        var both = general.WithRotation("spa", 270);
        MapConfigViewModel.RotationOutside(both, Track).Should().Be(new RotationContext(true, 90, false));
        // Só a pista aberta com a própria, em 0°: nada mais explicaria o "alterada" ao lado do 0°.
        MapConfigViewModel.RotationOutside(map.WithRotation(Track, 0), Track).Should().Be(new RotationContext(false, null, true));
        MapConfigViewModel.RotationOutside(map.WithRotation(Track, 90), Track).Should().Be(new RotationContext(false, null, false));
        // Revisão 3: a própria igual à geral (90° e 90°) não diz "a geral é 90°" ao lado do 90°.
        MapConfigViewModel.RotationOutside(map.WithRotation(null, 90).WithRotation(Track, 90), Track)
            .Should().Be(new RotationContext(false, null, false));

        var texts = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var changes = new ChangeSet();
            changes.Update(new HashSet<string> { "map.rotation" });
            string Note(TrackMapSettings s) =>
                PitWall.UI.Controls.Emphasis.Plain(MapConfigViewModel.StoredText(s, s.RotationFor(Track), changes, Track));
            return (Note(general), Note(both), Note(map.WithRotation(Track, 0)),
                MapConfigViewModel.RotationOutside(both, Track).Sentences());
        });
        texts.Item1.Should().Contain("Rotação (180°, a geral é 90°, alterada)");
        texts.Item2.Should().Contain("Rotação (180°, outras pistas com rotação própria, a geral é 90°, alterada)");
        texts.Item3.Should().Contain("Rotação (0°, própria desta pista, alterada)");
        texts.Item4.Should().Be(" Outras pistas têm rotação própria guardada. A rotação geral é 90°.");
    }

    [Fact]
    public void The_rotation_never_shows_the_default_with_the_mark_and_no_reason()
    {
        // Revisão 2: em toda combinação (geral, a da pista aberta, a de outra pista; com e sem sessão), se a linha da rotação
        // está alterada e a tela mostra o 0° do padrão, a nota e a descrição dizem por quê; sem nada fora da tela, não dizem.
        var profile = Profile.CreateDefault();
        var problems = new List<string>();
        foreach (var track in new[] { null, "interlagos-gp" })
        {
            foreach (var general in new[] { 0, 90 })
            {
                foreach (var own in new int?[] { null, 0, 90 })
                {
                    foreach (var other in new int?[] { null, 0, 90 })
                    {
                        var map = profile.Map.WithRotation(null, general);
                        if (own is { } o && track is not null)
                            map = map.WithRotation(track, o);
                        if (other is { } x)
                            map = map.WithRotation("spa", x);
                        var changed = OptionChanges.ChangedLines(profile with { Map = map }, OverlayIds.Map).Contains("map.rotation");
                        var shown = map.RotationFor(track);
                        var context = MapConfigViewModel.RotationOutside(map, track);
                        var says = context.OtherTracks || context.General is not null || context.OwnOnly;
                        var label = $"pista {track ?? "nenhuma"}, geral {general}, própria {own?.ToString() ?? "—"}, outra {other?.ToString() ?? "—"}";
                        if (changed && shown == 0 && !says)
                            problems.Add($"{label}: 0° com \"alterada\" sem dizer por quê");
                        if (!changed && says)
                            problems.Add($"{label}: diz um motivo sem nada alterado");
                        // Quando a tela mostra a rotação que vale e nada mais está guardado, nada a mais (o caso 3).
                        if (other is null && (track is null || own is null) && says)
                            problems.Add($"{label}: texto extra sem rotação fora da tela");
                        // Revisão 3: "a geral é N°" só quando a geral é outra que a mostrada (90° e 90° não dizem nada).
                        if (context.General is { } g && g == shown)
                            problems.Add($"{label}: \"a geral é {g}°\" ao lado do mesmo valor");
                    }
                }
            }
        }
        problems.Should().BeEmpty();
    }
}
