using System.Net;
using System.Security.Cryptography;
using System.Text;
using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>
/// Atualizações pelas releases do GitHub: versão, canal, instalador conferido pelo SHA-256 e pela assinatura Ed25519 do
/// .sig (decisão de 2026-11-24), com uma chave de teste gerada na hora.
/// </summary>
public class UpdateClientTests : IDisposable
{
    private static readonly Uri Feed = new("https://api.github.test/repos/dono/pitwall-hud/releases");
    private static readonly AppVersion Current = AppVersion.Parse("0.1.0");
    private static readonly AppVersion New = AppVersion.Parse("0.2.0");
    private static readonly byte[] Installer = Encoding.UTF8.GetBytes("instalador de mentira");
    private static readonly string InstallerHash = Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant();
    private static readonly (byte[] PrivateKey, byte[] PublicKey) Pair = Ed25519.NewKeyPair();
    private static readonly IReadOnlyList<byte[]> Keys = [Pair.PublicKey];
    private static readonly string GoodSig = InstallerEd25519.Format(InstallerEd25519.Sign(New, SHA256.HashData(Installer), Pair.PrivateKey));
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pitwall-update-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("0.1.0", "0.1.1")]
    [InlineData("0.1.9", "0.2.0")]
    [InlineData("0.2.0-beta.1", "0.2.0")]
    [InlineData("0.2.0-beta.1", "0.2.0-beta.2")]
    [InlineData("0.2.0-beta.2", "0.2.0-beta.10")]
    [InlineData("0.2.0-alpha", "0.2.0-beta")]
    [InlineData("0.2.0-beta", "0.2.0-beta.1")]
    [InlineData("0.2.0-1", "0.2.0-beta")]
    [InlineData("v1.0", "1.0.1")]
    public void Versions_follow_semver_order(string lower, string higher)
    {
        var a = AppVersion.Parse(lower);
        var b = AppVersion.Parse(higher);
        (a < b).Should().BeTrue();
        (b > a).Should().BeTrue();
    }

    [Theory]
    [InlineData("v0.2.0", "0.2.0")]
    [InlineData("0.2.0+abc123", "0.2.0")]
    [InlineData("0.3.0-beta.1+abc", "0.3.0-beta.1")]
    [InlineData(" 1.2 ", "1.2.0")]
    public void Parses_tags_and_informational_versions(string text, string expected) =>
        AppVersion.Parse(text).ToString().Should().Be(expected);

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("1")]
    [InlineData("1.2.3.4")]
    [InlineData("1.2.x")]
    [InlineData("1.2.3-")]
    [InlineData("1.2.3-beta..1")]
    [InlineData("-1.2.3")]
    public void Rejects_what_is_not_a_version(string text) => AppVersion.TryParse(text, out _).Should().BeFalse();

    private static UpdateClient.Release Release(string tag, bool prerelease = false, bool draft = false, bool checksum = true,
        string scheme = "https", string? sigScheme = "https")
    {
        var name = UpdateClient.InstallerPrefix + tag.TrimStart('v') + ".exe";
        var assets = new List<UpdateClient.Asset>
        {
            new(name, $"{scheme}://github.test/dl/{tag}/{name}", 1234),
            new("PitWallHUD-portable.zip", $"https://github.test/dl/{tag}/portable.zip", 999),
        };
        if (checksum)
            assets.Add(new(name + ".sha256", $"https://github.test/dl/{tag}/{name}.sha256", 90));
        if (sigScheme is not null)
            assets.Add(new(name + ".sig", $"{sigScheme}://github.test/dl/{tag}/{name}.sig", 89));
        return new UpdateClient.Release(tag, "Novidades de " + tag, draft, prerelease, $"https://github.test/releases/{tag}", assets);
    }

    [Fact]
    public void Stable_channel_takes_the_highest_final_release()
    {
        var releases = new[] { Release("v0.3.0-beta.1", prerelease: true), Release("v0.2.0"), Release("v0.2.1"), Release("v0.1.0") };
        var update = UpdateClient.Pick(releases, Current, includePrerelease: false);
        update!.Version.ToString().Should().Be("0.2.1");
        update.Installer.AbsoluteUri.Should().EndWith("PitWallHUD-Setup-0.2.1.exe");
        update.Checksum.AbsoluteUri.Should().EndWith("PitWallHUD-Setup-0.2.1.exe.sha256");
        update.Signature!.AbsoluteUri.Should().EndWith("PitWallHUD-Setup-0.2.1.exe.sig");
        update.Notes.Should().Be("Novidades de v0.2.1");
        update.FileName.Should().Be("PitWallHUD-Setup-0.2.1.exe");
    }

    [Fact]
    public void Beta_channel_also_takes_prereleases()
    {
        var releases = new[] { Release("v0.2.1"), Release("v0.3.0-beta.1", prerelease: true) };
        UpdateClient.Pick(releases, Current, includePrerelease: true)!.Version.ToString().Should().Be("0.3.0-beta.1");
    }

    [Fact]
    public void A_beta_tag_not_marked_as_prerelease_still_stays_out_of_stable() =>
        UpdateClient.Pick([Release("v0.3.0-beta.1")], Current, includePrerelease: false).Should().BeNull();

    [Fact]
    public void Skips_drafts_old_versions_and_releases_without_a_verified_installer()
    {
        var releases = new[]
        {
            Release("v0.5.0", draft: true),
            Release("v0.4.0", checksum: false),
            Release("v0.3.0", scheme: "http"),
            Release("v0.1.0"),
            Release("nightly"),
        };
        UpdateClient.Pick(releases, Current, includePrerelease: true).Should().BeNull();
    }

    [Fact]
    public void A_release_without_a_usable_sig_still_shows_up_but_has_no_signature()
    {
        // A versão aparece para a tela dizer que foi recusada e dar o link da página (decisão de 2026-11-24); quem recusa
        // é o download.
        UpdateClient.Pick([Release("v0.2.0", sigScheme: null)], Current, false)!.Signature.Should().BeNull();
        UpdateClient.Pick([Release("v0.2.0", sigScheme: "http")], Current, false)!.Signature.Should().BeNull();
    }

    [Fact]
    public void Plain_http_only_from_this_pc()
    {
        // O servidor de teste (tools/FakeUpdateServer) roda em http://127.0.0.1.
        var local = new UpdateClient.Release("v0.2.0", "", false, false, "http://127.0.0.1:54329/releases/v0.2.0",
        [
            new("PitWallHUD-Setup-0.2.0.exe", "http://127.0.0.1:54329/dl/PitWallHUD-Setup-0.2.0.exe", 10),
            new("PitWallHUD-Setup-0.2.0.exe.sha256", "http://127.0.0.1:54329/dl/PitWallHUD-Setup-0.2.0.exe.sha256", 64),
        ]);
        UpdateClient.Pick([local], Current, includePrerelease: false).Should().NotBeNull();
    }

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Ok(string body, string type = "application/json") =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, type) };

    private const string GitHubReleases = """
        [
          {
            "tag_name": "v0.2.0", "name": "0.2.0", "body": "- Overlay novo", "draft": false, "prerelease": false,
            "html_url": "https://github.test/releases/v0.2.0",
            "assets": [
              { "name": "PitWallHUD-Setup-0.2.0.exe", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-0.2.0.exe", "size": 21 },
              { "name": "PitWallHUD-Setup-0.2.0.exe.sha256", "browser_download_url": "https://github.test/dl/PitWallHUD-Setup-0.2.0.exe.sha256", "size": 64 }
            ]
          }
        ]
        """;

    [Fact]
    public async Task Check_reads_the_github_api_with_a_user_agent()
    {
        var server = new Server(_ => Ok(GitHubReleases));
        var client = new UpdateClient(new HttpClient(server), Feed, Current, Keys);

        var (result, update) = await client.CheckAsync(includePrerelease: false);

        result.Should().Be(UpdateCheck.Available);
        update!.Version.ToString().Should().Be("0.2.0");
        update.Notes.Should().Be("- Overlay novo");
        server.Requests.Single().Headers.UserAgent.ToString().Should().Be("PitWallHUD/0.1.0");
        server.Requests.Single().RequestUri.Should().Be(Feed);
    }

    [Fact]
    public async Task Check_without_a_feed_or_internet_does_not_throw()
    {
        (await new UpdateClient(new HttpClient(), null, Current, Keys).CheckAsync(false)).Result.Should().Be(UpdateCheck.NotConfigured);
        var down = new Server(_ => throw new HttpRequestException("sem internet"));
        (await new UpdateClient(new HttpClient(down), Feed, Current, Keys).CheckAsync(false)).Result.Should().Be(UpdateCheck.Failed);
        var broken = new Server(_ => Ok("<html>rate limit</html>", "text/html"));
        (await new UpdateClient(new HttpClient(broken), Feed, Current, Keys).CheckAsync(false)).Result.Should().Be(UpdateCheck.Failed);
        var limited = new Server(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        (await new UpdateClient(new HttpClient(limited), Feed, Current, Keys).CheckAsync(false)).Result.Should().Be(UpdateCheck.Failed);
    }

    [Fact]
    public async Task Check_with_nothing_newer_is_up_to_date()
    {
        var client = new UpdateClient(new HttpClient(new Server(_ => Ok(GitHubReleases))), Feed, AppVersion.Parse("0.2.0"), Keys);
        (await client.CheckAsync(false)).Result.Should().Be(UpdateCheck.UpToDate);
    }

    private static UpdateInfo Update => UpdateFor(signed: true);

    private static UpdateInfo UpdateFor(bool signed) => new(New, "", new Uri("https://github.test/releases/v0.2.0"),
        new Uri("https://github.test/dl/PitWallHUD-Setup-0.2.0.exe"), Installer.Length,
        new Uri("https://github.test/dl/PitWallHUD-Setup-0.2.0.exe.sha256"),
        signed ? new Uri("https://github.test/dl/PitWallHUD-Setup-0.2.0.exe.sig") : null);

    /// <summary>O .sha256, o .sig (nulo: 404; texto vazio: 500) e o instalador.</summary>
    private static Server Files(string checksum, string? sig = null) => new(request =>
        request.RequestUri!.AbsolutePath.EndsWith(".sha256") ? Ok(checksum, "text/plain")
        : request.RequestUri.AbsolutePath.EndsWith(".sig")
            ? (sig ?? GoodSig) switch
            {
                "404" => new HttpResponseMessage(HttpStatusCode.NotFound),
                "500" => new HttpResponseMessage(HttpStatusCode.InternalServerError),
                var text => Ok(text, "text/plain"),
            }
        : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Installer) });

    private static string Checksum => $"{InstallerHash}  PitWallHUD-Setup-0.2.0.exe\n";

    private static int InstallerRequests(Server server) =>
        server.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith(".exe", StringComparison.Ordinal));

    [Fact]
    public async Task Download_keeps_the_installer_only_when_the_checksum_and_the_signature_match()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var progress = new List<double>();
        var client = new UpdateClient(new HttpClient(Files($"{InstallerHash.ToUpperInvariant()}  PitWallHUD-Setup-0.2.0.exe\n")), Feed, Current, Keys);

        var result = await client.DownloadAsync(Update, path, new SyncProgress(progress));

        result.Should().Be(DownloadResult.Ok);
        File.ReadAllBytes(path).Should().Equal(Installer);
        File.Exists(path + ".part").Should().BeFalse();
        File.ReadAllText(path + ".sig").Should().Be(GoodSig, "a assinatura fica ao lado, para conferir de novo antes de instalar");
        progress.Should().NotBeEmpty().And.EndWith(1.0);
        UpdateClient.HashOf(path).Should().Be(InstallerHash.ToUpperInvariant());
        Verifies(client, path, New).Should().BeTrue();
    }

    /// <summary>A conferência de antes de instalar, sem guardar o arquivo aberto.</summary>
    private static bool Verifies(UpdateClient client, string path, AppVersion version)
    {
        using var held = client.OpenVerifiedInstaller(path, version);
        return held is not null;
    }

    [Fact]
    public async Task Verify_before_installing_fails_for_another_version_a_changed_file_or_a_missing_sig()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var client = new UpdateClient(new HttpClient(Files(Checksum)), Feed, Current, Keys);
        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.Ok);

        Verifies(client, path, AppVersion.Parse("0.2.1")).Should().BeFalse();
        Verifies(new UpdateClient(new HttpClient(), Feed, Current, []), path, New).Should().BeFalse("sem chave, nada confere");
        File.AppendAllText(path, "!");
        Verifies(client, path, New).Should().BeFalse();
        File.Delete(path + ".sig");
        Verifies(client, path, New).Should().BeFalse();
    }

    [Fact]
    public async Task The_verified_installer_stays_open_read_only_and_must_match_the_saved_hash()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var client = new UpdateClient(new HttpClient(Files(Checksum)), Feed, Current, Keys);
        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.Ok);

        client.OpenVerifiedInstaller(path, New, new string('0', 64)).Should().BeNull("o hash guardado não bate");
        client.OpenVerifiedInstaller(path, New, "não é hash").Should().BeNull();
        using (var held = client.OpenVerifiedInstaller(path, New, InstallerHash.ToUpperInvariant()))
        {
            held.Should().NotBeNull();
            held!.Position.Should().Be(0);
            FluentActions.Invoking(() => File.Delete(path)).Should().Throw<IOException>("ninguém troca o arquivo enquanto ele está aberto");
            FluentActions.Invoking(() => File.OpenWrite(path).Dispose()).Should().Throw<IOException>();
            File.ReadAllBytes(path).Should().Equal(Installer, "ler continua valendo");
        }
        File.Delete(path);
    }

    [Fact]
    public async Task Download_without_a_sig_asset_is_refused_before_downloading()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var server = Files(Checksum);
        var client = new UpdateClient(new HttpClient(server), Feed, Current, Keys);

        (await client.DownloadAsync(UpdateFor(signed: false), path)).Should().Be(DownloadResult.Unsigned);

        InstallerRequests(server).Should().Be(0);
        Directory.Exists(_folder).Should().BeFalse("nada foi gravado");
    }

    [Theory]
    [InlineData("404", DownloadResult.Unsigned)]
    [InlineData("", DownloadResult.Unsigned)]
    [InlineData("500", DownloadResult.Failed)]
    [InlineData("isto não é uma assinatura", DownloadResult.BadSignature)]
    [InlineData("AAAA", DownloadResult.BadSignature)]
    public async Task A_sig_that_cannot_be_read_stops_before_the_installer(string sig, DownloadResult expected)
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var server = Files(Checksum, sig);
        var client = new UpdateClient(new HttpClient(server), Feed, Current, Keys);

        (await client.DownloadAsync(Update, path)).Should().Be(expected);

        InstallerRequests(server).Should().Be(0);
        File.Exists(path).Should().BeFalse();
    }

    public static TheoryData<string, string> WrongSignatures()
    {
        var hash = SHA256.HashData(Installer);
        var other = Ed25519.NewKeyPair().PrivateKey;
        return new()
        {
            { "outra chave", InstallerEd25519.Format(InstallerEd25519.Sign(New, hash, other)) },
            // Um instalador velho assinado de verdade servido como se fosse da versão nova.
            { "outra versão", InstallerEd25519.Format(InstallerEd25519.Sign(AppVersion.Parse("0.1.9"), hash, Pair.PrivateKey)) },
            { "outro arquivo", InstallerEd25519.Format(InstallerEd25519.Sign(New, SHA256.HashData([1, 2, 3]), Pair.PrivateKey)) },
        };
    }

    [Theory]
    [MemberData(nameof(WrongSignatures))]
    public async Task A_signature_that_does_not_match_deletes_the_download(string why, string sig)
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var server = Files(Checksum, sig);
        var client = new UpdateClient(new HttpClient(server), Feed, Current, Keys);

        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.BadSignature, why);

        InstallerRequests(server).Should().Be(1, "a conferência é depois de baixar");
        File.Exists(path).Should().BeFalse();
        File.Exists(path + ".part").Should().BeFalse();
        File.Exists(path + ".sig").Should().BeFalse();
    }

    [Fact]
    public async Task Without_any_installer_key_every_download_is_refused()
    {
        // A chave de produção ainda no marcador (InstallerKeys.Production vazia): nada se instala.
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var client = new UpdateClient(new HttpClient(Files(Checksum)), Feed, Current, []);

        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.BadSignature);

        File.Exists(path).Should().BeFalse();
    }

    [Fact]
    public async Task Download_with_a_wrong_checksum_leaves_nothing_behind()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var client = new UpdateClient(new HttpClient(Files(new string('0', 64))), Feed, Current, Keys);

        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.ChecksumMismatch);

        File.Exists(path).Should().BeFalse();
        File.Exists(path + ".part").Should().BeFalse();
    }

    [Fact]
    public async Task Download_without_a_readable_checksum_fails_before_downloading()
    {
        var path = Path.Combine(_folder, "PitWallHUD-Setup-0.2.0.exe");
        var server = Files("Not Found");
        var client = new UpdateClient(new HttpClient(server), Feed, Current, Keys);

        (await client.DownloadAsync(Update, path)).Should().Be(DownloadResult.Failed);

        server.Requests.Should().ContainSingle();
        File.Exists(path).Should().BeFalse();
    }

    [Theory]
    [InlineData("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", true)]
    [InlineData("E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855 *setup.exe", true)]
    [InlineData("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b85", false)]
    [InlineData("z3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", false)]
    [InlineData("", false)]
    public void Reads_checksum_files(string text, bool valid) => (UpdateClient.ParseChecksum(text) is not null).Should().Be(valid);

    /// <summary>O Progress&lt;T&gt; normal chama no pool de threads; aqui precisa ser na hora.</summary>
    private sealed class SyncProgress(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }
}
