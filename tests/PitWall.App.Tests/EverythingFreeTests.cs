using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// GR-020.1, tudo grátis: o que era de apoiador funciona sem licença nenhuma, com os padrões de hoje. A troca de perfil
/// por carro e o backup automático (os dois paravam na licença de apoiador antes); no Sobre, o link do Ko-fi, o bloco
/// das doações e o canal Beta que se escolhe sem licença.
/// </summary>
[Collection("Loc")]
public class EverythingFreeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-free-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>A tela Sobre, sem rede: o servidor de mentira responde 404 e a procura nunca é chamada.</summary>
    private (SettingsService Settings, AboutPageViewModel About) About(Action<Uri>? open = null)
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var client = new UpdateClient(new HttpClient(new NoNetwork()), new Uri("https://api.github.test/releases"),
            AppVersion.Parse("0.1.0"), []);
        var about = WpfHost.Run(() =>
        {
            var updates = new UpdateService(settings, client, Path.Combine(_root, "cache", "updates"), () => false,
                new AutoUpdatePolicy(false), NullLogger.Instance);
            return new AboutPageViewModel(settings, updates, () => false, NullLogger.Instance, open);
        });
        return (settings, about);
    }

    [Theory]
    [InlineData("pt-BR", "Doações")]
    [InlineData("en", "Donations")]
    [InlineData("es", "Donaciones")]
    public void About_has_the_kofi_link_and_the_donation_block(string culture, string title)
    {
        var (_, about) = About();
        WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
            return 0;
        });

        about.HasKofi.Should().BeTrue("o link discreto do Ko-fi fica no Sobre (GR-020, decisão 4)");
        // Só confere que o botão está pronto: executar abriria o navegador.
        about.OpenKofiCommand.CanExecute(null).Should().BeTrue();
        var donation = about.Credits.Should().ContainSingle(b => b.Title == title).Subject;
        donation.Lines.Should().HaveCount(2).And.OnlyContain(l => l.Length > 0 && !l.StartsWith("About.", StringComparison.Ordinal));
    }

    /// <summary>
    /// GR-020.2: o "Código-fonte" abre o repositório público, e o Ko-fi a página dele, sem abrir o navegador aqui.
    /// </summary>
    [Fact]
    public void Source_code_and_kofi_open_their_pages()
    {
        var opened = new List<Uri>();
        var (_, about) = About(opened.Add);

        WpfHost.Run(() =>
        {
            about.OpenSourceCommand.Execute(null);
            about.OpenKofiCommand.Execute(null);
            return 0;
        });

        var kofi = AppLinks.Kofi;
        kofi.Should().NotBeNull();
        opened.Should().Equal(AppLinks.Repository, kofi!);
        AppLinks.Repository.AbsoluteUri.Should().Be("https://github.com/Guidcruz/pitwall-hud");
    }

    [Fact]
    public void The_beta_pill_can_be_chosen_without_a_license()
    {
        var (settings, about) = About();
        settings.Settings.Updates.Channel.Should().Be(UpdateChannel.Stable, "o padrão de hoje não muda");
        about.Channels.Options.Should().OnlyContain(o => o.IsEnabled, "o Beta é de todos (GR-020, decisão 10)");

        WpfHost.Run(() =>
        {
            about.Channels.Options.Single(o => (UpdateChannel)o.Value == UpdateChannel.Beta).IsSelected = true;
            return 0;
        });

        settings.Settings.Updates.Channel.Should().Be(UpdateChannel.Beta);
        about.Channels.Options.Single(o => o.IsSelected).Value.Should().Be(UpdateChannel.Beta);
    }

    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    [Fact]
    public void The_car_switches_the_profile_without_a_license()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var first = settings.Profile.Name;
        var (gt3, error) = settings.Profiles.Create(settings.Profile, "GT3");
        error.Should().Be(ProfileError.None);
        settings.SaveProfiles(AutoProfileSwitch.AssignCar(settings.Profiles.All(), gt3!.Name, "Ferrari 296 GT3"));
        settings.Profile.Name.Should().Be(first, "criar não troca o perfil ativo");

        // O DispatcherTimer da troca nasce na thread da interface; o teste entrega o carro direto, sem jogo.
        WpfHost.Run(() =>
        {
            var switcher = new AutoProfileSwitcher(null!, settings, NullLogger.Instance);
            switcher.OnCar("Ferrari 296 GT3");
            return 0;
        });

        settings.Profile.Name.Should().Be(gt3.Name);
    }

    [Fact]
    public void The_automatic_backup_runs_without_a_license()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        settings.Settings.Backup.Auto.Should().BeFalse("o padrão de hoje não muda: desligado de fábrica");

        backups.RunAutomaticIfDue(closing: true);
        backups.Recent().Should().BeEmpty("desligado, não grava");

        settings.Update(s => s with { Backup = s.Backup with { Auto = true, Frequency = AutoBackupFrequency.OnClose } });
        backups.RunAutomaticIfDue(closing: true);

        backups.Recent().Should().ContainSingle().Which.Kind.Should().Be(BackupKind.Automatic);
    }
}
