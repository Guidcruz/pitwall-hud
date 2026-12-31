using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// A assinatura do instalador no caminho inteiro da atualização (decisão de 2026-11-24): com o .sig certo a versão fica
/// pronta para instalar; sem o .sig ou com um errado, nada fica no disco, o log diz por quê, a tela Sobre mostra o aviso
/// com o botão da página e a mesma versão não é baixada de novo na sessão. Sem rede: um servidor de mentira em memória e
/// uma chave de teste gerada na hora. O "Instalar agora" nunca é chamado.
/// </summary>
[Collection("Loc")]
public class UpdateServiceSignatureTests : IDisposable
{
    private static readonly Uri Feed = new("https://api.github.test/repos/dono/pitwall-hud/releases");
    private static readonly AppVersion New = AppVersion.Parse("9.0.0");
    private static readonly byte[] Installer = Encoding.UTF8.GetBytes("instalador de mentira da 9.0.0");
    private static readonly (byte[] PrivateKey, byte[] PublicKey) Pair = Ed25519.NewKeyPair();

    /// <summary>O testhost tem a assinatura da Microsoft; o app de desenvolvimento não tem nenhuma (InstallerSignature).</summary>
    private static readonly string Unsigned = typeof(UpdateService).Assembly.Location;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-apptests-" + Guid.NewGuid().ToString("N"));
    private readonly LogLines _log = new();

    public UpdateServiceSignatureTests() => Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string Updates => Path.Combine(_root, "cache", "updates");

    private static string Releases(bool withSig) => $$"""
        [
          {
            "tag_name": "v9.0.0", "body": "- Novo", "draft": false, "prerelease": false,
            "html_url": "https://github.test/releases/v9.0.0",
            "assets": [
              { "name": "PitWallHUD-Setup-9.0.0.exe", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-9.0.0.exe", "size": {{Installer.Length}} },
              { "name": "PitWallHUD-Setup-9.0.0.exe.sha256", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-9.0.0.exe.sha256", "size": 64 }
              {{(withSig ? """, { "name": "PitWallHUD-Setup-9.0.0.exe.sig", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-9.0.0.exe.sig", "size": 89 }""" : "")}}
            ]
          }
        ]
        """;

    private static string SignatureBy(byte[] privateKey) =>
        InstallerEd25519.Format(InstallerEd25519.Sign(New, SHA256.HashData(Installer), privateKey));

    private (UpdateService Service, AboutPageViewModel About, Server Server) Start(string? sig,
        Func<string, string>? hashOf = null)
    {
        var server = new Server(Releases(sig is not null), sig);
        // "Atualizar automaticamente" desligado, como no ambiente de teste: só o botão "Baixar e instalar" baixa.
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        settings.Update(s => s with { Updates = s.Updates with { Auto = false } });
        var client = new UpdateClient(new HttpClient(server), Feed, AppVersion.Parse("0.1.0"), [Pair.PublicKey]);
        return WpfHost.Run(() =>
        {
            var service = new UpdateService(settings, client, Updates, () => false, new AutoUpdatePolicy(false), _log, Unsigned,
                Starter, hashOf);
            var about = new AboutPageViewModel(settings, service, () => false, _log);
            return (service, about, server);
        });
    }

    /// <summary>Como na tela Sobre: "Verificar atualizações" e, com a versão disponível, "Baixar e instalar".</summary>
    private static async Task CheckThenDownload(UpdateService service)
    {
        await service.CheckAsync(manual: true);
        service.State.Should().Be(UpdateState.Available);
        await service.DownloadAsync();
    }

    private string[] FilesLeft() => Directory.Exists(Updates) ? Directory.GetFiles(Updates).Select(f => Path.GetFileName(f)).ToArray() : [];

    /// <summary>O que o Launch pediu para abrir. Nunca abre processo nenhum.</summary>
    private readonly List<System.Diagnostics.ProcessStartInfo> _started = new();

    private bool Starter(System.Diagnostics.ProcessStartInfo info)
    {
        // O instalador continua aberto pelo Launch, só para leitura: não dá para gravar nem apagar por cima agora.
        FluentActions.Invoking(() => File.Open(info.FileName, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            .Should().Throw<IOException>("o arquivo conferido fica preso até o instalador abrir");
        _started.Add(info);
        return true;
    }

    [Fact]
    public async Task Launch_opens_the_verified_installer_without_a_real_process()
    {
        var (service, _, _) = Start(SignatureBy(Pair.PrivateKey));
        await CheckThenDownload(service);

        WpfHost.Run(() => service.Launch(silent: false, relaunch: true, autostart: false)).Should().BeTrue();

        var info = _started.Should().ContainSingle().Subject;
        info.FileName.Should().Be(Path.Combine(Updates, "PitWallHUD-Setup-9.0.0.exe"));
        info.Arguments.Should().Be("/SILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1 /RELAUNCH=1");
        info.UseShellExecute.Should().BeTrue();
        File.Open(info.FileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
    }

    public static TheoryData<string> Tampered() => new() { "sig de outra chave", "instalador mudado", "sig apagado" };

    [Theory]
    [MemberData(nameof(Tampered))]
    public async Task Launch_refuses_an_installer_that_no_longer_verifies(string how)
    {
        var (service, _, _) = Start(SignatureBy(Pair.PrivateKey));
        await CheckThenDownload(service);
        var installer = Path.Combine(Updates, "PitWallHUD-Setup-9.0.0.exe");
        switch (how)
        {
            case "sig de outra chave":
                File.WriteAllText(installer + ".sig", SignatureBy(Ed25519.NewKeyPair().PrivateKey));
                break;
            case "instalador mudado":
                File.AppendAllText(installer, "!");
                break;
            default:
                File.Delete(installer + ".sig");
                break;
        }

        WpfHost.Run(() => service.Launch(silent: true, relaunch: false, autostart: false)).Should().BeFalse(how);

        _started.Should().BeEmpty("nenhum processo é pedido ({0})", how);
        FilesLeft().Should().NotContain(["PitWallHUD-Setup-9.0.0.exe", "PitWallHUD-Setup-9.0.0.exe.sig"]);
        _log.Lines.Should().Contain("Instalador baixado não confere mais; apagado");
        service.State.Should().NotBe(UpdateState.Ready);
    }

    [Fact]
    public async Task A_good_signature_makes_the_version_ready_with_the_sig_beside_it()
    {
        var (service, about, _) = Start(SignatureBy(Pair.PrivateKey));

        await CheckThenDownload(service);

        service.State.Should().Be(UpdateState.Ready);
        FilesLeft().Should().BeEquivalentTo("PitWallHUD-Setup-9.0.0.exe", "PitWallHUD-Setup-9.0.0.exe.sig", "pending.json");
        about.UpdateStatus.Should().Be(Loc.Instance.Format("About.Update.Ready", "9.0.0"));
        about.CanInstall.Should().BeTrue();
        about.IsRejected.Should().BeFalse();
        _log.Lines.Should().Contain("Versão 9.0.0 baixada e conferida");
    }

    [Fact]
    public async Task A_disk_error_after_the_download_fails_the_download_instead_of_staying_in_downloading()
    {
        // Uma pasta com o nome do pending.json: gravar nele dá UnauthorizedAccessException, como um disco que recusa.
        Directory.CreateDirectory(Path.Combine(Updates, "pending.json"));
        var (service, about, _) = Start(SignatureBy(Pair.PrivateKey));

        await CheckThenDownload(service);

        service.State.Should().Be(UpdateState.DownloadFailed, "sem ficar preso em \"Baixando\" (auditoria de 27/11, C5)");
        FilesLeft().Should().BeEmpty("o instalador e o .sig são apagados");
        _log.Lines.Should().Contain("Não deu para guardar a versão 9.0.0 baixada; o instalador foi apagado");
        about.CanInstall.Should().BeFalse();
        WpfHost.Run(() => service.Launch(silent: true, relaunch: false, autostart: false)).Should().BeFalse();
        _started.Should().BeEmpty();
    }

    public static TheoryData<string> HashErrors() => new() { "IOException", "UnauthorizedAccessException" };

    [Theory]
    [MemberData(nameof(HashErrors))]
    public async Task A_disk_error_while_hashing_the_installer_fails_the_download(string error)
    {
        // O mesmo catch do pending.json, na leitura do instalador para o SHA-256 (revisão da L.39).
        var (service, about, _) = Start(SignatureBy(Pair.PrivateKey), _ =>
        {
            if (error == "IOException")
                throw new IOException("disco");
            throw new UnauthorizedAccessException("sem acesso");
        });

        await CheckThenDownload(service);

        service.State.Should().Be(UpdateState.DownloadFailed, error);
        service.IsReady.Should().BeFalse();
        FilesLeft().Should().BeEmpty("o instalador e o .sig são apagados ({0})", error);
        _log.Lines.Should().Contain("Não deu para guardar a versão 9.0.0 baixada; o instalador foi apagado");
        about.CanDownload.Should().BeTrue("o \"Baixar e instalar\" volta para tentar de novo");
        WpfHost.Run(() => service.Launch(silent: true, relaunch: false, autostart: false)).Should().BeFalse();
        _started.Should().BeEmpty();
    }

    public static TheoryData<string, string?> Refused() => new()
    {
        { "sem .sig", null },
        { "assinada por outra chave", SignatureBy(Ed25519.NewKeyPair().PrivateKey) },
        { ".sig que não é assinatura", "lixo" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Without_a_good_signature_nothing_is_kept_and_the_page_link_shows(string why, string? sig)
    {
        var (service, about, server) = Start(sig);

        await CheckThenDownload(service);

        service.State.Should().Be(UpdateState.Rejected, why);
        FilesLeft().Should().BeEmpty("o que foi baixado é apagado ({0})", why);
        _log.Lines.Should().ContainSingle(l => l.StartsWith("Instalador da versão 9.0.0 recusado:", StringComparison.Ordinal));
        about.UpdateStatus.Should().Be(Loc.Instance.Format("About.Update.Rejected", "9.0.0"));
        about.UpdateDetail.Should().Be(Loc.Instance["About.Update.RejectedDetail"]);
        about.IsRejected.Should().BeTrue("o botão 'Abrir a página de download'");
        about.CanDownload.Should().BeFalse("sem cair no SHA-256 sozinho: não há outra tentativa pelo botão");
        about.CanInstall.Should().BeFalse();

        // A mesma versão não é baixada de novo nesta sessão, nem pela procura nem pelo botão.
        var downloads = server.InstallerRequests;
        await service.CheckAsync(manual: true);
        await service.DownloadAsync();
        server.InstallerRequests.Should().Be(downloads);
        service.State.Should().Be(UpdateState.Rejected);
    }

    [Fact]
    public async Task A_downloaded_installer_without_its_sig_is_not_installed_later()
    {
        var (service, _, _) = Start(SignatureBy(Pair.PrivateKey));
        await CheckThenDownload(service);
        File.Delete(Path.Combine(Updates, "PitWallHUD-Setup-9.0.0.exe.sig"));

        // Abrir o app de novo: sem o .sig, o download antigo é descartado em vez de ficar pronto para instalar.
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        var client = new UpdateClient(new HttpClient(new Server(Releases(true), null)), Feed, AppVersion.Parse("0.1.0"), [Pair.PublicKey]);
        var reopened = WpfHost.Run(() => new UpdateService(settings, client, Updates, () => false, new AutoUpdatePolicy(false), _log, Unsigned,
            Starter));

        reopened.State.Should().NotBe(UpdateState.Ready);
        FilesLeft().Should().BeEmpty();
    }

    private sealed class Server(string releases, string? sig) : HttpMessageHandler
    {
        public int InstallerRequests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            HttpResponseMessage response;
            if (request.RequestUri == Feed)
                response = Text(releases, "application/json");
            else if (path.EndsWith(".sha256", StringComparison.Ordinal))
                response = Text(Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant() + "  PitWallHUD-Setup-9.0.0.exe\n", "text/plain");
            else if (path.EndsWith(".sig", StringComparison.Ordinal))
                response = sig is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : Text(sig, "text/plain");
            else if (path.EndsWith(".exe", StringComparison.Ordinal))
            {
                InstallerRequests++;
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Installer) };
            }
            else
                response = new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }

        private static HttpResponseMessage Text(string body, string type) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, type) };
    }

    private sealed class LogLines : ILogger
    {
        public List<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }
}
