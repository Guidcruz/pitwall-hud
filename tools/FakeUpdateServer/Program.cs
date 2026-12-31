using System.Security.Cryptography;
using PitWall.Online;

// Servidor de releases falso para testar a atualização do app sem o GitHub (docs/01 › Distribuição e atualização), só em
// 127.0.0.1.
//   FakeUpdateServer --release 0.2.0 --installer setup.exe [--port 54329] [--prerelease] [--bad-hash]
//                    [--installer-key chave.key [--bad-sig]]
// Imita as releases do GitHub: rode o app com PITWALL_UPDATE_URL=http://127.0.0.1:54329/releases. "--bad-hash" publica
// um SHA-256 errado (o app tem de recusar o download). "--installer-key" assina o instalador (o .sig, decisão de
// 2026-11-24) com uma chave de TESTE do "InstallerTool installer-keygen", nunca a de produção; o app Debug só aceita a
// pública dela com PITWALL_UPDATE_KEY=<pública>. Sem "--installer-key", a release sai sem o .sig (o app tem de recusar);
// "--bad-sig" assina com outra chave, nova a cada execução (o app tem de recusar e apagar o download).

var release = Option("--release");
var installerFile = Option("--installer");
if (release is null || installerFile is null)
{
    Console.Error.WriteLine("Uso: FakeUpdateServer --release 0.2.0 --installer setup.exe [--port 54329] [--prerelease] " +
                            "[--bad-hash] [--installer-key chave.key [--bad-sig]]");
    return 1;
}
var installerKey = Option("--installer-key") is { } installerKeyFile ? Convert.FromBase64String(File.ReadAllText(installerKeyFile).Trim()) : null;
// Servidor de teste nunca assina com a chave de produção do instalador: um instalador falso assinado por ela passaria
// em qualquer app de verdade.
if (installerKey is not null && InstallerKeys.Production.Any(k => k.AsSpan().SequenceEqual(Ed25519.PublicKeyOf(installerKey))))
{
    Console.Error.WriteLine("Recusado: --installer-key é a chave de PRODUÇÃO do instalador. Use uma chave de teste (InstallerTool installer-keygen).");
    return 2;
}
if (installerKey is not null && args.Contains("--bad-sig"))
    installerKey = Ed25519.NewKeyPair().PrivateKey;
var port = int.Parse(Option("--port") ?? "54329");

var builder = WebApplication.CreateSlimBuilder();
builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
builder.Logging.ClearProviders();
var app = builder.Build();

var setupName = $"PitWallHUD-Setup-{release}.exe";
var baseUrl = $"http://127.0.0.1:{port}";
var assets = new List<object>
{
    new { name = setupName, browser_download_url = $"{baseUrl}/dl/{setupName}", size = new FileInfo(installerFile).Length },
    new { name = setupName + ".sha256", browser_download_url = $"{baseUrl}/dl/{setupName}.sha256", size = 64L },
};
if (installerKey is not null)
    assets.Add(new { name = setupName + InstallerEd25519.Extension, browser_download_url = $"{baseUrl}/dl/{setupName}{InstallerEd25519.Extension}", size = 89L });
Console.WriteLine(installerKey is null ? "Release sem .sig (sem --installer-key): o app tem de recusar"
    : args.Contains("--bad-sig") ? "Release com .sig de outra chave (--bad-sig): o app tem de recusar e apagar o download"
    : "Release com .sig da chave de teste (--installer-key)");

app.MapGet("/releases", () =>
{
    Console.WriteLine($"/releases → v{release}");
    return Results.Json(new[]
    {
        new
        {
            tag_name = "v" + release,
            name = release,
            body = "- Versão de teste do servidor falso",
            draft = false,
            prerelease = args.Contains("--prerelease"),
            html_url = $"{baseUrl}/releases/v{release}",
            assets,
        },
    });
});

app.MapGet("/dl/{name}", (string name) =>
{
    Console.WriteLine($"/dl/{name}");
    if (name == setupName)
        return Results.File(File.ReadAllBytes(installerFile), "application/octet-stream");
    if (name == setupName + ".sha256")
    {
        var hash = args.Contains("--bad-hash") ? new string('0', 64)
            : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(installerFile))).ToLowerInvariant();
        return Results.Text($"{hash}  {setupName}\n");
    }
    if (name == setupName + InstallerEd25519.Extension && installerKey is not null)
    {
        var signature = InstallerEd25519.Sign(AppVersion.Parse(release), SHA256.HashData(File.ReadAllBytes(installerFile)), installerKey);
        return Results.Text(InstallerEd25519.Format(signature));
    }
    return Results.NotFound();
});

Console.WriteLine($"Servidor de releases falso em {baseUrl}/releases (Ctrl+C para sair)");
app.Run();
return 0;

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
