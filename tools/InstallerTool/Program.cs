using System.Security.Cryptography;
using System.Text;
using PitWall.Online;

// Ferramenta da assinatura do instalador (docs/01 › Distribuição e atualização; decisão de 2026-11-24): gera o par de
// chaves e assina e confere o instalador no build/publish.ps1.
//   InstallerTool installer-keygen --out arquivo.key         par Ed25519 do instalador: privada no arquivo, pública na tela
//   InstallerTool installer-check --private arquivo.key      a privada é o par da pública embutida no app?
//   InstallerTool installer-sign --private arquivo.key --file instalador --version 0.2.0
//                                                           grava instalador.sig
//   InstallerTool installer-verify --file instalador --version 0.2.0 [--public base64]
// Nenhum comando imprime, copia ou registra uma chave privada: só o caminho dela entra e sai.

Console.OutputEncoding = Encoding.UTF8;

return args.FirstOrDefault() switch
{
    "installer-keygen" when Option(args, "--out") is { } keyFile => InstallerKeyGen(keyFile),
    "installer-check" when Option(args, "--private") is { } keyFile => InstallerCheck(keyFile),
    "installer-sign" when Option(args, "--private") is { } keyFile && Option(args, "--file") is { } file
                          && Option(args, "--version") is { } version => InstallerSign(keyFile, file, version),
    "installer-verify" when Option(args, "--file") is { } file && Option(args, "--version") is { } version =>
        InstallerVerify(file, version, Option(args, "--public")),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        PitWall HUD · InstallerTool
          installer-keygen --out arquivo.key                     gera o par do instalador: privada no arquivo, pública na tela
                                                                 (recusa um arquivo no OneDrive ou dentro de um repositório git)
          installer-check --private arquivo.key                  confere que a privada é o par da pública embutida no app
          installer-sign --private arquivo.key --file instalador --version 0.2.0
                                                                 assina o instalador (grava instalador.sig)
          installer-verify --file instalador --version 0.2.0 [--public base64]
                                                                 confere o instalador.sig com a chave do app (ou com a dada)
        """);
    return 1;
}

static string? Option(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static int InstallerKeyGen(string file)
{
    var full = Path.GetFullPath(file);
    if (UnsafeKeyPlace(full) is { } why)
    {
        Console.Error.WriteLine($"Recusado: {full} fica {why}. Use uma pasta local fora do OneDrive e de qualquer repositório, " +
                                @"por exemplo %LOCALAPPDATA%\PitWallHUD-release\installer-private.key.");
        return 2;
    }
    if (File.Exists(full))
    {
        Console.Error.WriteLine($"Já existe {full}; não sobrescrevo uma chave privada.");
        return 2;
    }
    var (privateKey, publicKey) = Ed25519.NewKeyPair();
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    File.WriteAllText(full, Convert.ToBase64String(privateKey));
    Console.WriteLine($"Chave privada do instalador: {full} (não copie, não envie, não ponha no repositório nem no OneDrive)");
    Console.WriteLine($"Chave pública do instalador: {Convert.ToBase64String(publicKey)}");
    return 0;
}

static int InstallerCheck(string keyFile)
{
    if (ReadInstallerKey(keyFile) is not { } privateKey)
        return 2;
    if (InstallerKeys.IsPending)
    {
        Console.Error.WriteLine("A chave pública do instalador no app ainda é o marcador (InstallerKeys.Pending): cole a pública " +
                                "do installer-keygen em src/PitWall.Online/InstallerKeys.cs antes de publicar.");
        return 4;
    }
    var publicKey = Ed25519.PublicKeyOf(privateKey);
    if (!InstallerKeys.Production.Any(k => k.AsSpan().SequenceEqual(publicKey)))
    {
        Console.Error.WriteLine("A chave privada dada não é o par da pública embutida no app (InstallerKeys.Production).");
        return 5;
    }
    Console.WriteLine("Chave do instalador confere com a pública embutida no app.");
    return 0;
}

static int InstallerSign(string keyFile, string file, string versionText)
{
    if (!AppVersion.TryParse(versionText, out var version))
    {
        Console.Error.WriteLine($"Versão inválida: {versionText}");
        return 2;
    }
    if (ReadInstallerKey(keyFile) is not { } privateKey)
        return 2;
    if (!File.Exists(file))
    {
        Console.Error.WriteLine($"Instalador não encontrado: {file}");
        return 2;
    }
    var signature = InstallerEd25519.Sign(version, Sha256Of(file), privateKey);
    var sig = file + InstallerEd25519.Extension;
    File.WriteAllText(sig, InstallerEd25519.Format(signature), new UTF8Encoding(false));
    Console.WriteLine($"Assinatura: {Path.GetFullPath(sig)} (versão {version}; chave pública {Convert.ToBase64String(Ed25519.PublicKeyOf(privateKey))})");
    return 0;
}

static int InstallerVerify(string file, string versionText, string? publicKey)
{
    if (!AppVersion.TryParse(versionText, out var version))
    {
        Console.Error.WriteLine($"Versão inválida: {versionText}");
        return 2;
    }
    var sig = file + InstallerEd25519.Extension;
    if (!File.Exists(file) || !File.Exists(sig))
    {
        Console.Error.WriteLine($"Falta o instalador ou o {InstallerEd25519.Extension}: {file}");
        return 2;
    }
    // Sem --public: as chaves deste build (o publish.ps1 usa o build Release, que só tem a de produção).
    IReadOnlyList<byte[]> keys = publicKey is null ? InstallerKeys.ForThisBuild
        : InstallerKeys.ParseKey(publicKey) is { } given ? [given] : [];
    var signature = InstallerEd25519.Parse(File.ReadAllText(sig));
    var ok = signature is not null && InstallerEd25519.Verify(version, Sha256Of(file), signature, keys);
    Console.WriteLine($"Resultado: {(ok ? "Valid" : "BadSignature")}{(keys.Count == 0 ? " (nenhuma chave pública: a do app ainda é o marcador?)" : "")}");
    return ok ? 0 : 3;
}

static byte[] Sha256Of(string file)
{
    using var stream = File.OpenRead(file);
    return SHA256.HashData(stream);
}

// A chave do instalador: o mesmo lugar seguro do installer-keygen (fora do OneDrive e de repositórios), depois a leitura.
static byte[]? ReadInstallerKey(string keyFile)
{
    var full = Path.GetFullPath(keyFile);
    if (UnsafeKeyPlace(full) is { } why)
    {
        Console.Error.WriteLine($"Recusado: a chave do instalador {full} fica {why}. Mova-a para uma pasta local fora do OneDrive " +
                                "e de qualquer repositório.");
        return null;
    }
    return ReadPrivateKey(full);
}

// Só o tamanho é conferido e dito: o conteúdo da chave nunca vai para a tela.
static byte[]? ReadPrivateKey(string keyFile)
{
    if (!File.Exists(keyFile))
    {
        Console.Error.WriteLine($"Chave privada não encontrada: {keyFile}");
        return null;
    }
    try
    {
        var key = Convert.FromBase64String(File.ReadAllText(keyFile).Trim());
        if (key.Length == Ed25519.KeySize)
            return key;
    }
    catch (FormatException)
    {
    }
    Console.Error.WriteLine($"O arquivo {keyFile} não é uma chave privada Ed25519 (base64 de {Ed25519.KeySize} bytes).");
    return null;
}

// Nulo se o lugar serve para a chave privada do instalador; senão, o motivo.
static string? UnsafeKeyPlace(string full)
{
    var oneDrives = new[] { Environment.GetEnvironmentVariable("OneDrive"), Environment.GetEnvironmentVariable("OneDriveConsumer"),
        Environment.GetEnvironmentVariable("OneDriveCommercial") };
    foreach (var root in oneDrives.Where(r => !string.IsNullOrWhiteSpace(r)))
    {
        if (full.StartsWith(Path.GetFullPath(root!).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            return "dentro do OneDrive";
    }
    if (full.Contains(@"\OneDrive", StringComparison.OrdinalIgnoreCase))
        return "dentro do OneDrive";
    for (var dir = new DirectoryInfo(Path.GetDirectoryName(full)!); dir is not null; dir = dir.Parent)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, ".git")) || File.Exists(Path.Combine(dir.FullName, ".git")))
            return $"dentro de um repositório git ({dir.FullName})";
    }
    return null;
}
