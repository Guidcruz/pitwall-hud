using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Onboarding;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;
using PitWall.UI.Theme;

namespace PitWall.App.Tests;

/// <summary>
/// Configurações por dentro (L.23, docs/03 §2): o trilho com as 8 seções e o resumo de uma linha de cada (os exemplos do
/// docs/03), uma seção aberta por vez com o "?" dela, e a Tela dos overlays com a frase "Agora", os cartões, a miniatura
/// grande e clicável (410×230) e "Trazer todos para a Tela N". E o passo 4 da introdução: os pacotes com a contagem e as 9
/// siglas. As telas e a janela do jogo são de mentira (as do PC do Guilherme); nada abre na tela.
/// </summary>
[Collection("Loc")]
public class SettingsPageTests : IDisposable
{
    private static readonly MonitorInfo Qhd = new(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
    private static readonly MonitorInfo Ultrawide = new(@"\\.\DISPLAY2", new(-343, 1440, 5120, 1440), new(-343, 1440, 5120, 1392), 1.0, false);
    private static readonly MonitorInfo Full = new(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Ultrawide, Full, Qhd];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-settingspage-" + Guid.NewGuid().ToString("N"));
    private readonly GameConnector _game = new();

    public void Dispose()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private (SettingsPageViewModel Page, SettingsService Settings, OverlayScreenService Screens) Open(string culture = "pt-BR",
        string? dataDir = null)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var settings = new SettingsService(new SettingsStore(new AppPaths(dataDir ?? _root)));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => Three) { Backup = backups.Snapshot };
        var page = new SettingsPageViewModel(settings, backups, screens, CultureInfo.GetCultureInfo("pt-BR"), NullLogger.Instance);
        return (page, settings, screens);
    }

    private static string Summary(SettingsPageViewModel page, string key) => page.Sections.Single(s => s.Key == key).Summary;

    [Fact]
    public void Summaries_are_the_examples_of_docs_03()
    {
        // docs/03 §2: "Escuro · Laranja · 1440×810", "1 de 4 ligados", "Automático · Português", "°C · km/h · L", "10 Hz · GPU
        // ligada", "1 de 2 ligadas", "Documentos\PitWallHUD" (o padrão de fábrica, com a GPU ligada no exemplo).
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var defaults = new AppSettings();

        SettingsSummaries.AppearanceOf(defaults.Theme, defaults.Accent, defaults.WindowSize).Should().Be("Escuro · Laranja · 1440×810");
        SettingsSummaries.StartupOf(defaults.Startup).Should().Be("1 de 4 ligados", "só o \"Fechar para a bandeja\" nasce ligado");
        SettingsSummaries.LanguageOf(AppLanguage.Auto, CultureInfo.GetCultureInfo("pt-BR")).Should().Be("Automático · Português");
        SettingsSummaries.UnitsOf(defaults.Units).Should().Be("°C · km/h · L");
        SettingsSummaries.PerformanceOf(defaults.Performance with { GpuAcceleration = true }).Should().Be("10 Hz · GPU ligada");
        SettingsSummaries.PerformanceOf(defaults.Performance).Should().Be("10 Hz · GPU desligada");
        SettingsSummaries.NotificationsOf(defaults.Notifications).Should().Be("1 de 2 ligadas");
        SettingsSummaries.DataOf(@"C:\Users\piloto\OneDrive\Documentos\PitWallHUD").Should().Be(@"Documentos\PitWallHUD");
        SettingsSummaries.ScreenOf(OverlayScreenMode.Game, chosenMissing: false, targetNumber: 2, chosen: "")
            .Should().Be("Na tela do jogo · agora na Tela 2");
    }

    [Fact]
    public void Summaries_follow_the_values()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));

        SettingsSummaries.AppearanceOf(AppTheme.Light, AccentColor.Blue, WindowSizePreset.Largest).Should().Be("Claro · Azul · 1920×1080");
        SettingsSummaries.StartupOf(new StartupSettings { StartWithWindows = true, StartMinimized = true, CloseToTray = false })
            .Should().Be("2 de 4 ligados");
        SettingsSummaries.LanguageOf(AppLanguage.Spanish, CultureInfo.GetCultureInfo("es")).Should().Be("Español",
            "escolhido à mão, só o idioma, com o nome dele (como nas pílulas)");
        SettingsSummaries.UnitsOf(new UnitSettings
        {
            Temperature = Core.Formatting.TemperatureUnit.Fahrenheit,
            Speed = Core.Formatting.SpeedUnit.Mph,
            Fuel = Core.Formatting.FuelUnit.Gallons,
        }).Should().Be("°F · mph · gal");
        SettingsSummaries.PerformanceOf(new PerformanceSettings { TableRefreshHz = 20, LowCpu = true })
            .Should().Be("20 Hz · GPU desligada · econômico");
        SettingsSummaries.NotificationsOf(new NotificationSettings { Updates = false, BackupCreated = false })
            .Should().Be("0 de 2 ligadas");
        SettingsSummaries.DataOf(@"D:\PitWall\").Should().Be(@"D:\PitWall", "um caminho curto vai inteiro");
        SettingsSummaries.ScreenOf(OverlayScreenMode.Monitor, chosenMissing: false, targetNumber: 3, chosen: "Tela 3 · 1920×1080")
            .Should().Be("Tela 3 · 1920×1080");
        SettingsSummaries.ScreenOf(OverlayScreenMode.Monitor, chosenMissing: true, targetNumber: 1, chosen: "Tela 1 · 2560×1440")
            .Should().Be("Tela escolhida desconectada");
    }

    [Theory]
    [InlineData("en", "Dark · Orange · 1440×810", "1 of 4 on", "Automatic · Português", "10 Hz · GPU off", "1 of 2 on",
        "Game's screen · now Screen 2")]
    [InlineData("es", "Oscuro · Naranja · 1440×810", "1 de 4 activos", "Automático · Português", "10 Hz · GPU desactivada",
        "1 de 2 activadas", "Pantalla del juego · ahora la 2")]
    public void Summaries_in_english_and_spanish(string culture, string appearance, string startup, string language,
        string performance, string notifications, string screen)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var defaults = new AppSettings();

        SettingsSummaries.AppearanceOf(defaults.Theme, defaults.Accent, defaults.WindowSize).Should().Be(appearance);
        SettingsSummaries.StartupOf(defaults.Startup).Should().Be(startup);
        SettingsSummaries.LanguageOf(AppLanguage.Auto, CultureInfo.GetCultureInfo("pt-BR")).Should().Be(language);
        SettingsSummaries.PerformanceOf(defaults.Performance).Should().Be(performance);
        SettingsSummaries.NotificationsOf(defaults.Notifications).Should().Be(notifications);
        SettingsSummaries.ScreenOf(OverlayScreenMode.Game, false, 2, "").Should().Be(screen);
    }

    [Fact]
    public void The_rail_has_the_8_sections_in_order_with_the_first_open()
    {
        var (page, _, _) = Open();

        page.Sections.Select(s => s.Key).Should().Equal(SettingsSummaries.Keys);
        page.Sections.Select(s => s.Title).Should().Equal("Aparência do app", "Tela dos overlays", "Inicialização e bandeja",
            "Idioma e região", "Unidades", "Desempenho", "Notificações", "Dados do app");
        page.Sections.Should().OnlyContain(s => s.Summary.Length > 0 && s.Changed.Length == 0,
            "todo resumo preenchido; nas Configurações não há \"N alteradas\"");
        page.CurrentKey.Should().Be(SettingsSummaries.Appearance);
        page.Sections.Select(s => s.IsSelected).Should().Equal(true, false, false, false, false, false, false, false);
        page.CurrentTitle.Should().Be("Aparência do app");
    }

    [Fact]
    public void One_section_open_at_a_time_and_the_help_belongs_to_it()
    {
        var (page, _, _) = Open();
        page.IsHelpOpen = true;
        page.CurrentHelp.Should().Be(Loc.Instance["Settings.Help.appearance"]);
        page.HelpName.Should().Be("Ajuda: Aparência do app");

        // O item do trilho é um rádio: marcar outro abre a seção dele e fecha o "?".
        page.Sections.Single(s => s.Key == SettingsSummaries.Screens).IsSelected = true;

        page.CurrentKey.Should().Be(SettingsSummaries.Screens);
        page.Sections.Count(s => s.IsSelected).Should().Be(1);
        page.IsHelpOpen.Should().BeFalse("o \"?\" é da seção que fechou");
        page.CurrentTitle.Should().Be("Tela dos overlays");
        page.CurrentHelp.Should().Be(Loc.Instance["Settings.Help.screens"]);
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Every_section_has_its_help_in_each_language(string culture)
    {
        var (page, _, _) = Open(culture);
        foreach (var key in SettingsSummaries.Keys)
        {
            page.Select(key);
            page.CurrentHelp.Should().NotBeNullOrWhiteSpace();
            page.CurrentHelp.Should().NotBe("Settings.Help." + key, "o texto existe no .resx");
            page.CurrentHelp.Should().NotContain("iRacing", "regra 2");
        }
    }

    [Fact]
    public void The_page_remembers_the_open_section_and_the_summaries_follow_the_changes()
    {
        var (page, settings, _) = Open();
        page.Select(SettingsSummaries.Notifications);

        page.NotifyBackup = true;
        settings.Update(s => s with { Performance = s.Performance with { GpuAcceleration = true } });

        Summary(page, SettingsSummaries.Notifications).Should().Be("2 de 2 ligadas");
        Summary(page, SettingsSummaries.Performance).Should().Be("10 Hz · GPU ligada");
        page.CurrentKey.Should().Be(SettingsSummaries.Notifications, "a tela vive o tempo todo e lembra a seção aberta");

        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("en"));
        Summary(page, SettingsSummaries.Notifications).Should().Be("2 of 2 on");
        page.CurrentTitle.Should().Be("Notifications");
    }

    [Fact]
    public void The_5_accent_colors_work_without_a_license()
    {
        // GR-020: as 4 cores além do laranja eram de apoiador; agora as 5 valem para todos, gravam e trocam o acento.
        var applied = WpfHost.Run(() =>
        {
            var (page, settings, _) = Open();
            var seen = new List<(AccentColor Saved, AccentColor Theme)>();
            try
            {
                foreach (var accent in new[] { AccentColor.Blue, AccentColor.Green, AccentColor.Pink, AccentColor.Violet, AccentColor.Amber })
                {
                    page.Accent = accent;
                    seen.Add((settings.Settings.Accent, ThemeManager.Accent));
                }
            }
            finally
            {
                ThemeManager.SetAccent(AccentColor.Amber);
            }
            return seen;
        });
        applied.Should().Equal(
            (AccentColor.Blue, AccentColor.Blue), (AccentColor.Green, AccentColor.Green), (AccentColor.Pink, AccentColor.Pink),
            (AccentColor.Violet, AccentColor.Violet), (AccentColor.Amber, AccentColor.Amber));
    }

    [Fact]
    public void The_data_summary_is_the_real_folder()
    {
        var dir = Path.Combine(_root, "Documentos", "PitWallHUD");
        var (page, _, _) = Open(dataDir: dir);

        Summary(page, SettingsSummaries.Data).Should().Be(@"Documentos\PitWallHUD");
    }

    [Fact]
    public void Screen_section_says_now_first_with_the_scale_of_the_screen_in_use()
    {
        // O jogo no ultrawide (Tela 2), em "Na tela do jogo": é a tela que vale, 1440 px de altura a 100 % → 100 % (o teto
        // da regra de 2026-11-27; docs/05 §5.23).
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);
        var (page, _, _) = Open();
        var screens = page.Screens;

        Summary(page, SettingsSummaries.Screens).Should().Be("Na tela do jogo · agora na Tela 2");
        screens.Status.Should().Be("O jogo está na **Tela 2**: os overlays nascem nela.");
        screens.ScaleNote.Should().Be("Escala inicial **100%** · a tela tem **1440** px de altura");
        screens.BringAllLabel.Should().Be("Trazer todos para a Tela 2");
        screens.BringAllDescription.Should().StartWith("Leva os overlays do perfil para a Tela 2.");

        screens.Cards.Select(c => c.Title).Should().Equal("Na tela do jogo", "Tela 1", "Tela 2", "Tela 3");
        screens.Cards.Select(c => c.IsSelected).Should().Equal(true, false, false, false);
        screens.Cards[0].Description.Should().Be("O app acha a tela quando o jogo abre. Com o jogo fechado, vale a principal (Tela 1).");
        screens.Cards[1].Size.Should().Be("2560×1440");
        screens.Cards[1].Note.Should().Be("principal");
        screens.Cards[2].HasGame.Should().BeTrue();
        screens.Cards.Select(c => c.Name).Should().Equal(
            "Na tela do jogo", "Tela 1 · 2560×1440 · principal", "Tela 2 · 5120×1440", "Tela 3 · 1920×1080");
    }

    [Fact]
    public void With_the_game_closed_the_main_screen_is_in_use_with_its_scale()
    {
        // A principal a 125 %: 1440 / 1,25 = 1152 px lógicos → 85 % × 1152 ÷ 1080 = 0,907 → 90 % (a regra de 2026-11-27).
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        IReadOnlyList<MonitorInfo> monitors = [Qhd with { DpiScale = 1.25 }, Full];
        var screens = new OverlayScreenService(settings, () => _game, NullLogger.Instance, () => monitors);
        var page = new SettingsPageViewModel(settings, backups, screens, CultureInfo.GetCultureInfo("pt-BR"), NullLogger.Instance);

        Summary(page, SettingsSummaries.Screens).Should().Be("Na tela do jogo · agora na Tela 1");
        page.Screens.ScaleNote.Should().Be("Escala inicial **90%** · a tela tem **1152** px de altura");
        page.Screens.Status.Should().StartWith("Com o jogo fechado, os overlays nascem na tela principal (**Tela 1**).");
    }

    [Fact]
    public void The_big_thumbnail_fits_410x230_and_each_screen_is_a_named_button()
    {
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);
        var (page, _, screens) = Open();
        var thumbs = page.Screens.Thumbs;

        page.Screens.BoxWidth.Should().Be(410);
        page.Screens.BoxHeight.Should().Be(230);
        // A disposição do PC do Guilherme (5120×2880 px) a 0,0799 px por pixel físico, como no canvas: a 2K em (28, 0)
        // com 204×115, o ultrawide embaixo com 409×115 e a 1080p em (232, 29) com 153×86.
        thumbs[0].Left.Should().BeApproximately(27.9, 0.5);
        thumbs[0].Width.Should().BeApproximately(204.4, 0.5);
        thumbs[0].Height.Should().BeApproximately(115, 0.5);
        thumbs[1].Top.Should().BeApproximately(115, 0.5);
        thumbs[1].Width.Should().BeApproximately(408.9, 0.5);
        thumbs[2].Left.Should().BeApproximately(232.4, 0.5);
        thumbs[2].Top.Should().BeApproximately(28.8, 0.5);
        thumbs[2].Height.Should().BeApproximately(86.3, 0.5);
        thumbs.Select(t => t.Size).Should().Equal("2560×1440 · principal", "5120×1440", "1920×1080");
        thumbs.Select(t => t.Name).Should().Equal(
            "Escolher a Tela 1, 2560×1440, principal",
            "Escolher a Tela 2, 5120×1440, o jogo está aqui, os overlays nascem aqui",
            "Escolher a Tela 3, 1920×1080");

        // Clicar numa tela escolhe ela (o comportamento da L.20, agora pela miniatura).
        var chosen = thumbs[2];
        thumbs[2].Choose.Execute(null);

        // Os mesmos itens depois da escolha (revisão 1): o botão com o foco do teclado não é recriado.
        page.Screens.Thumbs.Should().BeSameAs(thumbs);
        page.Screens.Thumbs[2].Should().BeSameAs(chosen);
        page.Screens.Thumbs[2].Choose.Should().BeSameAs(chosen.Choose);

        screens.Choice.Mode.Should().Be(OverlayScreenMode.Monitor);
        screens.Choice.Monitor!.Device.Should().Be(Full.Device);
        Summary(page, SettingsSummaries.Screens).Should().Be("Tela 3 · 1920×1080");
        page.Screens.Cards.Select(c => c.IsSelected).Should().Equal(false, false, false, true);
        page.Screens.Thumbs.Select(t => t.IsTarget).Should().Equal(false, false, true);
        page.Screens.Status.Should().Be("Os overlays nascem na **Tela 3**.");
        page.Screens.BringAllLabel.Should().Be("Trazer todos para a Tela 3");
    }

    [Fact]
    public void A_card_chooses_and_the_game_card_goes_back_to_the_game_screen()
    {
        var (page, _, screens) = Open();

        page.Screens.Cards[1].IsSelected = true;
        screens.Choice.Monitor!.Device.Should().Be(Qhd.Device);
        // As pílulas da introdução acompanham.
        page.Screens.Options.Select(o => o.IsSelected).Should().Equal(false, true, false, false);

        page.Screens.Cards[0].IsSelected = true;
        screens.Choice.Mode.Should().Be(OverlayScreenMode.Game);
        page.Screens.Cards.Select(c => c.IsSelected).Should().Equal(true, false, false, false);
    }

    [Fact]
    public void Bring_all_still_backs_up_first_and_says_where_the_overlays_went()
    {
        _game.Window = new ScreenRect(-343, 1440, 5120, 1440);
        var (page, _, screens) = Open();
        var order = new List<string>();
        screens.Backup = (_, _) =>
        {
            order.Add("backup");
            return "x.pwhud";
        };
        MonitorInfo? moved = null;
        screens.MoveAll = m =>
        {
            order.Add("move");
            moved = m;
        };
        page.Screens.BringAllLabel.Should().Be("Trazer todos para a Tela 2");

        page.BringAllCommand.Execute(null);

        order.Should().Equal("backup", "move");
        moved.Should().Be(Ultrawide);
        page.BringAllMessage.Should().Be("Overlays na Tela 2. O backup de antes está em Backup › Backups recentes.");

        screens.Backup = (_, _) => throw new IOException("disco cheio");
        page.BringAllCommand.Execute(null);
        page.BringAllMessage.Should().Be(Loc.Instance["Screen.BringFailed"]);
    }

    [Theory]
    [InlineData("pt-BR", "3 de 9", "5 de 9", "9 de 9")]
    [InlineData("en", "3 of 9", "5 of 9", "9 of 9")]
    public void Intro_packs_show_the_count_and_the_9_codes(string culture, string minimal, string essential, string complete)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var intro = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: true, NullLogger.Instance);

        intro.Packs.Select(p => p.Count).Should().Equal(minimal, essential, complete);
        intro.Packs.Should().OnlyContain(p => p.Chips.Select(c => c.Code).SequenceEqual(
            new[] { "STD", "REL", "INP", "FUE", "SES", "DLT", "RAD", "MAP", "SEC" }));
        // Essencial: Standings, Relative, Combustível, Radar e Mapa ligados; os outros nascem desligados (apagados).
        intro.Packs[1].Chips.Where(c => c.IsOn).Select(c => c.Code).Should().Equal("STD", "REL", "FUE", "RAD", "MAP");
        intro.Packs[0].Chips.Where(c => c.IsOn).Select(c => c.Code).Should().Equal("STD", "REL", "RAD");
        intro.Packs[2].Chips.Should().OnlyContain(c => c.IsOn);
        intro.Packs[1].Chips[0].Name.Should().Be(Loc.Instance["Overlay.standings"], "a dica diz o nome do overlay");
        intro.Packs[1].IsRecommended.Should().BeTrue();
        intro.Packs[1].IsSelected.Should().BeTrue("na primeira abertura vale o Essencial");
    }
}
