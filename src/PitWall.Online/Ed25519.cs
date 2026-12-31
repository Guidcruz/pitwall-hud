using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace PitWall.Online;

/// <summary>
/// Assinatura Ed25519 (BouncyCastle) do instalador (<see cref="InstallerEd25519"/>): o app confere a atualização e o
/// <c>tools/InstallerTool</c> assina no <c>build/publish.ps1</c>. Chaves de 32 bytes, assinatura de 64.
/// </summary>
public static class Ed25519
{
    public const int KeySize = 32;
    public const int SignatureSize = 64;

    public static byte[] Sign(byte[] message, byte[] privateKey)
    {
        if (privateKey.Length != KeySize)
            throw new ArgumentException($"A chave privada Ed25519 tem {KeySize} bytes.", nameof(privateKey));
        var signer = new Ed25519Signer();
        signer.Init(true, new Ed25519PrivateKeyParameters(privateKey, 0));
        signer.BlockUpdate(message, 0, message.Length);
        return signer.GenerateSignature();
    }

    /// <summary>
    /// Falso, sem exceção, para chave ou assinatura do tamanho errado e para uma chave de 32 bytes que não é um ponto
    /// da curva (o BouncyCastle recusa no construtor da chave).
    /// </summary>
    public static bool Verify(byte[] message, byte[] signature, byte[] publicKey)
    {
        if (publicKey.Length != KeySize || signature.Length != SignatureSize)
            return false;
        try
        {
            var verifier = new Ed25519Signer();
            verifier.Init(false, new Ed25519PublicKeyParameters(publicKey, 0));
            verifier.BlockUpdate(message, 0, message.Length);
            return verifier.VerifySignature(signature);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Par novo (32 bytes cada), do gerador aleatório seguro.</summary>
    public static (byte[] PrivateKey, byte[] PublicKey) NewKeyPair()
    {
        var privateKey = new Ed25519PrivateKeyParameters(new Org.BouncyCastle.Security.SecureRandom());
        return (privateKey.GetEncoded(), privateKey.GeneratePublicKey().GetEncoded());
    }

    /// <summary>A pública de uma privada (para conferir que um arquivo de chave é o par da pública embutida no app).</summary>
    public static byte[] PublicKeyOf(byte[] privateKey)
    {
        if (privateKey.Length != KeySize)
            throw new ArgumentException($"A chave privada Ed25519 tem {KeySize} bytes.", nameof(privateKey));
        return new Ed25519PrivateKeyParameters(privateKey, 0).GeneratePublicKey().GetEncoded();
    }
}
