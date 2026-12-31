using System.Text;
using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>O Ed25519 do instalador (L.30): par, assinatura, chave errada e tamanhos errados.</summary>
public class Ed25519Tests
{
    private static readonly byte[] Message = Encoding.UTF8.GetBytes("mensagem");

    [Fact]
    public void Signs_and_verifies_with_the_pair()
    {
        var (privateKey, publicKey) = Ed25519.NewKeyPair();
        privateKey.Should().HaveCount(Ed25519.KeySize);
        Ed25519.PublicKeyOf(privateKey).Should().Equal(publicKey);

        var signature = Ed25519.Sign(Message, privateKey);

        signature.Should().HaveCount(Ed25519.SignatureSize);
        Ed25519.Verify(Message, signature, publicKey).Should().BeTrue();
        Ed25519.Verify(Encoding.UTF8.GetBytes("outra"), signature, publicKey).Should().BeFalse();
        Ed25519.Verify(Message, signature, Ed25519.NewKeyPair().PublicKey).Should().BeFalse();
    }

    [Fact]
    public void Wrong_sizes_are_refused_without_exceptions_when_verifying()
    {
        var (privateKey, publicKey) = Ed25519.NewKeyPair();
        var signature = Ed25519.Sign(Message, privateKey);

        Ed25519.Verify(Message, signature[..63], publicKey).Should().BeFalse();
        Ed25519.Verify(Message, signature, publicKey[..31]).Should().BeFalse();
        FluentActions.Invoking(() => Ed25519.Sign(Message, privateKey[..31])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Ed25519.PublicKeyOf([])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_key_that_is_not_a_curve_point_is_refused_without_an_exception()
    {
        // 32 bytes de 0xFF: um y acima do primo da curva, que o BouncyCastle recusa ao montar a chave.
        var notAPoint = Enumerable.Repeat((byte)0xFF, Ed25519.KeySize).ToArray();
        var signature = Ed25519.Sign(Message, Ed25519.NewKeyPair().PrivateKey);

        FluentActions.Invoking(() => Ed25519.Verify(Message, signature, notAPoint)).Should().NotThrow();
        Ed25519.Verify(Message, signature, notAPoint).Should().BeFalse();
    }
}
