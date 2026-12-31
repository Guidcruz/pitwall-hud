using System.Text;

namespace PitWall.Online;

/// <summary>
/// Assinatura Ed25519 do instalador (docs/01 › Distribuição e atualização; decisão de 2026-11-24). O
/// <c>build/publish.ps1</c> grava <c>&lt;instalador&gt;.sig</c> ao lado do <c>.sha256</c>, e o app só instala uma versão
/// cujo instalador confere com uma das <see cref="InstallerKeys"/>. A assinatura é sobre uma mensagem curta com a versão
/// e o SHA-256 do arquivo, e não sobre o arquivo inteiro: o Ed25519 lê a mensagem duas vezes, e assinar os ~65 MB
/// pediria o instalador inteiro na memória. A versão na mensagem impede servir um instalador velho, assinado de verdade,
/// como se fosse de uma versão nova. O <c>.sig</c> é a assinatura (64 bytes) em base64, numa linha.
/// </summary>
public static class InstallerEd25519
{
    public const string Extension = ".sig";

    /// <summary>Primeira linha da mensagem: separa esta assinatura de qualquer outra feita com a mesma chave.</summary>
    public const string Domain = "pitwall-installer-v1";

    /// <summary>
    /// <c>pitwall-installer-v1\n&lt;versão&gt;\n&lt;sha-256 em hexa minúsculo&gt;</c>, em UTF-8, sem quebra no fim. A versão
    /// sai do <see cref="AppVersion"/> (sem o "v" da tag).
    /// </summary>
    public static byte[] Message(AppVersion version, byte[] sha256)
    {
        if (sha256.Length != 32)
            throw new ArgumentException("O SHA-256 tem 32 bytes.", nameof(sha256));
        return Encoding.UTF8.GetBytes($"{Domain}\n{version}\n{Convert.ToHexString(sha256).ToLowerInvariant()}");
    }

    /// <summary>Assina (o <c>InstallerTool installer-sign</c>, chamado pelo <c>publish.ps1</c>, e os testes).</summary>
    public static byte[] Sign(AppVersion version, byte[] sha256, byte[] privateKey) =>
        Ed25519.Sign(Message(version, sha256), privateKey);

    /// <summary>O texto do arquivo <c>.sig</c>.</summary>
    public static string Format(byte[] signature) => Convert.ToBase64String(signature) + "\n";

    /// <summary>A assinatura de um <c>.sig</c> (base64 de 64 bytes, espaços em volta ignorados), ou nulo.</summary>
    public static byte[]? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        try
        {
            var signature = Convert.FromBase64String(text.Trim());
            return signature.Length == Ed25519.SignatureSize ? signature : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Confere com alguma das chaves; sem chave nenhuma (a de produção ainda é o marcador), falso.</summary>
    public static bool Verify(AppVersion version, byte[] sha256, byte[] signature, IReadOnlyList<byte[]> publicKeys)
    {
        if (sha256.Length != 32)
            return false;
        var message = Message(version, sha256);
        return publicKeys.Any(key => Ed25519.Verify(message, signature, key));
    }
}
