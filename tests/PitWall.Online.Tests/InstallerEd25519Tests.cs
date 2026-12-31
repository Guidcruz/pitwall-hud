using System.Security.Cryptography;
using System.Text;
using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>
/// A assinatura Ed25519 do instalador (decisão de 2026-11-24): a mensagem exata (o publish.ps1 e o app precisam montar a
/// mesma), o .sig e a conferência. Chaves de teste geradas na hora.
/// </summary>
public class InstallerEd25519Tests
{
    private static readonly (byte[] PrivateKey, byte[] PublicKey) Pair = Ed25519.NewKeyPair();
    private static readonly byte[] Hash = SHA256.HashData(Encoding.UTF8.GetBytes("instalador"));

    [Fact]
    public void The_message_is_the_domain_the_version_and_the_lowercase_hash()
    {
        var hash = SHA256.HashData([]);
        Encoding.UTF8.GetString(InstallerEd25519.Message(AppVersion.Parse("v0.3.0-beta.1"), hash)).Should().Be(
            "pitwall-installer-v1\n0.3.0-beta.1\ne3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
    }

    [Fact]
    public void Signs_and_verifies_and_the_sig_file_round_trips()
    {
        var version = AppVersion.Parse("0.2.0");
        var text = InstallerEd25519.Format(InstallerEd25519.Sign(version, Hash, Pair.PrivateKey));

        text.Should().EndWith("\n").And.HaveLength(89, "64 bytes em base64 (88) e a quebra de linha");
        var signature = InstallerEd25519.Parse(text);
        signature.Should().NotBeNull();
        InstallerEd25519.Verify(version, Hash, signature!, [Pair.PublicKey]).Should().BeTrue();
        InstallerEd25519.Parse("  " + text.Trim() + "\r\n").Should().Equal(signature);
    }

    [Fact]
    public void Another_version_hash_or_key_does_not_verify()
    {
        var version = AppVersion.Parse("0.2.0");
        var signature = InstallerEd25519.Sign(version, Hash, Pair.PrivateKey);
        var other = Ed25519.NewKeyPair().PublicKey;

        InstallerEd25519.Verify(AppVersion.Parse("0.2.1"), Hash, signature, [Pair.PublicKey]).Should().BeFalse();
        InstallerEd25519.Verify(version, SHA256.HashData([9]), signature, [Pair.PublicKey]).Should().BeFalse();
        InstallerEd25519.Verify(version, Hash, signature, [other]).Should().BeFalse();
        InstallerEd25519.Verify(version, Hash, signature, []).Should().BeFalse();
        InstallerEd25519.Verify(version, Hash, signature, [other, Pair.PublicKey]).Should().BeTrue("vale qualquer chave da lista");
        InstallerEd25519.Verify(version, Hash[..16], signature, [Pair.PublicKey]).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("não é base64")]
    [InlineData("AAAA")]
    public void What_is_not_a_signature_parses_to_null(string? text) => InstallerEd25519.Parse(text).Should().BeNull();

    [Fact]
    public void The_message_starts_with_the_domain()
    {
        // A mensagem começa pelo domínio: uma assinatura de instalador nunca vale para outra mensagem da mesma chave.
        InstallerEd25519.Message(AppVersion.Parse("0.2.0"), Hash).Take(InstallerEd25519.Domain.Length)
            .Should().Equal(Encoding.UTF8.GetBytes(InstallerEd25519.Domain));
    }
}
