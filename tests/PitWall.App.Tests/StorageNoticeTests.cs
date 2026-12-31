using System.Globalization;
using System.IO;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// L.29 (decisões 2 e 5 da auditoria de 23/11), sem janela: a gravação que não dá certo vira um aviso na janela (sem
/// caixa modal e sem derrubar a abertura) e some na próxima que der; o arquivo de versão mais nova é avisado e o menu
/// de perfil diz por que não renomeia.
/// </summary>
[Collection("Loc")]
public class StorageNoticeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-storage-" + Guid.NewGuid().ToString("N"));

    public StorageNoticeTests() => Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private SettingsService Open() => new(new SettingsStore(new AppPaths(_root)));

    private string ProfileFile(string name) => Path.Combine(_root, "profiles", name + ".json");

    [Fact]
    public void Locked_profile_at_startup_is_a_notice_that_goes_away_when_saving_works_again()
    {
        new SettingsStore(new AppPaths(_root)).SaveProfile(Profile.CreateDefault());
        SettingsService settings;
        var changes = 0;
        // Outro programa lendo o perfil (antivírus): esta versão lê, mas não consegue trocar o arquivo.
        using (new FileStream(ProfileFile(Profile.DefaultName), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var open = () => settings = Open();
            open.Should().NotThrow("antes, a gravação do \"último uso\" na abertura derrubava o app (Error.Startup)");
            settings = Open();
            settings.SaveFailing.Should().BeTrue();
            settings.StorageIssuesChanged += (_, _) => changes++;
        }

        settings.UpdateProfile(p => p with { LastUsedUtc = DateTime.UtcNow });

        settings.SaveFailing.Should().BeFalse("a gravação seguinte deu certo");
        changes.Should().Be(1);
    }

    [Fact]
    public void Newer_settings_are_listed_by_file_name()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"),
            $$"""{ "schemaVersion": {{AppSettings.CurrentSchemaVersion + 1}}, "onboardingDone": true }""");

        var settings = Open();

        settings.NewerVersionFiles.Should().Equal("settings.json");
        settings.SaveFailing.Should().BeFalse("não gravar um arquivo mais novo não é uma falha");
    }

    [Fact]
    public void Profile_menu_says_why_a_newer_profile_is_not_renamed()
    {
        var store = new SettingsStore(new AppPaths(_root));
        store.SaveProfile(Profile.CreateDefault());
        JsonStore.SaveAtomic(ProfileFile("GT3"), Profile.CreateDefault("GT3") with { SchemaVersion = Profile.CurrentSchemaVersion + 1 });
        store.SaveApp(new AppSettings { ActiveProfile = "GT3", OnboardingDone = true });
        var settings = Open();
        var menu = new ProfileMenuViewModel(settings, () => null);

        menu.StartRenameCommand.Execute(null);
        menu.EditName = "Sprint";
        menu.ConfirmRenameCommand.Execute(null);

        menu.Message.Should().Be("Este perfil é de uma versão mais nova do app e não pode ser renomeado nesta versão.");
        File.Exists(ProfileFile("GT3")).Should().BeTrue();
        settings.NewerVersionFiles.Should().Equal("GT3.json");
    }

    [Fact]
    public void Save_failed_notice_comes_back_on_a_new_failure_and_goes_away_when_saving_works()
    {
        new SettingsStore(new AppPaths(_root)).SaveProfile(Profile.CreateDefault());
        var hold = new FileStream(ProfileFile(Profile.DefaultName), FileMode.Open, FileAccess.Read, FileShare.Read);
        var settings = Open();
        var notices = new StorageNoticesViewModel(settings);
        notices.ShowSaveFailedNotice.Should().BeTrue("a gravação do último uso falhou na abertura");

        notices.DismissSaveFailedNoticeCommand.Execute(null);
        notices.ShowSaveFailedNotice.Should().BeFalse();
        settings.UpdateProfile(p => p with { LastUsedUtc = DateTime.UtcNow });
        notices.ShowSaveFailedNotice.Should().BeTrue("outra gravação falhou: a faixa volta");

        hold.Dispose();
        settings.UpdateProfile(p => p with { LastUsedUtc = DateTime.UtcNow });
        notices.ShowSaveFailedNotice.Should().BeFalse("a gravação deu certo: a faixa some sozinha");
    }

    [Fact]
    public void Saving_another_file_does_not_hide_the_notice_of_the_locked_one()
    {
        // Teste na tela de 24/11 (caso locked): a gravação do perfil falhava na abertura e, logo depois, o settings.json
        // gravado logo depois (era o do lembrete de apoio, que saiu no GR-020) desligava a faixa; ela nunca aparecia.
        new SettingsStore(new AppPaths(_root)).SaveProfile(Profile.CreateDefault());
        using var hold = new FileStream(ProfileFile(Profile.DefaultName), FileMode.Open, FileAccess.Read, FileShare.Read);
        var settings = Open();
        var notices = new StorageNoticesViewModel(settings);

        settings.Update(s => s with { UserName = "Teste" });

        settings.SaveFailing.Should().BeTrue("o settings.json gravou, mas o perfil continua sem gravar");
        notices.ShowSaveFailedNotice.Should().BeTrue();

        hold.Dispose();
        settings.UpdateProfile(p => p with { LastUsedUtc = DateTime.UtcNow });
        notices.ShowSaveFailedNotice.Should().BeFalse("o próprio perfil gravou");
    }

    [Fact]
    public void Newer_version_notice_comes_back_only_for_a_file_that_was_not_in_it()
    {
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(Path.Combine(_root, "settings.json"),
            $$"""{ "schemaVersion": {{AppSettings.CurrentSchemaVersion + 1}}, "onboardingDone": true }""");
        var settings = Open();
        var notices = new StorageNoticesViewModel(settings);
        notices.ShowNewerVersionNotice.Should().BeTrue();
        notices.NewerVersionFiles.Should().Be("settings.json");

        notices.DismissNewerVersionNoticeCommand.Execute(null);
        settings.Profiles.All();
        notices.ShowNewerVersionNotice.Should().BeFalse("nenhum arquivo novo: a faixa fechada fica fechada");

        JsonStore.SaveAtomic(ProfileFile("GT3"), Profile.CreateDefault("GT3") with { SchemaVersion = Profile.CurrentSchemaVersion + 1 });
        settings.Profiles.All();
        notices.ShowNewerVersionNotice.Should().BeTrue("o GT3.json não estava na faixa fechada");
        notices.NewerVersionFiles.Should().Be("GT3.json, settings.json");
    }

    [Fact]
    public void A_new_profile_that_could_not_be_written_does_not_leave_the_notice_on()
    {
        // Revisão do 45a7c64: renomear para um nome novo que não grava punha na lista de falhas um arquivo que nunca
        // existiu; nada mais o gravava nem excluía, e a faixa ficava ligada a sessão inteira. O menu já diz que não deu.
        var settings = Open();
        var notices = new StorageNoticesViewModel(settings);
        Directory.CreateDirectory(ProfileFile("Sprint")); // uma pasta com o nome do arquivo novo: a gravação falha

        settings.RenameProfile(settings.Profile.Name, "Sprint").Should().Be(ProfileError.NotSaved);

        settings.SaveFailing.Should().BeFalse();
        notices.ShowSaveFailedNotice.Should().BeFalse();
        File.Exists(ProfileFile(Profile.DefaultName)).Should().BeTrue("o perfil de antes continua");
    }

    [Fact]
    public void Dismissed_save_notice_comes_back_only_on_a_new_failure()
    {
        new SettingsStore(new AppPaths(_root)).SaveProfile(Profile.CreateDefault());
        using var hold = new FileStream(ProfileFile(Profile.DefaultName), FileMode.Open, FileAccess.Read, FileShare.Read);
        var settings = Open();
        var notices = new StorageNoticesViewModel(settings);
        notices.ShowSaveFailedNotice.Should().BeTrue("o perfil ativo preso continua com a faixa");
        notices.DismissSaveFailedNoticeCommand.Execute(null);

        // Outro aviso de armazenamento (um arquivo de versão mais nova achado), sem falha nova.
        JsonStore.SaveAtomic(ProfileFile("GT3"), Profile.CreateDefault("GT3") with { SchemaVersion = Profile.CurrentSchemaVersion + 1 });
        settings.Profiles.All();
        notices.ShowSaveFailedNotice.Should().BeFalse("fechada, a faixa só volta com uma falha nova");

        settings.UpdateProfile(p => p with { LastUsedUtc = DateTime.UtcNow });
        notices.ShowSaveFailedNotice.Should().BeTrue("outra gravação falhou");
    }
}
