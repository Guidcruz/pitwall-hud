using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.Logging;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;

namespace PitWall.App.Tests;

/// <summary>
/// "Atualizar automaticamente" só age na pasta de dados padrão (AutoUpdatePolicy). Com PITWALL_DATA_DIR, o app de teste
/// acha a versão nova, mas não a baixa sozinho, e o log diz por quê (auditoria geral de 2026-11-23, C4). Sem rede: um
/// servidor de mentira responde a lista de releases e recusa os downloads.
/// </summary>
[Collection("Loc")]
public class UpdateServiceAutoTests : IDisposable
{
    private static readonly Uri Feed = new("https://api.github.test/repos/dono/pitwall-hud/releases");
    private const string Releases = """
        [
          {
            "tag_name": "v9.0.0", "body": "- Novo", "draft": false, "prerelease": false,
            "html_url": "https://github.test/releases/v9.0.0",
            "assets": [
              { "name": "PitWallHUD-Setup-9.0.0.exe", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-9.0.0.exe", "size": 21 },
              { "name": "PitWallHUD-Setup-9.0.0.exe.sha256", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-9.0.0.exe.sha256", "size": 64 }
            ]
          }
        ]
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-apptests-" + Guid.NewGuid().ToString("N"));
    private readonly Server _server = new();
    private readonly LogLines _log = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private UpdateService Service(bool defaultDataFolder, UpdateChannel channel = UpdateChannel.Stable)
    {
        // "Atualizar automaticamente" ligado, como no padrão (docs/03 §6).
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        settings.Settings.Updates.Auto.Should().BeTrue();
        settings.Update(s => s with { Updates = s.Updates with { Channel = channel } });
        var client = new UpdateClient(new HttpClient(_server), Feed, AppVersion.Parse("0.1.0"), []);
        // O relógio (DispatcherTimer) nasce na thread da interface; a procura roda aqui e nunca o liga.
        return WpfHost.Run(() => new UpdateService(settings, client, Path.Combine(_root, "cache", "updates"), () => false,
            new AutoUpdatePolicy(defaultDataFolder), _log));
    }

    [Fact]
    public async Task In_a_test_data_folder_the_new_version_is_found_but_not_downloaded()
    {
        var service = Service(defaultDataFolder: false);

        await service.CheckAsync(manual: false);

        service.AutoOn.Should().BeFalse();
        service.State.Should().Be(UpdateState.Available, "a procura continua: é o 'Verificar atualizações' do Sobre");
        _server.Requests.Should().Equal([Feed], "nada de baixar o instalador nem o .sha256 sozinho");
        _log.Lines.Should().ContainSingle(l => l.StartsWith("Atualização automática desligada:", StringComparison.Ordinal)
                                               && l.Contains("PITWALL_DATA_DIR"));
    }

    [Fact]
    public async Task In_the_default_data_folder_it_downloads_on_its_own()
    {
        var service = Service(defaultDataFolder: true);

        await service.CheckAsync(manual: false);

        service.AutoOn.Should().BeTrue();
        _server.Requests.Should().HaveCountGreaterThan(1, "com a opção ligada, o download começa sozinho");
        service.State.Should().Be(UpdateState.DownloadFailed, "o servidor de mentira recusa o download");
        _log.Lines.Should().NotContain(l => l.StartsWith("Atualização automática desligada", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(UpdateChannel.Stable, UpdateState.UpToDate)]
    [InlineData(UpdateChannel.Beta, UpdateState.Available)]
    public async Task The_beta_channel_works_without_a_license(UpdateChannel channel, UpdateState expected)
    {
        // GR-020 (decisão 10): o canal Beta é de todos. Antes, sem a licença de apoiador, o Beta procurava só as estáveis
        // e a pré-versão nunca aparecia.
        _server.Body = Releases.Replace("\"v9.0.0\"", "\"v9.0.0-beta.1\"").Replace("\"prerelease\": false", "\"prerelease\": true");
        var service = Service(defaultDataFolder: false, channel);

        await service.CheckAsync(manual: true);

        service.State.Should().Be(expected);
    }

    private sealed class Server : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = new();

        /// <summary>A lista de releases que o servidor responde (a estável, se o teste não trocar).</summary>
        public string Body { get; set; } = Releases;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(request.RequestUri == Feed
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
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
