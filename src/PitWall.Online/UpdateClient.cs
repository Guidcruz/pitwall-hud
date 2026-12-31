using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace PitWall.Online;

/// <summary>
/// Uma versão nova: o instalador, o arquivo com o SHA-256 dele e a assinatura Ed25519 (<see cref="InstallerEd25519"/>),
/// todos anexos da release. Sem o <c>.sig</c>, <paramref name="Signature"/> é nulo: a versão aparece, mas o download é
/// recusado (<see cref="DownloadResult.Unsigned"/>), para o aviso com o link da página.
/// </summary>
public sealed record UpdateInfo(AppVersion Version, string Notes, Uri Page, Uri Installer, long Size, Uri Checksum, Uri? Signature)
{
    /// <summary>Nome do instalador no disco (<c>PitWallHUD-Setup-0.2.0.exe</c>).</summary>
    public string FileName => UpdateClient.InstallerPrefix + Version + ".exe";
}

public enum UpdateCheck
{
    UpToDate,
    Available,

    /// <summary>O endereço das releases ainda não existe nesta versão.</summary>
    NotConfigured,

    /// <summary>Sem internet ou resposta inesperada.</summary>
    Failed,
}

public enum DownloadResult
{
    Ok,

    /// <summary>O arquivo baixado não bate com o SHA-256 publicado (foi apagado).</summary>
    ChecksumMismatch,

    /// <summary>A release não tem o <c>.sig</c> do instalador: nada foi baixado.</summary>
    Unsigned,

    /// <summary>O <c>.sig</c> não confere com a chave do app (ou não é uma assinatura): o que foi baixado foi apagado.</summary>
    BadSignature,
    Failed,
}

/// <summary>
/// Atualizações pelas releases do GitHub (docs/01 › Distribuição e atualização). Lê
/// <c>GET /repos/{dono}/{repo}/releases</c> e escolhe a maior versão com instalador e SHA-256 anexos; o canal Estável
/// ignora as pré-versões (beta). O download exige também o <c>.sig</c> com a assinatura Ed25519 do instalador
/// (<see cref="InstallerEd25519"/>), conferida com as <paramref name="installerKeys"/>. Só o pedido sai do PC: nenhum
/// dado do usuário vai junto.
/// </summary>
public sealed class UpdateClient
{
    public const string InstallerPrefix = "PitWallHUD-Setup-";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly HttpClient _http;
    private readonly Uri? _feed;
    private readonly IReadOnlyList<byte[]> _installerKeys;
    private readonly string _userAgent;

    /// <param name="installerKeys">As públicas do instalador (<see cref="InstallerKeys.ForThisBuild"/> no app).</param>
    public UpdateClient(HttpClient http, Uri? feed, AppVersion current, IReadOnlyList<byte[]> installerKeys)
    {
        _http = http;
        _feed = feed;
        _installerKeys = installerKeys;
        Current = current;
        // A API do GitHub recusa pedidos sem User-Agent.
        _userAgent = "PitWallHUD/" + current;
    }

    public AppVersion Current { get; }

    public bool IsConfigured => _feed is not null;

    public async Task<(UpdateCheck Result, UpdateInfo? Update)> CheckAsync(bool includePrerelease, CancellationToken ct = default)
    {
        if (_feed is null)
            return (UpdateCheck.NotConfigured, null);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _feed);
            request.Headers.UserAgent.ParseAdd(_userAgent);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return (UpdateCheck.Failed, null);
            var releases = await response.Content.ReadFromJsonAsync<List<Release>>(Json, ct).ConfigureAwait(false) ?? [];
            var update = Pick(releases, Current, includePrerelease);
            return update is null ? (UpdateCheck.UpToDate, null) : (UpdateCheck.Available, update);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return (UpdateCheck.Failed, null);
        }
    }

    /// <summary>A maior versão acima da atual com instalador e SHA-256; rascunhos nunca, betas só se pedido.</summary>
    public static UpdateInfo? Pick(IEnumerable<Release> releases, AppVersion current, bool includePrerelease)
    {
        UpdateInfo? best = null;
        foreach (var release in releases)
        {
            if (release.Draft || (release.Prerelease && !includePrerelease)
                || !AppVersion.TryParse(release.TagName, out var version) || version <= current
                || (version.IsPrerelease && !includePrerelease) || (best is not null && version <= best.Version))
                continue;
            var assets = release.Assets ?? [];
            var installer = assets.FirstOrDefault(a =>
                a.Name.StartsWith(InstallerPrefix, StringComparison.OrdinalIgnoreCase)
                && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            var checksum = installer is null ? null
                : assets.FirstOrDefault(a => a.Name.Equals(installer.Name + ".sha256", StringComparison.OrdinalIgnoreCase));
            if (installer is null || checksum is null
                || !Uri.TryCreate(installer.BrowserDownloadUrl, UriKind.Absolute, out var installerUrl) || !SecureUrl.IsSecure(installerUrl)
                || !Uri.TryCreate(checksum.BrowserDownloadUrl, UriKind.Absolute, out var checksumUrl) || !SecureUrl.IsSecure(checksumUrl)
                || !Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var page))
                continue;
            // Sem o .sig (ou com um endereço que não serve), a versão continua aparecendo: o download é que é recusado,
            // e a tela mostra o aviso com o link da página (decisão de 2026-11-24).
            var sig = assets.FirstOrDefault(a => a.Name.Equals(installer.Name + InstallerEd25519.Extension, StringComparison.OrdinalIgnoreCase));
            var signatureUrl = sig is not null && Uri.TryCreate(sig.BrowserDownloadUrl, UriKind.Absolute, out var s) && SecureUrl.IsSecure(s) ? s : null;
            best = new UpdateInfo(version, release.Body ?? "", page, installerUrl, installer.Size, checksumUrl, signatureUrl);
        }
        return best;
    }

    /// <summary>
    /// Baixa o instalador para <paramref name="path"/> e confere o SHA-256 publicado e a assinatura Ed25519 do
    /// <c>.sig</c>. Sem o <c>.sig</c>, ou com um que não é assinatura, recusa antes de baixar; com uma assinatura que não
    /// confere, apaga o que baixou. Grava num ".part" e só renomeia se tudo bater, então o arquivo final é sempre um
    /// instalador conferido; a assinatura fica ao lado (<c>path + ".sig"</c>) para a conferência de novo antes de
    /// instalar (<see cref="OpenVerifiedInstaller"/>).
    /// </summary>
    public async Task<DownloadResult> DownloadAsync(UpdateInfo update, string path, IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var partial = path + ".part";
        var sigPath = path + InstallerEd25519.Extension;
        try
        {
            var expected = ParseChecksum(await GetStringAsync(update.Checksum, ct).ConfigureAwait(false));
            if (expected is null)
                return DownloadResult.Failed;
            if (update.Signature is null)
                return DownloadResult.Unsigned;
            var (sigFound, sigText) = await GetTextAsync(update.Signature, ct).ConfigureAwait(false);
            if (sigFound is null)
                return DownloadResult.Failed;
            if (sigFound == false || string.IsNullOrWhiteSpace(sigText))
                return DownloadResult.Unsigned;
            var signature = InstallerEd25519.Parse(sigText);
            if (signature is null)
                return DownloadResult.BadSignature;

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using var request = new HttpRequestMessage(HttpMethod.Get, update.Installer);
            request.Headers.UserAgent.ParseAdd(_userAgent);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return DownloadResult.Failed;
            var total = response.Content.Headers.ContentLength ?? update.Size;

            byte[] hash;
            await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var target = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    sha.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    done += read;
                    if (total > 0)
                        progress?.Report(Math.Min(1, (double)done / total));
                }
                hash = sha.GetHashAndReset();
            }

            if (!CryptographicOperations.FixedTimeEquals(hash, expected))
            {
                File.Delete(partial);
                return DownloadResult.ChecksumMismatch;
            }
            if (!InstallerEd25519.Verify(update.Version, hash, signature, _installerKeys))
            {
                File.Delete(partial);
                return DownloadResult.BadSignature;
            }
            await File.WriteAllTextAsync(sigPath, InstallerEd25519.Format(signature), ct).ConfigureAwait(false);
            File.Move(partial, path, overwrite: true);
            return DownloadResult.Ok;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(partial);
            if (!File.Exists(path))
                TryDelete(sigPath);
            return DownloadResult.Failed;
        }
    }

    /// <summary>
    /// Confere de novo, antes de instalar, um instalador já baixado: a assinatura do <c>.sig</c> ao lado dele, para a
    /// versão dada, com as chaves deste cliente (sem o <c>.sig</c>, nulo). Lê o instalador uma vez só e devolve o arquivo
    /// aberto (só leitura, com leitura compartilhada: ninguém o troca, grava ou apaga enquanto ele estiver aberto), para
    /// quem chama mantê-lo assim até abrir o instalador. Com <paramref name="expectedSha256"/>, o mesmo hash tem de bater
    /// também com ele. Nulo se algo não confere; quem chama fecha o arquivo.
    /// </summary>
    public FileStream? OpenVerifiedInstaller(string path, AppVersion version, string? expectedSha256 = null)
    {
        FileStream? stream = null;
        try
        {
            var signature = InstallerEd25519.Parse(File.ReadAllText(path + InstallerEd25519.Extension));
            if (signature is null)
                return null;
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = SHA256.HashData(stream);
            var expected = expectedSha256 is null ? null : ParseChecksum(expectedSha256);
            if ((expectedSha256 is not null && (expected is null || !CryptographicOperations.FixedTimeEquals(hash, expected)))
                || !InstallerEd25519.Verify(version, hash, signature, _installerKeys))
            {
                stream.Dispose();
                return null;
            }
            stream.Position = 0;
            var verified = stream;
            stream = null;
            return verified;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stream?.Dispose();
            return null;
        }
    }

    /// <summary>SHA-256 de um arquivo no disco, em hexadecimal.</summary>
    public static string HashOf(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>O formato do <c>sha256sum</c> e do Get-FileHash: 64 dígitos hexadecimais no começo, o resto é ignorado.</summary>
    public static byte[]? ParseChecksum(string? text)
    {
        var hex = text?.Trim();
        if (hex is null || hex.Length < 64)
            return null;
        hex = hex[..64];
        try
        {
            return hex.All(Uri.IsHexDigit) ? Convert.FromHexString(hex) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private async Task<string> GetStringAsync(Uri uri, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(_userAgent);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false) : "";
    }

    /// <summary>Verdadeiro e o texto; falso no 404 (o anexo não existe); nulo em outra resposta de erro.</summary>
    private async Task<(bool? Found, string Text)> GetTextAsync(Uri uri, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(_userAgent);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return (false, "");
        return response.IsSuccessStatusCode ? (true, await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false)) : (null, "");
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>O que interessa de uma release da API do GitHub.</summary>
    public sealed record Release(string TagName, string? Body, bool Draft, bool Prerelease, string HtmlUrl, IReadOnlyList<Asset>? Assets);

    public sealed record Asset(string Name, string BrowserDownloadUrl, long Size);
}
