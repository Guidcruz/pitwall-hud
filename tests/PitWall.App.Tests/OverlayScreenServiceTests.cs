using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Onboarding;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// A "Tela dos overlays" (L.20, decisões do Guilherme de 2026-11-16): a escolha no settings.json, o "Trazer todos para
/// esta tela" com backup antes (também na versão gratuita), a pergunta uma vez ao abrir o jogo e a escala inicial pela
/// tela escolhida na introdução. As telas e a janela do jogo são de mentira; nada abre na tela.
/// </summary>
[Collection("Loc")]
public class OverlayScreenServiceTests : IDisposable
{
    private static readonly MonitorInfo Qhd = new(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
    private static readonly MonitorInfo Ultrawide = new(@"\\.\DISPLAY2", new(-343, 1440, 5120, 1440), new(-343, 1440, 5120, 1392), 1.0, false);
    private static readonly MonitorInfo Full = new(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Ultrawide, Full, Qhd];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-screens-" + Guid.NewGuid().ToString("N"));
    private readonly GameConnector _game = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>Versão gratuita: o backup de antes do "Trazer todos" não depende do apoio.</summary>
    private (SettingsService Settings, BackupService Backups, OverlayScreenService Screens) Open()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => Three) { Backup = backups.Snapshot };
        return (settings, backups, screens);
    }

    [Fact]
    public void Bring_all_backs_up_first_then_moves_and_stops_the_question()
    {
        var (settings, backups, screens) = Open();
        var order = new List<string>();
        // O modo edição sai primeiro: as posições que a pessoa acabou de arrumar vão para o perfil e entram no backup.
        screens.ExitEditMode = () =>
        {
            order.Add("exit-edit");
            settings.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with
            {
                Placement = new OverlayPlacement(Qhd.Device, 0, 0, 2560, 1440, 0.7, 0.1),
            }));
        };
        screens.Backup = (kind, note) =>
        {
            order.Add("backup");
            return backups.Snapshot(kind, note);
        };
        MonitorInfo? movedTo = null;
        screens.MoveAll = m =>
        {
            order.Add("move");
            movedTo = m;
        };

        screens.BringAllTo(Ultrawide).Should().Be(BringAllResult.Moved);

        order.Should().Equal("exit-edit", "backup", "move");
        backups.Read(backups.Recent().Single().Path).Profiles.Single().Overlay(OverlayIds.Relative).Placement!.RelX
            .Should().Be(0.7, "o backup tem o que foi arrumado no modo edição");
        movedTo.Should().Be(Ultrawide);
        var entry = backups.Recent().Should().ContainSingle().Subject;
        (entry.Kind, entry.Note).Should().Be((BackupKind.BeforeScreen, "2"), "o ultrawide é a Tela 2 (a 2K principal é a 1)");
        Path.GetFileName(entry.Path).Should().EndWith("-antes-da-tela.pwhud");
        settings.Settings.OverlayScreen.GamePromptDone.Should().BeTrue();
    }

    [Fact]
    public void Failed_backup_leaves_the_overlays_where_they_are()
    {
        var (settings, _, screens) = Open();
        var moved = false;
        screens.Backup = (_, _) => throw new IOException("disco cheio");
        screens.MoveAll = _ => moved = true;

        screens.BringAllTo(Ultrawide).Should().Be(BringAllResult.BackupFailed);

        moved.Should().BeFalse();
        settings.Settings.OverlayScreen.GamePromptDone.Should().BeFalse();
    }

    [Fact]
    public void Game_opening_on_another_screen_asks_once()
    {
        var (settings, _, screens) = Open();
        screens.OverlaysMonitor = () => Qhd;
        var asked = new List<int>();
        screens.PromptRequested += asked.Add;
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);

        screens.Poll(liveGame: true);
        asked.Should().Equal(2);
        screens.PromptMonitor.Should().Be(Ultrawide);

        // "Agora não": não volta, nem ao abrir o jogo de novo.
        screens.AnswerPrompt(bring: false).Should().BeNull();
        settings.Settings.OverlayScreen.GamePromptDone.Should().BeTrue();
        screens.Poll(liveGame: false);
        screens.Poll(liveGame: true);
        asked.Should().Equal(2);
    }

    [Fact]
    public void Yes_brings_the_overlays_to_the_game_screen()
    {
        var (_, backups, screens) = Open();
        screens.OverlaysMonitor = () => Qhd;
        MonitorInfo? movedTo = null;
        screens.MoveAll = m => movedTo = m;
        _game.Window = new ScreenRect(2560, 360, 1920, 1080);
        screens.Poll(liveGame: true);

        screens.AnswerPrompt(bring: true).Should().Be(BringAllResult.Moved);

        movedTo.Should().Be(Full);
        backups.Recent().Should().ContainSingle().Which.Note.Should().Be("3");
    }

    [Fact]
    public void No_question_when_the_overlays_are_already_there_or_have_no_place()
    {
        var (_, _, screens) = Open();
        var asked = 0;
        screens.PromptRequested += _ => asked++;
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);

        screens.OverlaysMonitor = () => Ultrawide;
        screens.Poll(liveGame: true);
        screens.Poll(liveGame: false);
        // Perfil novo que ainda não mostrou nada: os overlays vão nascer na tela do jogo.
        screens.OverlaysMonitor = () => null;
        screens.Poll(liveGame: true);

        asked.Should().Be(0);
    }

    [Fact]
    public void Looks_for_the_game_window_a_few_times_after_connecting_and_then_stops()
    {
        var (_, _, screens) = Open();
        screens.OverlaysMonitor = () => Qhd;
        var asked = 0;
        screens.PromptRequested += _ => asked++;

        // Conferido a cada 500 ms: uma tentativa logo ao conectar e outra a cada 4 conferências (2 s), até 5.
        screens.Poll(liveGame: true);
        _game.Lookups.Should().Be(1, "logo ao conectar");
        for (var i = 0; i < OverlayScreenService.PollsPerAttempt - 1; i++)
            screens.Poll(liveGame: true);
        _game.Lookups.Should().Be(1, "a próxima só 2 s depois");
        for (var i = 0; i < 60; i++)
            screens.Poll(liveGame: true);

        _game.Lookups.Should().Be(OverlayScreenService.FindAttempts, "só no começo da conexão, nunca a cada quadro (regra 6)");
        asked.Should().Be(0);

        // A janela apareceu na segunda tentativa de uma conexão nova.
        screens.Poll(liveGame: false);
        screens.Poll(liveGame: true);
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);
        for (var i = 0; i < OverlayScreenService.PollsPerAttempt; i++)
            screens.Poll(liveGame: true);
        asked.Should().Be(1);
    }

    [Fact]
    public void Chosen_screen_never_asks()
    {
        var (_, _, screens) = Open();
        screens.Choose(Qhd);
        screens.OverlaysMonitor = () => Qhd;
        var asked = 0;
        screens.PromptRequested += _ => asked++;
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);

        screens.Poll(liveGame: true);

        asked.Should().Be(0);
        _game.Lookups.Should().Be(0, "com uma tela escolhida, a janela do jogo não interessa");
    }

    [Fact]
    public void Target_is_the_chosen_screen_or_the_game_screen_or_the_main_one()
    {
        var (settings, _, screens) = Open();
        screens.Target().Should().Be(Qhd, "jogo fechado: a principal");
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);
        screens.Target().Should().Be(Ultrawide);

        var changed = 0;
        screens.ChoiceChanged += (_, _) => changed++;
        screens.Choose(Full);
        screens.Target().Should().Be(Full);
        settings.Settings.OverlayScreen.Monitor.Should().Be(new MonitorRef(Full.Device, 2560, 360, 1920, 1080));
        screens.Choose(null);
        settings.Settings.OverlayScreen.Mode.Should().Be(OverlayScreenMode.Game);
        changed.Should().Be(2);
    }

    [Fact]
    public void Restore_defaults_keeps_the_screen_of_this_pc()
    {
        var (settings, _, screens) = Open();
        screens.Choose(Full);
        screens.MarkPromptDone();

        settings.RestoreDefaults();

        settings.Settings.OverlayScreen.Mode.Should().Be(OverlayScreenMode.Monitor);
        settings.Settings.OverlayScreen.Monitor!.Device.Should().Be(Full.Device);
        settings.Settings.OverlayScreen.GamePromptDone.Should().BeTrue();
    }

    [Fact]
    public void Picker_lists_the_game_and_each_screen_with_the_target_highlighted()
    {
        var (_, _, screens) = Open();
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);

        var picker = new ScreenPickerViewModel(screens);

        picker.Options.Select(o => o.Label).Should().Equal(
            "Na tela do jogo", "Tela 1 · 2560×1440 · principal", "Tela 2 · 5120×1440", "Tela 3 · 1920×1080");
        picker.Options[0].IsSelected.Should().BeTrue("o padrão");
        picker.Thumbs.Select(t => t.IsTarget).Should().Equal(false, true, false);
        picker.Thumbs[1].HasGame.Should().BeTrue();
        picker.Status.Should().Be(Loc.Instance.Format("Screen.StatusGame", 2));
        picker.Summary.Should().Be("Na tela do jogo");

        picker.Options[3].IsSelected = true;

        screens.Choice.Mode.Should().Be(OverlayScreenMode.Monitor);
        picker.Options.Select(o => o.IsSelected).Should().Equal(false, false, false, true);
        picker.Thumbs.Select(t => t.IsTarget).Should().Equal(false, false, true);
        picker.Summary.Should().Be("Tela 3 · 1920×1080");
    }

    [Fact]
    public void Picker_keeps_the_chosen_screen_after_a_resolution_change()
    {
        // Revisão da L.20: com outra resolução a tela continua a escolhida (achada pelo nome), não "desconectada".
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var monitors = Three;
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => monitors);
        screens.Choose(Ultrawide);
        var lower = Ultrawide with { Bounds = new(-343, 1440, 3840, 1080), WorkArea = new(-343, 1440, 3840, 1032) };
        monitors = [lower, Full, Qhd];

        var picker = new ScreenPickerViewModel(screens);

        screens.Target().Should().Be(lower);
        picker.Options.Select(o => o.IsSelected).Should().Equal(false, false, true, false);
        picker.Thumbs.Select(t => t.IsTarget).Should().Equal(false, true, false);
        picker.Status.Should().Be(Loc.Instance.Format("Screen.StatusChosen", 2));
        picker.Summary.Should().Be("Tela 2 · 3840×1080");
    }

    [Fact]
    public void Picker_says_when_the_chosen_screen_is_gone()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var monitors = Three;
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => monitors);
        screens.Choose(Full);
        monitors = [Ultrawide, Qhd];

        var picker = new ScreenPickerViewModel(screens);

        picker.Options.Should().OnlyContain(o => !o.IsSelected);
        picker.Status.Should().Be(Loc.Instance.Format("Screen.StatusMissing", 1));
        picker.Summary.Should().Be(Loc.Instance["Screen.Missing"]);
        screens.Target().Should().Be(Qhd);
    }

    [Fact]
    public void Picker_without_screens_has_no_thumbnail()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => []);

        var picker = new ScreenPickerViewModel(screens);
        picker.Relabel();

        picker.Thumbs.Should().BeEmpty();
        picker.Options.Should().ContainSingle("só o \"Na tela do jogo\"");
    }

    [Fact]
    public void First_run_takes_the_scale_of_the_chosen_screen()
    {
        // Primeira abertura: o perfil nasceu na principal a 125 % (2560×1440 → 1152 lógicos: 90 %, a regra de 2026-11-27);
        // a pessoa escolhe o ultrawide a 100 % (1440 lógicos: 100 %, o teto).
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var qhd125 = Qhd with { DpiScale = 1.25 };
        IReadOnlyList<MonitorInfo> monitors = [qhd125, Ultrawide];
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root),
            () => InitialOverlayScale.For(qhd125.Bounds.Height, qhd125.DpiScale)));
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => monitors);
        double Scale()
        {
            var target = screens.Target();
            return InitialOverlayScale.For(target.Bounds.Height, target.DpiScale);
        }
        var picker = new ScreenPickerViewModel(screens);
        var viewModel = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: true,
            NullLogger.Instance, screens: picker, initialScale: Scale);
        settings.Profile.Overlay(OverlayIds.Standings).Scale.Should().Be(0.9);
        viewModel.Summary.Should().Contain(new SummaryRow(Loc.Instance["Onb.Scale"], Loc.Instance.Format("Onb.ScaleValue", 90)));

        picker.Options[2].IsSelected = true;

        settings.Profile.Overlay(OverlayIds.Standings).Scale.Should().Be(1.0);
        settings.Profile.Overlay(OverlayIds.InputsWheel).Scale.Should().Be(1.0);
        viewModel.Summary.Should().Contain(new SummaryRow(Loc.Instance["Onb.Scale"], Loc.Instance.Format("Onb.ScaleValue", 100)));
        viewModel.Summary.Should().Contain(new SummaryRow(Loc.Instance["Screen.Group"], "Tela 2 · 5120×1440"));
    }

    [Fact]
    public void Revisited_introduction_keeps_the_saved_scale()
    {
        var (settings, _, screens) = Open();
        settings.UpdateProfile(p => p.WithInitialScale(1.0));
        var picker = new ScreenPickerViewModel(screens);
        _ = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: false,
            NullLogger.Instance, screens: picker, initialScale: () => 0.85);

        picker.Options[2].IsSelected = true;

        settings.Profile.Overlay(OverlayIds.Standings).Scale.Should().Be(1.0, "perfil salvo mantém a escala dele");
        screens.Choice.Mode.Should().Be(OverlayScreenMode.Monitor, "a escolha vale do mesmo jeito");
    }
}
