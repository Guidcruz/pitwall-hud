using System.Globalization;
using System.IO;
using System.Windows;
using PitWall.App.Pages;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.UI.Controls;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// As telas de configurar do redesenho (docs/03 §9, L.22): o trilho de seções com o resumo de cada uma, "N alteradas" e a
/// barra do overlay, "Restaurar esta seção", "Quando aparece" (o atalho e, no Radar, a caixa Resultado), o Mapa só com as
/// opções da visão escolhida e o "?" que marca a prévia. Os textos nos três idiomas.
/// </summary>
[Collection("Loc")]
public class ConfigPagesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-config-" + Guid.NewGuid().ToString("N"));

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

    /// <summary>Abre a tela (como ao entrar nela), roda o corpo e fecha (a prévia para).</summary>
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

    private static Dictionary<string, string> Summaries(OverlayConfigViewModel vm) =>
        vm.Sections.ToDictionary(s => s.Key, s => s.Summary);

    public static TheoryData<string> Overlays()
    {
        var data = new TheoryData<string>();
        foreach (var id in OverlayIds.All)
            data.Add(id);
        return data;
    }

    [Theory]
    [MemberData(nameof(Overlays))]
    public void The_rail_has_the_sections_of_the_overlay_in_order(string id)
    {
        var (keys, titles, first) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = Screens().Create(id);
            return Open(vm, () => (vm.Sections.Select(s => s.Key).ToList(), vm.Sections.Select(s => s.Title).ToList(), vm.CurrentKey));
        });
        // As mesmas seções que contam as alteradas, na mesma ordem: as particulares, "Quando aparece" e "Aparência".
        keys.Should().Equal(OptionSections.For(id).Select(s => s.Key));
        titles[^2].Should().Be("Quando aparece");
        titles[^1].Should().Be("Aparência");
        titles.Should().OnlyContain(t => t.Length > 0 && !t.Contains('.') && !t.Contains('‹'), "cada título vem do .resx");
        first.Should().Be(keys[0], "ao entrar, abre a primeira seção (a principal do overlay)");
    }

    [Theory]
    [InlineData("pt-BR", "Todas · Top 3 ±1", "13 de 16 ligadas", "Todas as sessões", "100% · opacidade geral")]
    [InlineData("en", "All · Top 3 ±1", "13 of 16 on", "All sessions", "100% · general opacity")]
    [InlineData("es", "Todas · Top 3 ±1", "13 de 16 activadas", "Todas las sesiones", "100% · opacidad general")]
    public void Standings_summaries_fit_one_line(string culture, string classes, string columns, string when, string look)
    {
        var sums = WpfHost.Run(() =>
        {
            Culture(culture);
            var vm = Screens().Create(OverlayIds.Standings);
            return Open(vm, () => Summaries(vm));
        });
        sums["classes"].Should().Be(classes);
        sums["columns"].Should().Be(columns);
        sums[OptionSections.When].Should().Be(when);
        sums[OptionSections.Look].Should().Be(look);
    }

    [Theory]
    [InlineData("pt-BR", "Visão de cima · médio", "0 de 4 ligados", "com carro chegando", "Treino e quali", "Só em corrida")]
    [InlineData("en", "Top view · medium", "0 of 4 on", "car approaching", "Practice and qualifying", "Race only")]
    [InlineData("es", "Vista superior · mediano", "0 de 4 activos", "coche acercándose", "Práctica y qualy", "Solo en carrera")]
    public void Radar_summaries_fit_one_line(string culture, string style, string warnings, string when, string twoSessions,
        string always)
    {
        var (sums, two, alwaysSum) = WpfHost.Run(() =>
        {
            Culture(culture);
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Radar);
            return Open(vm, () =>
            {
                var before = Summaries(vm);
                // Revisão da L.22 (docs/03 §9): sem as três marcadas, o resumo diz as sessões, mesmo com carro chegando.
                screens.Settings.UpdateProfile(p => p.With(OverlayIds.Radar,
                    p.Overlay(OverlayIds.Radar) with { ShowIn = ShowIn.Practice | ShowIn.Qualify }));
                var withTwo = Summaries(vm)[OptionSections.When];
                screens.Settings.UpdateProfile(p => p.With(OverlayIds.Radar, p.Overlay(OverlayIds.Radar) with { ShowIn = ShowIn.Race })
                    with
                { Radar = p.Radar with { Appear = RadarAppear.Always } });
                return (before, withTwo, Summaries(vm)[OptionSections.When]);
            });
        });
        sums["style"].Should().Be(style);
        sums["warnings"].Should().Be(warnings);
        sums[OptionSections.When].Should().Be(when, "com as três sessões marcadas, o Aparecer");
        two.Should().Be(twoSessions, "sem as três, as sessões marcadas em palavras");
        alwaysSum.Should().Be(always);
    }

    [Theory]
    [InlineData("pt-BR", "Próximas curvas · 400 m", "3 de 5 itens", "100% · opacidade geral")]
    [InlineData("en", "Next corners · 400 m", "3 of 5 items", "100% · general opacity")]
    [InlineData("es", "Próximas curvas · 400 m", "3 de 5 elementos", "100% · opacidad general")]
    public void Map_summaries_fit_one_line(string culture, string view, string cars, string look)
    {
        var sums = WpfHost.Run(() =>
        {
            Culture(culture);
            var vm = Screens().Create(OverlayIds.Map);
            return Open(vm, () => Summaries(vm));
        });
        sums["view"].Should().Be(view);
        // Em próximas curvas o "Destacar você" fica guardado: 5 itens, não 6.
        sums["cars"].Should().Be(cars);
        sums[OptionSections.Look].Should().Be(look);
    }

    [Theory]
    [MemberData(nameof(Overlays))]
    public void Every_summary_is_filled_in_the_three_languages(string id)
    {
        var all = WpfHost.Run(() =>
        {
            var result = new List<(string Culture, string Key, string Summary)>();
            foreach (var culture in new[] { "pt-BR", "en", "es" })
            {
                Culture(culture);
                var vm = Screens(OverlayPack.Complete).Create(id);
                Open(vm, () =>
                {
                    result.AddRange(vm.Sections.Select(s => (culture, s.Key, s.Summary)));
                    return 0;
                });
            }
            return result;
        });
        all.Should().OnlyContain(s => s.Summary.Length > 0 && !s.Summary.Contains("{0}") && !s.Summary.Contains('‹'),
            "todo resumo existe e vem do .resx");
    }

    [Theory]
    [InlineData("pt-BR", "2 alteradas", "2 opções alteradas · padrão do pacote Essencial", "Nada alterado · padrão do pacote Essencial")]
    [InlineData("en", "2 changed", "2 options changed · Essential pack default", "Nothing changed · Essential pack default")]
    [InlineData("es", "2 modificadas", "2 opciones modificadas · predeterminado del paquete Esencial",
        "Nada modificado · predeterminado del paquete Esencial")]
    public void Changed_options_show_in_the_rail_and_in_the_bar(string culture, string section, string bar, string restored)
    {
        var (changed, barText, afterRestore, barAfter, flag) = WpfHost.Run(() =>
        {
            Culture(culture);
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                // Como no canvas: o formato da bandeira e o do carro.
                screens.Settings.UpdateProfile(p => p with { Standings = p.Standings with { Flag = FlagFormat.Code, Car = CarFormat.Model } });
                var columns = vm.Sections.Single(s => s.Key == "columns");
                var before = (columns.Changed, Emphasis.Plain(vm.BarStatus));
                vm.Select("columns");
                vm.RestoreSectionCommand.Execute(null);
                return (before.Changed, before.Item2, columns.Changed, Emphasis.Plain(vm.BarStatus), screens.Settings.Profile.Standings.Flag);
            });
        });
        changed.Should().Be(section);
        barText.Should().Be(bar);
        afterRestore.Should().BeEmpty("Restaurar esta seção volta as duas");
        barAfter.Should().Be(restored);
        flag.Should().Be(FlagFormat.Flag);
    }

    [Theory]
    [InlineData("pt-BR", "1 alterada", "1 opção alterada · padrão de fábrica")]
    [InlineData("en", "1 changed", "1 option changed · factory default")]
    [InlineData("es", "1 modificada", "1 opción modificada · predeterminado de fábrica")]
    public void A_profile_without_pack_compares_with_the_factory_defaults(string culture, string section, string bar)
    {
        var (changed, barText, restore) = WpfHost.Run(() =>
        {
            Culture(culture);
            var screens = Screens(pack: null);
            var vm = screens.Create(OverlayIds.Delta);
            return Open(vm, () =>
            {
                screens.Settings.UpdateProfile(p => p with { Delta = p.Delta with { Range = 2 } });
                return (vm.Sections.Single(s => s.Key == "reference").Changed, Emphasis.Plain(vm.BarStatus), vm.RestoreAllText);
            });
        });
        changed.Should().Be(section);
        barText.Should().Be(bar);
        restore.Should().NotContain("{0}");
    }

    [Theory]
    [InlineData("pt-BR", ShowIn.All, RadarAppear.CarsApproaching, 3,
        "O Radar aparece em treino, quali e corrida, quando um carro chega a 3 carros de distância ou fica ao seu lado.")]
    [InlineData("en", ShowIn.All, RadarAppear.CarsApproaching, 3,
        "The Radar shows in practice, qualifying and race, when a car gets within 3 cars or is alongside you.")]
    [InlineData("es", ShowIn.All, RadarAppear.CarsApproaching, 3,
        "El Radar aparece en práctica, clasificación y carrera, cuando un coche llega a 3 coches de distancia o está a tu lado.")]
    [InlineData("pt-BR", ShowIn.Race, RadarAppear.Always, 3, "O Radar aparece só em corrida, o tempo todo, com ou sem carro perto.")]
    [InlineData("en", ShowIn.Race, RadarAppear.Always, 3, "The Radar shows only in race, all the time, with or without a car nearby.")]
    [InlineData("es", ShowIn.Race, RadarAppear.Always, 3, "El Radar aparece solo en carrera, todo el tiempo, con o sin coches cerca.")]
    [InlineData("pt-BR", ShowIn.Practice | ShowIn.Qualify, RadarAppear.CarsNearby, 3,
        "O Radar aparece em treino e quali, só quando um carro fica ao seu lado, e some 1 s depois.")]
    [InlineData("en", ShowIn.Practice | ShowIn.Qualify, RadarAppear.CarsNearby, 3,
        "The Radar shows in practice and qualifying, only when a car is alongside you, and hides 1 s later.")]
    [InlineData("es", ShowIn.Practice | ShowIn.Qualify, RadarAppear.CarsNearby, 3,
        "El Radar aparece en práctica y clasificación, solo cuando un coche está a tu lado, y desaparece 1 s después.")]
    [InlineData("pt-BR", ShowIn.Qualify | ShowIn.Race, RadarAppear.CarsApproaching, 5,
        "O Radar aparece em quali e corrida, quando um carro chega a 5 carros de distância ou fica ao seu lado.")]
    public void The_radar_result_says_what_will_happen(string culture, ShowIn sessions, RadarAppear appear, int cars, string expected)
    {
        var text = WpfHost.Run(() =>
        {
            Culture(culture);
            return RadarAppearStep.ResultText(sessions, appear, cars);
        });
        Emphasis.Plain(text).Should().Be(expected);
        // Os valores vão em negrito (docs/02, componente 16).
        Emphasis.Parse(text).Should().Contain(p => p.Bold);
    }

    [Fact]
    public void The_radar_appear_step_follows_the_profile()
    {
        var (cards, distance, meters, result, saved) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Radar);
            return Open(vm, () =>
            {
                var step = vm.AppearStep!;
                var before = (step.Cards.Select(c => c.IsSelected).ToList(), step.ShowsDistance, step.Meters);
                // Escolher "Com carro ao lado" no passo 2 grava e esconde a Distância.
                step.Cards.Single(c => c.Value == RadarAppear.CarsNearby).IsSelected = true;
                return (before.Item1, before.ShowsDistance, before.Meters, Emphasis.Plain(step.Result), screens.Settings.Profile.Radar.Appear);
            });
        });
        cards.Should().Equal(false, false, true);
        distance.Should().BeTrue("a Distância fica dentro do cartão Com carro chegando, marcado");
        meters.Should().Be("15 m");
        saved.Should().Be(RadarAppear.CarsNearby);
        result.Should().Contain("ao seu lado");
    }

    [Theory]
    [InlineData("pt-BR", "Guardadas para a Pista inteira: Rotação (0°) e Destacar você (ligado). Voltam quando você trocar de visão.",
        "Guardadas para a Pista inteira: Rotação (90°), Destacar você (desligado) e Mostrar › Perto de mim. Voltam quando você trocar de visão.",
        "Guardadas para as Próximas curvas: Alcance à frente (400 m), Forma (Redonda) e Carro ao lado na borda (ligado). Voltam quando você trocar de visão.")]
    [InlineData("en", "Kept for Whole track: Rotation (0°) and Highlight you (on). They come back when you switch views.",
        "Kept for Whole track: Rotation (90°), Highlight you (off) and Show › Near me. They come back when you switch views.",
        "Kept for Next corners: Reach ahead (400 m), Shape (Round) and Car alongside on the edge (on). They come back when you switch views.")]
    [InlineData("es", "Guardadas para Pista completa: Rotación (0°) y Destacarte (activado). Vuelven cuando cambies de vista.",
        "Guardadas para Pista completa: Rotación (90°), Destacarte (desactivado) y Mostrar › Cerca de mí. Vuelven cuando cambies de vista.",
        "Guardadas para Próximas curvas: Alcance hacia adelante (400 m), Forma (Redonda) y Coche al lado en el borde (activado). Vuelven cuando cambies de vista.")]
    public void The_map_says_which_options_are_kept_for_the_other_view(string culture, string nextTurns, string nextTurnsNear, string wholeTrack)
    {
        var texts = WpfHost.Run(() =>
        {
            Culture(culture);
            var map = new TrackMapSettings();
            var near = map with { Filter = MapFilter.Near, Items = map.Items with { HighlightMe = false } };
            return (MapConfigViewModel.StoredText(map, 0), MapConfigViewModel.StoredText(near, 90),
                MapConfigViewModel.StoredText(map with { View = MapView.WholeTrack }, 0));
        });
        Emphasis.Plain(texts.Item1).Should().Be(nextTurns);
        Emphasis.Plain(texts.Item2).Should().Be(nextTurnsNear);
        Emphasis.Plain(texts.Item3).Should().Be(wholeTrack);
        // O começo ("Guardadas para a Pista inteira:") vai em negrito, como no canvas.
        Emphasis.Parse(texts.Item1)[0].Bold.Should().BeTrue();
    }

    [Fact]
    public void The_map_shows_only_the_options_of_the_chosen_view()
    {
        var (nextTurns, whole) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (MapConfigViewModel)screens.Create(OverlayIds.Map);
            return Open(vm, () =>
            {
                List<string> Shown()
                {
                    var labels = new List<string>();
                    foreach (var key in new[] { "view", "cars" })
                    {
                        vm.Select(key);
                        labels.AddRange(vm.CurrentGroup!.VisibleRows.Select(r => r switch
                        {
                            PillRow p => p.Label + (p.Options.Count == 3 && key == "cars" && p.Label == "Mostrar" ? "+perto" : ""),
                            SwitchEntry s => s.Label,
                            OptionEntry o => o.Label,
                            _ => r.GetType().Name,
                        }));
                    }
                    return labels;
                }
                var first = Shown();
                screens.Settings.UpdateProfile(p => p with { Map = p.Map with { View = MapView.WholeTrack } });
                return (first, Shown());
            });
        });
        nextTurns.Should().Contain(["Alcance à frente", "Forma", "Carro ao lado na borda", "Mostrar"]);
        nextTurns.Should().NotContain(["Rotação", "Destacar você", "Mostrar+perto"]);
        nextTurns.Should().Contain(nameof(NoteRow), "a nota das opções guardadas");
        whole.Should().Contain(["Rotação", "Destacar você", "Mostrar+perto"]);
        whole.Should().NotContain(["Alcance à frente", "Forma", "Carro ao lado na borda"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_recorded_hotkey_is_saved_before_the_global_hotkeys_come_back(bool clear)
    {
        // BLOQUEIA 1 da revisão: o Resume() registra os atalhos lendo o perfil (HotkeyBinder.Bind). Se a tela para de
        // gravar antes de gravar no perfil, o atalho antigo volta a valer e o novo só depois de reabrir o app.
        var hotkeys = new FakeHotkeys();
        var (bound, saved) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var action = HotkeyActions.Overlay(OverlayIds.Delta);
            Hotkey? atResume = null;
            hotkeys.OnResume = () => atResume = screens.Settings.Profile.Hotkeys.Get(action);
            var vm = screens.Create(OverlayIds.Delta, hotkeys);
            return Open(vm, () =>
            {
                vm.RecordHotkeyCommand.Execute(null);
                vm.KeyPressed(clear ? null : new Hotkey(true, false, true, "F9"), escape: false, clear: clear);
                return (atResume, screens.Settings.Profile.Hotkeys.Get(action));
            });
        });
        saved.Should().Be(clear ? Hotkey.None : new Hotkey(true, false, true, "F9"));
        bound.Should().Be(saved, "quando os atalhos globais voltam, o perfil já tem o atalho novo");
    }

    [Fact]
    public void Another_section_stops_the_recording()
    {
        // DEVE 2 da revisão: a gravação é de "Quando aparece"; em outra seção, Tab, Espaço e as setas voltam a ser da tela.
        var hotkeys = new FakeHotkeys();
        var (recording, keyUsed, resumed) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = Screens().Create(OverlayIds.Sectors, hotkeys);
            return Open(vm, () =>
            {
                vm.Select(OptionSections.When);
                vm.RecordHotkeyCommand.Execute(null);
                vm.Select(OptionSections.Look);
                return (vm.IsRecordingHotkey, vm.KeyPressed(null, escape: false, clear: false), hotkeys.Resumed);
            });
        });
        recording.Should().BeFalse();
        keyUsed.Should().BeFalse("a tecla não é mais da gravação");
        resumed.Should().Be(1, "os atalhos globais voltam");
    }

    /// <summary>Uma janela que perde o foco sem aparecer (OnDeactivated é o que o Windows chama no alt-tab).</summary>
    private sealed class FocusWindow : Window
    {
        public void LoseFocus() => OnDeactivated(EventArgs.Empty);
    }

    [Theory]
    [InlineData("deactivated")]
    [InlineData("hidden")]
    public void Leaving_the_window_stops_the_recording_on_both_screens(string how)
    {
        // DEVE 3 da revisão: alt-tab para o jogo ou fechar para a bandeja com um atalho em gravação; vale para a tela
        // Overlays (o buraco já existia) e para as telas de configurar.
        var hotkeys = new FakeHotkeys();
        var (page, config, resumed) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var overlaysPage = new OverlaysPageViewModel(screens.Settings, (_, _) => { }, () => { }, hotkeys);
            var vm = screens.Create(OverlayIds.Delta, hotkeys);
            return Open(vm, () =>
            {
                overlaysPage.Hotkeys[0].RecordCommand.Execute(null);
                vm.Select(OptionSections.When);
                vm.RecordHotkeyCommand.Execute(null);
                var guard = new HotkeyRecordingGuard(() => [overlaysPage, vm]);
                var window = new FocusWindow();
                guard.Attach(window);
                if (how == "deactivated")
                    window.LoseFocus();
                else
                    guard.VisibleChanged(visible: false);
                window.Close();
                return (overlaysPage.Recording, vm.IsRecordingHotkey, hotkeys.Resumed);
            });
        });
        page.Should().BeNull();
        config.Should().BeFalse();
        resumed.Should().Be(2);
    }

    [Fact]
    public void Showing_the_window_again_does_not_stop_anything()
    {
        var hotkeys = new FakeHotkeys();
        var recording = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = Screens().Create(OverlayIds.Delta, hotkeys);
            return Open(vm, () =>
            {
                vm.Select(OptionSections.When);
                vm.RecordHotkeyCommand.Execute(null);
                new HotkeyRecordingGuard(() => [vm]).VisibleChanged(visible: true);
                return vm.IsRecordingHotkey;
            });
        });
        recording.Should().BeTrue();
    }

    [Fact]
    public void The_map_kept_options_show_as_changed_in_the_view_not_in_cars()
    {
        // DEVE 7 da revisão: em Próximas curvas, o "Perto de mim" e o "Destacar você" guardados contam na Visão (a nota
        // diz quais), e Carros e marcas não mostra "alterada" sem uma linha visível diferente.
        var (view, cars, note) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = (MapConfigViewModel)screens.Create(OverlayIds.Map);
            return Open(vm, () =>
            {
                screens.Settings.UpdateProfile(p => p with
                {
                    Map = p.Map with { Filter = MapFilter.Near, Items = p.Map.Items with { HighlightMe = false } },
                });
                vm.Select("view");
                var stored = vm.CurrentGroup!.VisibleRows.OfType<NoteRow>().Single().Text;
                return (vm.Sections.Single(s => s.Key == "view").Changed, vm.Sections.Single(s => s.Key == "cars").Changed,
                    Emphasis.Plain(stored));
            });
        });
        view.Should().Be("2 alteradas");
        cars.Should().BeEmpty();
        // L.24: cada guardada diferente do padrão leva o "alterada" na nota (as duas da Visão).
        note.Should().Contain("Destacar você (desligado, alterada)").And.Contain("Mostrar › Perto de mim (alterada)")
            .And.Contain("Rotação (0°)");
    }

    [Fact]
    public void The_help_of_the_steps_is_one_at_a_time_too()
    {
        var (showInClosed, appearAfter, showInAfter) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = (RadarConfigViewModel)Screens().Create(OverlayIds.Radar);
            return Open(vm, () =>
            {
                vm.ShowIn.IsHelpOpen = true;
                vm.AppearStep!.IsHelpOpen = true;
                var closed = !vm.ShowIn.IsHelpOpen;
                vm.ShowIn.IsHelpOpen = true;
                return (closed, vm.AppearStep.IsHelpOpen, vm.ShowIn.IsHelpOpen);
            });
        });
        showInClosed.Should().BeTrue("abrir o \"?\" do passo 2 fecha o do passo 1");
        appearAfter.Should().BeFalse("e o contrário");
        showInAfter.Should().BeTrue();
    }

    [Fact]
    public void Opening_an_item_help_closes_the_step_help()
    {
        var stepOpen = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = (FuelConfigViewModel)Screens().Create(OverlayIds.Fuel);
            return Open(vm, () =>
            {
                vm.ShowIn.IsHelpOpen = true;
                vm.Items[0].IsHelpOpen = true;
                return vm.ShowIn.IsHelpOpen;
            });
        });
        stepOpen.Should().BeFalse();
    }

    [Fact]
    public void The_rail_tells_the_screen_reader_the_summary_and_the_changes()
    {
        var help = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Delta);
            return Open(vm, () =>
            {
                screens.Settings.UpdateProfile(p => p with { Delta = p.Delta with { Range = 2 } });
                return vm.Sections.Single(s => s.Key == "reference").HelpText;
            });
        });
        help.Should().Be("Sua melhor na sessão · 1 alterada");
    }


    [Fact]
    public void The_hotkey_is_recorded_in_when_it_shows()
    {
        var hotkeys = new FakeHotkeys();
        var (recording, saved, cancelled, shown) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Delta, hotkeys);
            return Open(vm, () =>
            {
                vm.RecordHotkeyCommand.Execute(null);
                var during = vm.IsRecordingHotkey;
                vm.KeyPressed(new Hotkey(true, false, true, "F9"), escape: false, clear: false);
                var saved = screens.Settings.Profile.Hotkeys.Get(HotkeyActions.Overlay(OverlayIds.Delta));
                vm.RecordHotkeyCommand.Execute(null);
                vm.KeyPressed(null, escape: true, clear: false);
                var after = screens.Settings.Profile.Hotkeys.Get(HotkeyActions.Overlay(OverlayIds.Delta));
                return (during, saved, after == saved && !vm.IsRecordingHotkey, vm.Hotkey);
            });
        });
        recording.Should().BeTrue();
        saved.ToString().Should().Be("Ctrl+Alt+F9");
        cancelled.Should().BeTrue("Esc cancela sem mudar");
        hotkeys.Suspended.Should().Be(2, "os atalhos globais ficam suspensos enquanto grava");
        shown.Should().Be("Ctrl+Alt+F9");
        hotkeys.Resumed.Should().Be(2);
    }

    [Fact]
    public void One_help_open_at_a_time_and_the_preview_says_which()
    {
        var (first, second, closed) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = (FuelConfigViewModel)Screens().Create(OverlayIds.Fuel);
            return Open(vm, () =>
            {
                vm.Items[1].IsHelpOpen = true;
                var a = (vm.HelpTarget, vm.HasWholeHighlight);
                vm.Items[2].IsHelpOpen = true;
                var b = (vm.HelpTarget, vm.Items[1].IsHelpOpen);
                vm.Items[2].IsHelpOpen = false;
                return (a, b, (vm.HelpTarget, vm.HasHelpTarget));
            });
        });
        first.HelpTarget.Should().Be("Voltas no tanque: a opção com o \"?\" aberto");
        first.HasWholeHighlight.Should().BeTrue("o Combustível marca a prévia inteira");
        second.Item2.Should().BeFalse("abrir um \"?\" fecha o outro");
        second.HelpTarget.Should().StartWith("Consumo médio");
        closed.HelpTarget.Should().BeEmpty();
        closed.HasHelpTarget.Should().BeFalse();
    }

    [Fact]
    public void The_standings_preview_marks_the_column_of_the_open_help()
    {
        var (stint, gap, ir, hidden) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var vm = (StandingsConfigViewModel)Screens().Create(OverlayIds.Standings);
            return Open(vm, () =>
            {
                (bool, double, double) Mark(string key)
                {
                    vm.Columns[key].IsHelpOpen = true;
                    var result = (vm.HasColumnHighlight, vm.HighlightLeft, vm.HighlightWidth);
                    vm.Columns[key].IsHelpOpen = false;
                    return result;
                }
                return (Mark("stint"), Mark("gap"), Mark("ir"), Mark("overall"));
            });
        });
        // Como no canvas: a coluna Stint marcada; à direita dela, o Gap; o iRating marca a pílula Lic · iR · ±iR.
        stint.Item1.Should().BeTrue();
        stint.Item3.Should().BeApproximately(3.4 * 13, 0.01);
        gap.Item2.Should().BeGreaterThan(stint.Item2);
        ir.Item1.Should().BeTrue();
        hidden.Item1.Should().BeFalse("a Posição geral está desligada no Essencial: a prévia inteira fica marcada");
    }

    [Theory]
    [InlineData("**Guardadas:** a e b.", "Guardadas:", " a e b.")]
    [InlineData("O Radar aparece em **treino**.", "O Radar aparece em ", "treino")]
    public void Emphasis_splits_the_bold_parts(string text, string first, string second)
    {
        var parts = Emphasis.Parse(text);
        parts[0].Text.Should().Be(first);
        parts[1].Text.Should().Be(second);
        parts[0].Bold.Should().Be(text.StartsWith("**", StringComparison.Ordinal));
        Emphasis.Plain(text).Should().NotContain("*");
    }

    [Fact]
    public void Hotkey_input_reads_like_the_overlays_page()
    {
        PitWall.App.Services.HotkeyInput.Interpret(null, escape: true, clear: false).Kind.Should().Be(PitWall.App.Services.HotkeyInputKind.Cancel);
        PitWall.App.Services.HotkeyInput.Interpret(null, escape: false, clear: true).Hotkey.IsNone.Should().BeTrue();
        PitWall.App.Services.HotkeyInput.Interpret(null, escape: false, clear: false).Kind.Should().Be(PitWall.App.Services.HotkeyInputKind.Wait);
        PitWall.App.Services.HotkeyInput.Interpret(new Hotkey(false, true, false, "K"), false, false).Kind
            .Should().Be(PitWall.App.Services.HotkeyInputKind.NeedModifier, "atalho global precisa de Ctrl ou Alt");
        PitWall.App.Services.HotkeyInput.Interpret(new Hotkey(true, true, false, "K"), false, false).Hotkey.ToString()
            .Should().Be("Ctrl+Shift+K");
    }

    [Fact]
    public void The_bar_switches_overlays_and_turns_this_one_on_and_off()
    {
        var (opened, active, choices) = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            var screens = Screens();
            var vm = screens.Create(OverlayIds.Radar);
            var opened = new List<string>();
            vm.OpenOther = opened.Add;
            // Como o OverlayManager: grava no perfil (sem janela nenhuma).
            vm.EnableOverlay = (id, on) => screens.Settings.UpdateProfile(p => p.With(id, p.Overlay(id) with { Enabled = on }));
            return Open(vm, () =>
            {
                vm.OverlayChoices.Single(c => c.Id == OverlayIds.Radar).OpenCommand.Execute(null);
                vm.OverlayChoices.Single(c => c.Id == OverlayIds.Map).OpenCommand.Execute(null);
                var before = vm.ActiveText;
                vm.IsActive = false;
                var off = (vm.ActiveText, screens.Settings.Profile.Overlay(OverlayIds.Radar).Enabled);
                vm.IsActive = true;
                return (opened, (before, off, screens.Settings.Profile.Overlay(OverlayIds.Radar).Enabled),
                    vm.OverlayChoices.Where(c => c.IsCurrent).Select(c => c.Name).ToList());
            });
        });
        opened.Should().Equal(OverlayIds.Map);
        active.before.Should().Be("Ligado", "o Radar está no Essencial");
        active.off.Should().Be(("Desligado", false), "a chave desliga o overlay e grava");
        active.Item3.Should().BeTrue();
        choices.Should().Equal("Radar");
    }

    [Fact]
    public void Restore_menu_text_says_where_it_goes()
    {
        var texts = WpfHost.Run(() =>
        {
            Culture("pt-BR");
            return (OverlayConfigViewModel.RestoreAllFor(OverlayPack.Complete), OverlayConfigViewModel.RestoreAllFor(null));
        });
        // D2 da L.34 (Guilherme, 27/11): o tamanho volta à escala da tela do overlay, e não mais a 100 %.
        texts.Item1.Should().Be("Todas as seções voltam ao padrão do pacote Completo. O tamanho volta ao padrão da tela e a posição na tela fica.");
        texts.Item2.Should().Be("Todas as seções voltam ao padrão de fábrica. O tamanho volta ao padrão da tela e a posição na tela fica.");
    }
}
