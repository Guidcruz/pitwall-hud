using PitWall.Settings;
using PitWall.Settings.Backups;

namespace PitWall.Settings.Tests;

/// <summary>
/// L.29 (decisões 2 e 5 da auditoria de 23/11): arquivo de versão mais nova recusado sem ser regravado, cópia antes da
/// migração (também na versão gratuita) e gravação com nova tentativa, sem derrubar quem chamou.
/// </summary>
public sealed class StoreRobustnessTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-robust-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;
    private readonly List<(string Path, int Version)> _newer = [];
    private readonly List<string> _failed = [];

    public StoreRobustnessTests()
    {
        _store = new SettingsStore(new AppPaths(_root));
        _store.NewerVersionFound += (path, version) => _newer.Add((path, version));
        _store.SaveFailed += (path, _) => _failed.Add(path);
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string SettingsFile => Path.Combine(_root, "settings.json");

    private string ProfileFile(string name) => Path.Combine(_root, "profiles", name + ".json");

    private static int Newer(int current) => current + 1;

    [Fact]
    public void Newer_settings_are_read_but_never_written_back()
    {
        var version = Newer(AppSettings.CurrentSchemaVersion);
        var json = $$"""{ "schemaVersion": {{version}}, "language": "English", "onboardingDone": true, "campoNovo": 42 }""";
        File.WriteAllText(SettingsFile, json);

        var settings = _store.LoadApp();

        settings.Language.Should().Be(AppLanguage.English, "o que esta versão entende é usado nesta sessão");
        settings.OnboardingDone.Should().BeTrue("a introdução não volta para quem já usava a versão mais nova");
        settings.SchemaVersion.Should().Be(version, "nunca é rebaixado");
        _newer.Should().Equal((SettingsFile, version));
        _store.NewerVersionFiles.Should().ContainSingle();

        _store.SaveApp(settings with { Language = AppLanguage.Spanish }).Should().BeFalse();
        File.ReadAllText(SettingsFile).Should().Be(json, "o arquivo da versão mais nova fica como estava");
        _store.LoadApp();
        _newer.Should().HaveCount(1, "o aviso é uma vez por arquivo");
    }

    [Fact]
    public void Newer_profile_is_read_but_never_written_back()
    {
        var version = Newer(Profile.CurrentSchemaVersion);
        var original = Profile.CreateDefault("GT3") with { SchemaVersion = version };
        JsonStore.SaveAtomic(ProfileFile("GT3"), original);
        var json = File.ReadAllText(ProfileFile("GT3"));

        var profile = _store.LoadProfile("GT3");

        profile.SchemaVersion.Should().Be(version);
        _store.SaveProfile(profile with { LastUsedUtc = DateTime.UtcNow }).Should().BeFalse();
        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);
        _store.LoadAllProfiles().Single().SchemaVersion.Should().Be(version, "a lista também não rebaixa");
        _newer.Should().ContainSingle(n => n.Path.EndsWith("GT3.json"));
    }

    [Fact]
    public void Newer_profile_this_version_cannot_read_is_not_turned_into_bad_nor_replaced()
    {
        // Um valor que só a versão mais nova conhece (antes da L.29, virava ".bad" e um perfil novo era gravado por cima).
        var version = Newer(Profile.CurrentSchemaVersion);
        var json = $$"""{ "schemaVersion": {{version}}, "name": "GT3", "radar": { "appear": "UmModoNovo" } }""";
        File.WriteAllText(ProfileFile("GT3"), json);

        var profile = _store.LoadProfile("GT3");

        profile.SchemaVersion.Should().Be(version, "o padrão em memória leva a versão do arquivo, para não ser gravado");
        File.Exists(ProfileFile("GT3") + ".bad").Should().BeFalse("o arquivo não está danificado: é de outra versão");
        _store.SaveProfile(profile).Should().BeFalse();
        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);
        _newer.Should().ContainSingle();
    }

    [Fact]
    public void Newer_profile_cannot_be_renamed_but_can_be_copied()
    {
        var version = Newer(Profile.CurrentSchemaVersion);
        JsonStore.SaveAtomic(ProfileFile("GT3"), Profile.CreateDefault("GT3") with { SchemaVersion = version });
        var json = File.ReadAllText(ProfileFile("GT3"));
        var manager = new ProfileManager(_store);

        manager.Rename("GT3", "Sprint").Error.Should().Be(ProfileError.NewerVersion,
            "renomear grava o arquivo novo rebaixado e apaga o antigo");
        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);

        var (copy, error) = manager.Duplicate("GT3", "cópia");
        error.Should().Be(ProfileError.None);
        copy!.SchemaVersion.Should().Be(Profile.CurrentSchemaVersion, "a cópia é um arquivo novo desta versão");
        File.Exists(ProfileFile("GT3 (cópia)")).Should().BeTrue();
        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);
    }

    [Fact]
    public void Old_settings_are_copied_before_the_migration_once()
    {
        var json = """{ "schemaVersion": 1, "language": "English" }""";
        File.WriteAllText(SettingsFile, json);

        _store.LoadApp().SchemaVersion.Should().Be(AppSettings.CurrentSchemaVersion);
        _store.LoadApp();

        var folder = Path.Combine(_root, "backups", SettingsStore.MigrationBackupFolder);
        Directory.GetFiles(folder).Select(Path.GetFileName).Should().Equal("settings.v1.json");
        File.ReadAllText(Path.Combine(folder, "settings.v1.json")).Should().Be(json, "a cópia é o arquivo como estava");
    }

    [Fact]
    public void Old_profiles_are_copied_before_the_migration_and_a_different_one_gets_a_new_name()
    {
        var first = """{ "schemaVersion": 4, "name": "Padrão" }""";
        File.WriteAllText(ProfileFile("Padrão"), first);
        _store.LoadAllProfiles().Single().SchemaVersion.Should().Be(Profile.CurrentSchemaVersion);
        _store.LoadProfile("Padrão");

        var second = """{ "schemaVersion": 4, "name": "Padrão", "lastUsedUtc": "2026-11-20T10:00:00Z" }""";
        File.WriteAllText(ProfileFile("Padrão"), second);
        _store.LoadProfile("Padrão");

        var folder = Path.Combine(_root, "backups", SettingsStore.MigrationBackupFolder, "profiles");
        Directory.GetFiles(folder).Select(Path.GetFileName).Order().Should().Equal("Padrão.v4-2.json", "Padrão.v4.json");
        File.ReadAllText(Path.Combine(folder, "Padrão.v4.json")).Should().Be(first);
        File.ReadAllText(Path.Combine(folder, "Padrão.v4-2.json")).Should().Be(second);
    }

    [Fact]
    public void Current_files_are_not_copied()
    {
        _store.SaveApp(new AppSettings());
        _store.SaveProfile(Profile.CreateDefault("Padrão"));

        _store.LoadApp();
        _store.LoadAllProfiles();

        Directory.Exists(Path.Combine(_root, "backups")).Should().BeFalse();
    }

    [Fact]
    public void Locked_file_is_written_as_soon_as_it_is_released()
    {
        // L.33: solto na segunda espera, sem relógio (o Task.Delay dos testes da L.29 falhou no CI).
        File.WriteAllText(SettingsFile, "{}");
        using (var locked = new LockedFile(SettingsFile, releaseAtWait: 2))
        {
            JsonStore.SaveAtomic(SettingsFile, new AppSettings { UserName = "Marina" }, attempts: 50, TimeSpan.FromMilliseconds(100));
            locked.Waits.Should().Be(2, "a gravação tentou de novo até o arquivo ser solto, e gravou logo depois");
        }

        File.ReadAllText(SettingsFile).Should().Contain("Marina", "a gravação tentou de novo até o arquivo ser solto");
    }

    [Fact]
    public void File_that_stays_locked_is_reported_without_throwing_and_left_as_it_was()
    {
        File.WriteAllText(SettingsFile, """{ "schemaVersion": 2, "userName": "Marina" }""");
        using (new FileStream(SettingsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var saved = true;
            var save = () => saved = _store.SaveApp(new AppSettings { UserName = "Outro" });

            save.Should().NotThrow("quem chamou (a tela, o modo edição) segue; a pessoa é avisada sem caixa modal");
            saved.Should().BeFalse();
        }
        _failed.Should().Equal(SettingsFile);
        File.ReadAllText(SettingsFile).Should().Contain("Marina");
        File.Exists(SettingsFile + ".tmp").Should().BeFalse("o temporário não fica para trás");
    }

    [Fact]
    public void Rename_that_cannot_be_written_keeps_the_old_profile()
    {
        _store.SaveProfile(Profile.CreateDefault("Padrão"));
        _store.SaveProfile(Profile.CreateDefault("GT3"));
        // Uma pasta com o nome do arquivo novo: a gravação falha todas as vezes.
        Directory.CreateDirectory(ProfileFile("Sprint"));
        var manager = new ProfileManager(_store);

        manager.Rename("GT3", "Sprint").Error.Should().Be(ProfileError.NotSaved);

        File.Exists(ProfileFile("GT3")).Should().BeTrue("sem o arquivo novo, apagar o antigo perderia o perfil");
        _failed.Should().ContainSingle();
    }

    [Fact]
    public void Migrator_never_downgrades_a_newer_file()
    {
        var newerProfile = Profile.CreateDefault() with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) };
        SettingsMigrator.Migrate(newerProfile).Should().BeSameAs(newerProfile);
        var newerSettings = new AppSettings { SchemaVersion = Newer(AppSettings.CurrentSchemaVersion) };
        SettingsMigrator.Migrate(newerSettings).Should().BeSameAs(newerSettings);
    }

    [Fact]
    public void Backup_from_a_newer_version_of_the_app_is_rejected()
    {
        // Feito por uma versão mais nova: o perfil dentro do arquivo é mais novo (esta versão nunca põe um assim, abaixo).
        var path = Path.Combine(_root, "de-uma-versao-nova.pwhud");
        BackupArchive.Write(path, BackupContents.All, BackupKind.Export, null, "0.2.0", [Profile.CreateDefault()],
            new AppSettings(), DateTime.UtcNow);
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Update))
        {
            using var entry = zip.CreateEntry("profiles/2.json").Open();
            System.Text.Json.JsonSerializer.Serialize(entry,
                Profile.CreateDefault("GT3") with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) }, JsonStore.Options);
        }

        var read = () => BackupArchive.Read(path);

        read.Should().Throw<BackupFormatException>("importar gravaria o perfil rebaixado");
    }

    [Fact]
    public void Backup_written_by_this_version_leaves_newer_files_out_and_can_be_read_back()
    {
        // Revisão 1 da L.29: antes, o backup desta versão levava o perfil mais novo em memória e o Read recusava o arquivo
        // inteiro (automático, antes de restaurar os padrões, de importar, do pacote): todos irrestauráveis.
        var path = Path.Combine(_root, "desta-versao.pwhud");
        var newer = Profile.CreateDefault("GT3") with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) };
        var newerSettings = new AppSettings { SchemaVersion = Newer(AppSettings.CurrentSchemaVersion), OnboardingDone = true };

        var manifest = BackupArchive.Write(path, BackupContents.All, BackupKind.BeforeReset, null, "0.1.0",
            [Profile.CreateDefault(), newer], newerSettings, DateTime.UtcNow);
        var file = BackupArchive.Read(path);

        manifest.LeftOutNewerProfiles.Should().Equal("GT3");
        manifest.LeftOutNewerSettings.Should().BeTrue();
        file.Profiles.Select(p => p.Name).Should().Equal(Profile.DefaultName);
        file.Settings.Should().BeNull("o settings.json mais novo continua no disco, e não no arquivo");
        file.Manifest.LeftOutNewerProfiles.Should().Equal("GT3");
    }

    [Fact]
    public void Replace_keeps_newer_profiles_and_renames_the_incoming_one_with_the_same_name()
    {
        var file = new BackupFile(new BackupManifest { Contents = BackupContents.All, ActiveProfile = "GT3" },
            [Profile.CreateDefault(), Profile.CreateDefault("GT3")], new AppSettings { Language = AppLanguage.English });
        var newer = Profile.CreateDefault("GT3") with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) };
        var current = new[] { Profile.CreateDefault(), newer, Profile.CreateDefault("Sprint") };
        var newerSettings = new AppSettings { SchemaVersion = Newer(AppSettings.CurrentSchemaVersion) };

        var plan = ImportPlanner.Plan(file, current, ImportMode.Replace, "importado", newerSettings);

        plan.Removed.Should().Equal(Profile.DefaultName, "Sprint");
        plan.KeptNewer.Should().Equal("GT3");
        plan.Added.Select(a => a.Profile.Name).Should().Equal(Profile.DefaultName, "GT3 (importado)");
        plan.ActiveProfile.Should().Be("GT3 (importado)", "o ativo do arquivo, com o nome com que entra");
        plan.KeepsNewerSettings.Should().BeTrue();
        (plan.ReplacesGeneral, plan.ReplacesPersonal).Should().Be((false, false), "o settings.json mais novo fica como está");
    }

    [Theory]
    [InlineData("GT3", "GT3 (importado)")]
    [InlineData("GT3 (importado)", "GT3")]
    public void Replace_never_gives_two_incoming_profiles_the_same_name(string first, string second)
    {
        // Revisão 2 da L.29: com "GT3" mais novo na pasta, o "GT3" do arquivo virava "GT3 (importado)", e o
        // "GT3 (importado)" do arquivo entrava com o mesmo nome: o ApplyImport gravava um por cima do outro.
        var file = new BackupFile(new BackupManifest { Contents = BackupContents.All },
            [Profile.CreateDefault(first), Profile.CreateDefault(second)], null);
        var newer = Profile.CreateDefault("GT3") with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) };

        var plan = ImportPlanner.Plan(file, [Profile.CreateDefault(), newer], ImportMode.Replace, "importado");

        var names = plan.Added.Select(a => a.Profile.Name).ToList();
        names.Should().HaveCount(2).And.OnlyHaveUniqueItems();
        names.Should().NotContain("GT3", "o GT3 mais novo da pasta fica como está");
        plan.KeptNewer.Should().Equal("GT3");
    }

    [Fact]
    public void Replace_with_many_newer_profiles_still_brings_the_file()
    {
        // Revisão 2 da L.29 falava do limite de 5 do gratuito, com 5 perfis mais novos na pasta. Sem limite (GR-020), o
        // perfil do arquivo entra, o desta versão sai e os mais novos ficam.
        var newer = Enumerable.Range(1, 5)
            .Select(i => Profile.CreateDefault($"Novo {i}") with { SchemaVersion = Newer(Profile.CurrentSchemaVersion) });
        var current = newer.Append(Profile.CreateDefault()).ToList();
        var file = new BackupFile(new BackupManifest { Contents = BackupContents.All }, [Profile.CreateDefault("Sprint")], null);

        var plan = ImportPlanner.Plan(file, current, ImportMode.Replace, "importado");

        plan.Added.Select(a => a.Profile.Name).Should().Equal("Sprint");
        plan.Removed.Should().Equal(Profile.DefaultName);
        plan.KeptNewer.Should().HaveCount(5);
    }

    [Fact]
    public void Newer_profile_locked_at_startup_is_waited_for_and_not_turned_into_bad()
    {
        // Revisão 1 da L.29: a versão era lida à parte, sem espera; preso, o arquivo caía no caminho comum, virava ".bad" e
        // o padrão desta versão ia por cima. L.33: solto na primeira espera, sem relógio (o Task.Delay falhou no CI).
        var json = $$"""{ "schemaVersion": {{Newer(Profile.CurrentSchemaVersion)}}, "name": "GT3", "radar": { "appear": "UmModoNovo" } }""";
        File.WriteAllText(ProfileFile("GT3"), json);
        Profile profile;
        using (var locked = new LockedFile(ProfileFile("GT3"), releaseAtWait: 1))
        {
            profile = _store.LoadProfile("GT3");
            locked.Waits.Should().Be(1, "a leitura esperou pelo arquivo preso e leu logo depois de ele ser solto");
        }

        SettingsMigrator.IsNewer(profile).Should().BeTrue();
        File.Exists(ProfileFile("GT3") + ".bad").Should().BeFalse();
        _store.SaveProfile(profile with { LastUsedUtc = DateTime.UtcNow }).Should().BeFalse();
        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);
    }

    [Fact]
    public void Saving_a_locked_file_tries_4_times_150_ms_apart()
    {
        // docs/01 §Persistência ("4 vezes, 150 ms entre elas (`JsonStore.SaveAtomic`), no máximo ~0,5 s por arquivo na
        // thread da interface") e docs/11 §Desconexão e falhas ("o `JsonStore` tenta 4 vezes, com 150 ms entre elas"). Os testes de contagem
        // de esperas (3 numa falha) seguem estes números; a espera em si não é medida com relógio (L.33).
        JsonStore.SaveAttempts.Should().Be(4);
        JsonStore.SaveRetryEvery.Should().Be(TimeSpan.FromMilliseconds(150));
    }

    [Fact]
    public void After_a_failed_save_the_next_one_tries_once_without_waiting()
    {
        // Revisão 1 da L.29: com o arquivo preso de vez, cada mudança pagava as 4 tentativas (~0,5 s) na interface.
        // L.33: as esperas contadas no lugar dos cronômetros, que dependiam da velocidade da máquina.
        File.WriteAllText(SettingsFile, "{}");
        using (var locked = new LockedFile(SettingsFile))
        {
            _store.SaveApp(new AppSettings()).Should().BeFalse();
            _store.FailingFiles.Should().Equal(Path.GetFullPath(SettingsFile));
            locked.Waits.Should().Be(3, "a primeira falha insiste, com espera entre as tentativas");

            _store.SaveApp(new AppSettings()).Should().BeFalse();
            locked.Waits.Should().Be(3, "a seguinte tenta uma vez só, sem esperar");
        }
        _store.SaveApp(new AppSettings()).Should().BeTrue();
        _store.FailingFiles.Should().BeEmpty("deu certo: a próxima falha volta a insistir");
    }

    [Fact]
    public void Failures_are_kept_per_file()
    {
        // Teste na tela de 24/11: com o perfil preso, uma gravação boa do settings.json tirava o aviso (e voltava às 4
        // tentativas no perfil preso). Agora cada arquivo responde só por si.
        File.WriteAllText(ProfileFile("Padrão"), "{}");
        var recovered = new List<string>();
        _store.SaveRecovered += recovered.Add;
        using (var locked = new LockedFile(ProfileFile("Padrão")))
        {
            _store.SaveProfile(Profile.CreateDefault()).Should().BeFalse();
            locked.Waits.Should().Be(3, "a primeira falha do perfil insiste, com espera");

            _store.SaveApp(new AppSettings()).Should().BeTrue("o settings.json está solto");
            _store.FailingFiles.Should().Equal([Path.GetFullPath(ProfileFile("Padrão"))], "o perfil continua preso");
            recovered.Should().BeEmpty();

            _store.SaveProfile(Profile.CreateDefault()).Should().BeFalse();
            locked.Waits.Should().Be(3,
                "o perfil preso continua tentando uma vez só, sem esperar, mesmo com o settings.json gravado no meio");
        }
        _store.SaveProfile(Profile.CreateDefault()).Should().BeTrue();
        _store.FailingFiles.Should().BeEmpty();
        recovered.Should().Equal(Path.GetFullPath(ProfileFile("Padrão")));
    }

    [Fact]
    public void Deleting_a_newer_profile_keeps_a_copy_first()
    {
        var json = $$"""{ "schemaVersion": {{Newer(Profile.CurrentSchemaVersion)}}, "name": "GT3" }""";
        File.WriteAllText(ProfileFile("GT3"), json);

        _store.DeleteProfile("GT3").Should().BeTrue();

        File.Exists(ProfileFile("GT3")).Should().BeFalse();
        var copy = Path.Combine(_root, "backups", SettingsStore.NewerBackupFolder, "profiles",
            $"GT3.v{Newer(Profile.CurrentSchemaVersion)}.json");
        File.ReadAllText(copy).Should().Be(json);
    }

    [Fact]
    public void Newer_profile_is_not_deleted_without_the_copy()
    {
        var json = $$"""{ "schemaVersion": {{Newer(Profile.CurrentSchemaVersion)}}, "name": "GT3" }""";
        File.WriteAllText(ProfileFile("GT3"), json);
        _store.SaveProfile(Profile.CreateDefault());
        // "backups" é um arquivo: a pasta da cópia não pode ser criada.
        File.WriteAllText(Path.Combine(_root, "backups"), "");
        var manager = new ProfileManager(_store);

        manager.Delete("GT3").Should().Be(ProfileError.NotSaved);

        File.ReadAllText(ProfileFile("GT3")).Should().Be(json);
    }

    [Fact]
    public void Writing_over_a_newer_file_on_purpose_keeps_a_copy_first()
    {
        // "Restaurar padrões" grava configurações novas por cima de um settings.json mais novo.
        var json = $$"""{ "schemaVersion": {{Newer(AppSettings.CurrentSchemaVersion)}}, "onboardingDone": true }""";
        File.WriteAllText(SettingsFile, json);
        _store.LoadApp();

        _store.SaveApp(new AppSettings { OnboardingDone = true }).Should().BeTrue();

        var copy = Path.Combine(_root, "backups", SettingsStore.NewerBackupFolder, $"settings.v{Newer(AppSettings.CurrentSchemaVersion)}.json");
        File.ReadAllText(copy).Should().Be(json);
        _store.NewerVersionFiles.Should().BeEmpty("o arquivo agora é desta versão");
    }

    [Fact]
    public void Newer_settings_this_version_cannot_read_do_not_bring_the_onboarding_back()
    {
        File.WriteAllText(SettingsFile, $$"""{ "schemaVersion": {{Newer(AppSettings.CurrentSchemaVersion)}}, "theme": "UmTemaNovo" }""");

        var settings = _store.LoadApp();

        settings.OnboardingDone.Should().BeTrue("quem abriu a versão mais nova já passou pela introdução");
        File.Exists(SettingsFile + ".bad").Should().BeFalse();
    }

    [Fact]
    public void Diagnostic_report_does_not_turn_a_newer_settings_file_into_bad()
    {
        File.WriteAllText(SettingsFile, $$"""{ "schemaVersion": {{Newer(AppSettings.CurrentSchemaVersion)}}, "theme": "UmTemaNovo" }""");
        File.WriteAllText(SettingsFile + ".bad", "o .bad de antes");

        PitWall.Settings.Diagnostics.DiagnosticReport.Build(new AppPaths(_root), ["PitWall HUD 0.1.0"],
            new PitWall.Settings.Diagnostics.Redactor("Marina", "marina", @"C:\Users\marina"));

        File.ReadAllText(SettingsFile + ".bad").Should().Be("o .bad de antes");
    }
}
