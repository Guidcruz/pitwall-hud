using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.Settings.Backups;

namespace PitWall.Settings.Tests;

/// <summary>Backup › Exportar, Importar e backups recentes (docs/03 §4, docs/10 "exportar → importar → restaurar").</summary>
public class BackupTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 10, 9, 18, 30, 0, DateTimeKind.Utc);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-backup-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static readonly OverlayPlacement Somewhere = new(@"\\.\DISPLAY1", 0, 0, 1920, 1080, 0.1, 0.2);

    private static Profile Endurance()
    {
        var p = Profile.CreateDefault("Endurance");
        p = p.With(OverlayIds.Fuel, p.Overlay(OverlayIds.Fuel) with { Enabled = true, Scale = 1.15, Placement = Somewhere });
        return p with
        {
            Standings = p.Standings with { Name = NameFormat.Last },
            Hotkeys = p.Hotkeys.With(HotkeyActions.EditMode, Hotkey.Parse("Ctrl+Alt+K")),
            LastUsedUtc = Now,
        };
    }

    private static AppSettings Settings() => new()
    {
        Language = AppLanguage.Spanish,
        UserName = "Marina Costa",
        ActiveProfile = "Endurance",
        OnboardingDone = true,
        Units = new UnitSettings { Speed = PitWall.Core.Formatting.SpeedUnit.Mph },
        // A tela dos overlays do outro PC (L.20): não vem junto ao importar.
        OverlayScreen = new OverlayScreenSettings
        {
            Mode = OverlayScreenMode.Monitor,
            Monitor = new MonitorRef(@"\\.\DISPLAY5", 1920, 0, 2560, 1440),
        },
    };

    private string Export(BackupContents contents, params Profile[] profiles)
    {
        var path = Path.Combine(_root, "export.pwhud");
        BackupArchive.Write(path, contents, BackupKind.Export, null, "0.1.0", profiles, Settings(), Now);
        return path;
    }

    [Fact]
    public void Everything_round_trips()
    {
        var file = BackupArchive.Read(Export(BackupContents.All, Endurance(), Profile.CreateDefault()));

        file.Manifest.Contents.Should().Be(BackupContents.All);
        file.Manifest.CreatedUtc.Should().Be(Now);
        file.Manifest.ActiveProfile.Should().Be("Endurance");
        file.Profiles.Select(p => p.Name).Should().Equal("Endurance", Profile.DefaultName);
        var endurance = file.Profiles[0];
        endurance.Overlay(OverlayIds.Fuel).Placement.Should().Be(Somewhere);
        endurance.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.15);
        endurance.Standings.Name.Should().Be(NameFormat.Last);
        endurance.Hotkeys.Get(HotkeyActions.EditMode).ToString().Should().Be("Ctrl+Alt+K");
        endurance.LastUsedUtc.Should().BeNull();
        file.Settings!.Language.Should().Be(AppLanguage.Spanish);
        file.Settings.UserName.Should().Be("Marina Costa");
    }

    [Fact]
    public void Sharing_a_layout_leaves_out_personal_data_and_the_rest()
    {
        var file = BackupArchive.Read(Export(BackupContents.Layouts, Endurance()));

        var p = file.Profiles.Single();
        p.Overlay(OverlayIds.Fuel).Placement.Should().Be(Somewhere);
        p.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.15);
        // Configurações dos overlays e atalhos voltam ao padrão.
        p.Overlay(OverlayIds.Fuel).Enabled.Should().BeFalse();
        p.Standings.Name.Should().Be(new StandingsSettings().Name);
        p.Hotkeys.Get(HotkeyActions.EditMode).Should().Be(new HotkeySettings().Get(HotkeyActions.EditMode));
        file.Settings.Should().BeNull();
    }

    [Fact]
    public void Overlay_settings_without_layouts_drop_positions()
    {
        var p = BackupArchive.Read(Export(BackupContents.OverlaySettings, Endurance())).Profiles.Single();
        p.Overlay(OverlayIds.Fuel).Enabled.Should().BeTrue();
        p.Overlay(OverlayIds.Fuel).Placement.Should().BeNull();
        p.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.0);
        p.Standings.Name.Should().Be(NameFormat.Last);
    }

    [Fact]
    public void General_settings_without_personal_data_have_no_name()
    {
        var file = BackupArchive.Read(Export(BackupContents.General, Endurance()));
        file.Profiles.Should().BeEmpty();
        file.Settings!.Language.Should().Be(AppLanguage.Spanish);
        file.Settings.UserName.Should().BeEmpty();
    }

    [Fact]
    public void Not_a_backup_is_rejected()
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "x.pwhud");
        File.WriteAllText(path, "isto não é um zip");
        var act = () => BackupArchive.Read(path);
        act.Should().Throw<BackupFormatException>();
        BackupArchive.ReadManifest(path).Should().BeNull();
    }

    [Fact]
    public void Merge_renames_profiles_that_already_exist()
    {
        var file = BackupArchive.Read(Export(BackupContents.All, Endurance(), Profile.CreateDefault()));
        var current = new[] { Profile.CreateDefault(), Profile.CreateDefault("Endurance"), Profile.CreateDefault("Endurance (importado)") };

        var plan = ImportPlanner.Plan(file, current, ImportMode.Merge, "importado");

        plan.Added.Select(a => a.Profile.Name).Should().Equal("Endurance (importado 2)", "Padrão (importado)");
        plan.Added.Should().OnlyContain(a => a.Renamed);
        plan.Removed.Should().BeEmpty();
        plan.ActiveProfile.Should().BeNull();
    }

    [Fact]
    public void Merge_has_no_profile_limit()
    {
        // GR-020: tudo grátis. Antes, no gratuito, só cabiam 2 dos 4 (o limite de 5); agora entram todos.
        var many = Enumerable.Range(1, 4).Select(n => Profile.CreateDefault($"Arquivo {n}")).ToArray();
        var file = BackupArchive.Read(Export(BackupContents.All, many));
        var current = Enumerable.Range(1, 3).Select(n => Profile.CreateDefault($"Meu {n}")).ToList();

        var plan = ImportPlanner.Plan(file, current, ImportMode.Merge, "importado");
        plan.Added.Select(a => a.Profile.Name).Should().Equal("Arquivo 1", "Arquivo 2", "Arquivo 3", "Arquivo 4");
        plan.Removed.Should().BeEmpty();
    }

    [Fact]
    public void Replace_takes_the_place_of_every_profile_and_keeps_the_active_one_from_the_file()
    {
        var file = BackupArchive.Read(Export(BackupContents.All, Profile.CreateDefault(), Endurance()));
        var current = new[] { Profile.CreateDefault(), Profile.CreateDefault("Sprint") };

        var plan = ImportPlanner.Plan(file, current, ImportMode.Replace, "importado");

        plan.Removed.Should().Equal(Profile.DefaultName, "Sprint");
        plan.Added.Select(a => a.Profile.Name).Should().Equal(Profile.DefaultName, "Endurance");
        plan.ActiveProfile.Should().Be("Endurance");
        plan.ReplacesGeneral.Should().BeTrue();
    }

    [Fact]
    public void Importing_settings_keeps_what_belongs_to_this_pc()
    {
        var file = BackupArchive.Read(Export(BackupContents.General | BackupContents.Personal));
        var current = new AppSettings
        {
            UserName = "Lucas",
            ActiveProfile = "Meu",
            OnboardingDone = true,
            Backup = new BackupSettings { Folder = @"D:\Sync" },
            OverlayScreen = new OverlayScreenSettings { GamePromptDone = true },
        };
        var plan = ImportPlanner.Plan(file, [], ImportMode.Merge, "importado");

        var result = ImportPlanner.ApplySettings(current, file, plan);

        result.Language.Should().Be(AppLanguage.Spanish);
        result.Units.Speed.Should().Be(PitWall.Core.Formatting.SpeedUnit.Mph);
        result.UserName.Should().Be("Marina Costa");
        result.ActiveProfile.Should().Be("Meu");
        result.Backup.Folder.Should().Be(@"D:\Sync");
        result.OverlayScreen.Should().Be(current.OverlayScreen, "as telas de outro PC não estão neste (L.20)");
    }

    [Fact]
    public void Backup_before_bringing_the_overlays_has_its_own_file_name()
    {
        var path = BackupFolder.NewPath(_root, BackupKind.BeforeScreen, new DateTime(2026, 11, 16, 21, 5, 0));
        Path.GetFileName(path).Should().Be("pitwallhud-20261116-210500-antes-da-tela.pwhud");
    }

    [Fact]
    public void Folder_lists_newest_first_and_keeps_ten()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "outro-arquivo.pwhud"), "não é do app");
        for (var i = 0; i < 12; i++)
        {
            var local = new DateTime(2026, 10, 1, 12, 0, 0).AddHours(i);
            BackupArchive.Write(BackupFolder.NewPath(_root, BackupKind.Automatic, local), BackupContents.All,
                BackupKind.Automatic, null, "0.1.0", [Profile.CreateDefault()], new AppSettings(), local.ToUniversalTime());
        }

        BackupFolder.Prune(_root);

        var list = BackupFolder.List(_root);
        list.Should().HaveCount(BackupFolder.Keep);
        list.Should().BeInDescendingOrder(e => e.CreatedUtc);
        list[0].Kind.Should().Be(BackupKind.Automatic);
        File.Exists(Path.Combine(_root, "outro-arquivo.pwhud")).Should().BeTrue();
    }

    [Theory]
    [InlineData(AutoBackupFrequency.OnClose, null, false, false)]
    [InlineData(AutoBackupFrequency.OnClose, null, true, true)]
    [InlineData(AutoBackupFrequency.Daily, null, false, true)]
    [InlineData(AutoBackupFrequency.Daily, 20, false, false)]
    [InlineData(AutoBackupFrequency.Daily, 25, false, true)]
    [InlineData(AutoBackupFrequency.Weekly, 24 * 6, true, false)]
    [InlineData(AutoBackupFrequency.Weekly, 24 * 7, false, true)]
    public void Automatic_backup_is_due(AutoBackupFrequency frequency, int? hoursSinceLast, bool closing, bool due)
    {
        var settings = new BackupSettings { Auto = true, Frequency = frequency };
        DateTime? last = hoursSinceLast is { } h ? Now.AddHours(-h) : null;
        BackupFolder.IsAutoDue(settings, last, Now, closing).Should().Be(due);
        BackupFolder.IsAutoDue(settings with { Auto = false }, null, Now, closing: true).Should().BeFalse();
    }
}
