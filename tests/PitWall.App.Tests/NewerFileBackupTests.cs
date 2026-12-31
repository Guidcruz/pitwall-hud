using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// Revisão 1 da L.29 (B1): um backup feito por esta versão, com um perfil ou settings.json de versão mais nova na pasta,
/// é restaurável por ela, em Substituir e em Mesclar, sem apagar nem rebaixar o arquivo mais novo do disco.
/// </summary>
[Collection("Loc")]
public class NewerFileBackupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-newerbackup-" + Guid.NewGuid().ToString("N"));
    private static readonly int NewerProfile = Profile.CurrentSchemaVersion + 1;
    private static readonly int NewerSettings = AppSettings.CurrentSchemaVersion + 1;

    public NewerFileBackupTests() => Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string ProfileFile(string name) => Path.Combine(_root, "profiles", name + ".json");

    private string SettingsFile => Path.Combine(_root, "settings.json");

    /// <summary>Padrão e Sprint desta versão, GT3 de uma versão mais nova (com um campo que esta não conhece).</summary>
    private string Prepare(bool newerSettings = false)
    {
        var store = new SettingsStore(new AppPaths(_root));
        store.SaveProfile(Profile.CreateDefault());
        store.SaveProfile(Profile.CreateDefault("Sprint"));
        var gt3 = $$"""{ "schemaVersion": {{NewerProfile}}, "name": "GT3", "campoNovo": 1 }""";
        File.WriteAllText(ProfileFile("GT3"), gt3);
        if (newerSettings)
            File.WriteAllText(SettingsFile, $$"""{ "schemaVersion": {{NewerSettings}}, "onboardingDone": true, "campoNovo": 1 }""");
        return gt3;
    }

    private (SettingsService Settings, BackupService Backups) Open()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        return (settings, new BackupService(settings, "0.1.0", NullLogger.Instance));
    }

    [Fact]
    public void Snapshot_with_a_newer_profile_is_restored_in_replace_and_the_newer_file_stays()
    {
        var gt3 = Prepare();
        var (settings, backups) = Open();
        backups.Snapshot(BackupKind.BeforeReset);
        settings.Profiles.Delete("Sprint").Should().Be(ProfileError.None);

        var plan = backups.Restore(backups.Recent().Single(e => e.Kind == BackupKind.BeforeReset));

        plan.KeptNewer.Should().Equal("GT3");
        File.ReadAllText(ProfileFile("GT3")).Should().Be(gt3, "o perfil mais novo não é apagado nem rebaixado");
        settings.Profiles.All().Select(p => p.Name).Should().BeEquivalentTo([Profile.DefaultName, "GT3", "Sprint"],
            "os outros perfis voltam");
    }

    [Fact]
    public void Snapshot_with_a_newer_profile_is_imported_in_merge_and_the_newer_file_stays()
    {
        var gt3 = Prepare();
        var (settings, backups) = Open();
        var path = backups.Snapshot(BackupKind.Automatic);
        settings.Profiles.Delete("Sprint").Should().Be(ProfileError.None);

        var file = backups.Read(path);
        var plan = backups.Plan(file, ImportMode.Merge);
        backups.Import(file, plan, Path.GetFileName(path));

        File.ReadAllText(ProfileFile("GT3")).Should().Be(gt3);
        settings.Profiles.All().Select(p => p.Name).Should().Contain(["Sprint", "GT3"]);
    }

    [Fact]
    public void Snapshot_with_newer_settings_is_restored_and_the_newer_settings_file_stays()
    {
        Prepare(newerSettings: true);
        var settingsJson = File.ReadAllText(SettingsFile);
        var (settings, backups) = Open();
        backups.Snapshot(BackupKind.BeforeImport);
        settings.Profiles.Delete("Sprint").Should().Be(ProfileError.None);

        var plan = backups.Restore(backups.Recent().Single(e => e.Kind == BackupKind.BeforeImport));

        plan.KeepsNewerSettings.Should().BeFalse("o backup não trouxe o settings.json mais novo: não há o que deixar de aplicar");
        File.ReadAllText(SettingsFile).Should().Be(settingsJson, "o settings.json mais novo fica como estava");
        settings.Profiles.All().Select(p => p.Name).Should().Contain("Sprint");
    }

    [Fact]
    public void Restoring_defaults_keeps_a_copy_of_the_newer_files_it_replaces()
    {
        var gt3 = Prepare(newerSettings: true);
        var settingsJson = File.ReadAllText(SettingsFile);
        var (settings, _) = Open();

        settings.RestoreDefaults();

        var copies = Path.Combine(_root, "backups", SettingsStore.NewerBackupFolder);
        File.ReadAllText(Path.Combine(copies, "profiles", $"GT3.v{NewerProfile}.json")).Should().Be(gt3);
        File.ReadAllText(Path.Combine(copies, $"settings.v{NewerSettings}.json")).Should().Be(settingsJson);
        File.Exists(ProfileFile("GT3")).Should().BeFalse("Restaurar padrões apaga, depois da cópia");
    }
}
