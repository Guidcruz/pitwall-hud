using PitWall.Core.Rules;
using PitWall.Settings;

namespace PitWall.Settings.Tests;

public class SettingsStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-settings-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public SettingsStoreTests()
    {
        _store = new SettingsStore(new AppPaths(_root));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void New_install_shows_the_onboarding_but_existing_users_skip_it()
    {
        _store.LoadApp().OnboardingDone.Should().BeFalse();

        // settings.json da v1 (de antes da introdução): quem já usava o app não passa por ela.
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{ \"schemaVersion\": 1, \"language\": \"English\" }");
        var migrated = _store.LoadApp();
        migrated.OnboardingDone.Should().BeTrue();
        migrated.SchemaVersion.Should().Be(AppSettings.CurrentSchemaVersion);
        migrated.Language.Should().Be(AppLanguage.English);
    }

    [Fact]
    public void Settings_saved_before_everything_free_open_without_losing_anything()
    {
        // GR-020.1: o settings.json de quem usava a 0.1.0 ainda tem o lembrete de apoio (a opção e a data do último), que
        // saiu. Os dois campos são ignorados; o resto abre igual e a próxima gravação já sai sem eles.
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"), """
            {
              "schemaVersion": 2,
              "onboardingDone": true,
              "userName": "Piloto",
              "language": "Spanish",
              "theme": "Light",
              "accent": "Violet",
              "windowSize": "Large",
              "overlayOpacity": 0.6,
              "uniformOpacity": false,
              "startup": { "startWithWindows": true, "startMinimized": true, "closeToTray": false, "hideWhenNoGame": true },
              "units": { "temperature": "Fahrenheit", "speed": "Mph", "fuel": "Gallons" },
              "performance": { "tableRefreshHz": 20, "gpuAcceleration": true, "lowCpu": true },
              "notifications": { "updates": false, "supportReminder": true, "backupCreated": true },
              "updates": { "auto": false, "channel": "Beta" },
              "backup": { "auto": true, "frequency": "Weekly", "folder": null },
              "lastSupportReminderUtc": "2026-11-30T12:00:00Z",
              "activeProfile": "GT3 Endurance"
            }
            """);

        var loaded = _store.LoadApp();

        loaded.OnboardingDone.Should().BeTrue();
        loaded.UserName.Should().Be("Piloto");
        (loaded.Language, loaded.Theme, loaded.Accent, loaded.WindowSize)
            .Should().Be((AppLanguage.Spanish, AppTheme.Light, AccentColor.Violet, WindowSizePreset.Large));
        (loaded.OverlayOpacity, loaded.UniformOpacity).Should().Be((0.6, false));
        loaded.Startup.Should().Be(new StartupSettings
        {
            StartWithWindows = true,
            StartMinimized = true,
            CloseToTray = false,
            HideWhenNoGame = true,
        });
        loaded.Units.Temperature.Should().Be(Core.Formatting.TemperatureUnit.Fahrenheit);
        loaded.Units.Speed.Should().Be(Core.Formatting.SpeedUnit.Mph);
        loaded.Units.Fuel.Should().Be(Core.Formatting.FuelUnit.Gallons);
        loaded.Performance.Should().Be(new PerformanceSettings { TableRefreshHz = 20, GpuAcceleration = true, LowCpu = true });
        loaded.Notifications.Should().Be(new NotificationSettings { Updates = false, BackupCreated = true });
        loaded.Updates.Should().Be(new UpdateSettings { Auto = false, Channel = UpdateChannel.Beta });
        loaded.Backup.Should().Be(new Backups.BackupSettings { Auto = true, Frequency = Backups.AutoBackupFrequency.Weekly });
        loaded.ActiveProfile.Should().Be("GT3 Endurance");

        _store.SaveApp(loaded).Should().BeTrue();
        File.ReadAllText(Path.Combine(_root, "settings.json")).Should().NotContain("supportReminder")
            .And.NotContain("lastSupportReminderUtc");
        _store.LoadApp().Should().BeEquivalentTo(loaded);
    }

    [Fact]
    public void Profile_saved_before_everything_free_opens_without_losing_anything()
    {
        // GR-020.1: um perfil gravado pela 0.1.0 (versão 5), com o que era de apoiador ligado (troca por carro, estratégia
        // do Combustível), abre igual: nada do perfil dependia da licença.
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(_store.ProfilePath("GT3 Endurance"), """
            {
              "schemaVersion": 5,
              "name": "GT3 Endurance",
              "pack": "Complete",
              "lastUsedUtc": "2026-12-01T20:30:00Z",
              "autoSwitchCars": [ "Ferrari 296 GT3", "Porsche 911 GT3 R (992)" ],
              "overlays": {
                "fuel": { "enabled": true, "showIn": "Qualify, Race", "scale": 0.9, "opacityOverride": 0.7, "placement": null },
                "relative": { "enabled": true, "showIn": "Race", "scale": 1.1, "opacityOverride": null, "placement": null }
              },
              "fuel": {
                "items": { "strategy": true, "stops": true },
                "averageLaps": 3,
                "marginLaps": 0.5,
                "strategyEarly": true,
                "strategyLate": false,
                "strategySave": true,
                "strategyPlacement": "Side",
                "saveLitersPerLap": 0.2,
                "layout": "Full"
              },
              "standings": { "columns": { "trend": true, "gap": false } }
            }
            """);

        var profile = _store.LoadProfile("GT3 Endurance");

        profile.SchemaVersion.Should().Be(Profile.CurrentSchemaVersion);
        profile.Name.Should().Be("GT3 Endurance");
        profile.Pack.Should().Be(OverlayPack.Complete);
        profile.LastUsedUtc.Should().Be(new DateTime(2026, 12, 1, 20, 30, 0, DateTimeKind.Utc));
        profile.AutoSwitchCars.Should().Equal("Ferrari 296 GT3", "Porsche 911 GT3 R (992)");
        profile.Overlay(OverlayIds.Fuel).Should().Be(new OverlayConfig(true, ShowIn.Qualify | ShowIn.Race, 0.9, 0.7, null));
        profile.Overlay(OverlayIds.Relative).Should().Be(new OverlayConfig(true, ShowIn.Race, 1.1, null, null));
        var fuel = profile.Fuel;
        (fuel.Items.Strategy, fuel.Items.Stops, fuel.AverageLaps, fuel.MarginLaps).Should().Be((true, true, 3, 0.5));
        (fuel.StrategyEarly, fuel.StrategyLate, fuel.StrategySave).Should().Be((true, false, true));
        (fuel.StrategyPlacement, fuel.SaveLitersPerLap).Should().Be((StrategyPlacement.Side, 0.2));
        (profile.Standings.Columns.Trend, profile.Standings.Columns.Gap).Should().Be((true, false));
        AutoProfileSwitch.ProfileFor([profile], "ferrari 296 gt3").Should().Be("GT3 Endurance", "a troca por carro continua");
    }

    [Fact]
    public void Missing_files_give_defaults()
    {
        _store.LoadApp().Should().BeEquivalentTo(new AppSettings());
        var profile = _store.LoadProfile("Padrão");
        profile.Overlay(OverlayIds.Standings).Enabled.Should().BeTrue();
        profile.Overlay(OverlayIds.Relative).Enabled.Should().BeFalse();
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.All, "o modo treino aparece para quem acabou de instalar (2026-11-15; as três marcações desde a L.19)");
    }

    [Fact]
    public void App_settings_round_trip()
    {
        var settings = new AppSettings
        {
            Language = AppLanguage.Spanish,
            Theme = AppTheme.Light,
            Accent = AccentColor.Violet,
            OverlayOpacity = 0.6,
            UniformOpacity = false,
            Startup = new StartupSettings { StartWithWindows = true, CloseToTray = false },
            Performance = new PerformanceSettings { TableRefreshHz = 20, LowCpu = true },
            Notifications = new NotificationSettings { Updates = false, BackupCreated = true },
        };
        _store.SaveApp(settings);
        _store.LoadApp().Should().BeEquivalentTo(settings);
    }

    [Fact]
    public void Profile_round_trip_with_placement()
    {
        var placement = new OverlayPlacement(@"\\.\DISPLAY2", 1920, 0, 2560, 1440, 0.25, 0.1, @"\\?\DISPLAY#LGUW#5&1&0&UID4352");
        var profile = Profile.CreateDefault("GT3 Sprint")
            .With(OverlayIds.Standings, new OverlayConfig(true, ShowIn.Qualify | ShowIn.Race, 1.15, 0.7, placement));
        _store.SaveProfile(profile);

        var loaded = _store.LoadProfile("GT3 Sprint");
        loaded.Overlay(OverlayIds.Standings).Should().Be(profile.Overlay(OverlayIds.Standings));
        loaded.Overlays.Should().HaveCount(9);
    }

    [Fact]
    public void Profile_keeps_rules_and_hotkeys()
    {
        var profile = Profile.CreateDefault("Stream") with
        {
            Rules = new VisibilitySettings { HideInReplay = false, HideWhenGameClosed = false },
            Hotkeys = new HotkeySettings().With(HotkeyActions.HideAll, Hotkey.Parse("Alt+F9")),
        };
        _store.SaveProfile(profile);

        var loaded = _store.LoadProfile("Stream");
        loaded.Rules.Should().Be(profile.Rules);
        loaded.Hotkeys.Get(HotkeyActions.HideAll).ToString().Should().Be("Alt+F9");
        loaded.Hotkeys.Get(HotkeyActions.EditMode).ToString().Should().Be("Ctrl+Shift+E");
    }

    [Fact]
    public void Version_1_profiles_let_the_tables_follow_the_default_rate()
    {
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(Path.Combine(_root, "profiles", "Velho.json"),
            "{ \"schemaVersion\": 1, \"name\": \"Velho\", \"standings\": { \"refreshHz\": 10 }, \"relative\": { \"refreshHz\": 10 } }");

        var loaded = _store.LoadProfile("Velho");
        loaded.SchemaVersion.Should().Be(Profile.CurrentSchemaVersion);
        loaded.Standings.RefreshHz.Should().Be(0);
        loaded.Relative.RefreshHz.Should().Be(0);
        new PerformanceSettings().TableHz(loaded.Standings.RefreshHz).Should().Be(10);
        new PerformanceSettings { TableRefreshHz = 20, LowCpu = true }.TableHz(0).Should().Be(5);
    }

    [Fact]
    public void Json_uses_camel_case_schema_version_and_enum_names()
    {
        _store.SaveApp(new AppSettings());
        var json = File.ReadAllText(Path.Combine(_root, "settings.json"));
        json.Should().Contain($"\"schemaVersion\": {AppSettings.CurrentSchemaVersion}").And.Contain("\"theme\": \"Dark\"");
    }

    [Fact]
    public void Corrupt_file_gives_defaults_and_keeps_a_copy()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{ isto não é json");

        _store.LoadApp().Should().BeEquivalentTo(new AppSettings());
        File.Exists(Path.Combine(_root, "settings.json.bad")).Should().BeTrue();
    }

    [Fact]
    public void Save_leaves_no_temporary_file()
    {
        _store.SaveApp(new AppSettings());
        Directory.GetFiles(_root).Should().NotContain(f => f.EndsWith(".tmp"));
    }

    [Fact]
    public void Profile_file_name_is_safe()
    {
        Path.GetFileName(_store.ProfilePath("Endurance: multi/classe")).Should().Be("Endurance_ multi_classe.json");
    }
}
