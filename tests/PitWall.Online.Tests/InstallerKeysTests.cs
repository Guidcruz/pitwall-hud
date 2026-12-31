using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>
/// As chaves públicas do instalador (decisão de 2026-11-24): par próprio; a de teste só no Debug;
/// e o marcador barra a publicação (o publish.ps1 roda os testes em Release).
/// </summary>
public class InstallerKeysTests
{
    [Fact]
    public void A_release_build_has_the_real_installer_key()
    {
#if DEBUG
        // No Debug o marcador não barra nada: o desenvolvimento e os roteiros usam a chave de teste (PITWALL_UPDATE_KEY).
        InstallerKeys.Production.Should().NotBeNull();
#else
        InstallerKeys.IsPending.Should().BeFalse(
            "a chave pública do instalador ainda é o marcador: o Guilherme gera o par com 'InstallerTool installer-keygen' e a " +
            "pública entra em src/PitWall.Online/InstallerKeys.cs antes da release (sem ela, o app recusa toda atualização)");
#endif
    }

    [Fact]
    public void The_pending_marker_is_never_a_key() => InstallerKeys.ParseKey(InstallerKeys.Pending).Should().BeNull();

    [Fact]
    public void The_test_key_only_counts_in_debug_builds()
    {
        var test = Ed25519.NewKeyPair().PublicKey;
        var keys = InstallerKeys.For(Convert.ToBase64String(test));
#if DEBUG
        keys.Should().ContainEquivalentOf(test);
#else
        keys.Should().NotContainEquivalentOf(test);
#endif
        keys.Take(InstallerKeys.Production.Count).Should().Equal(InstallerKeys.Production);
        InstallerKeys.For(null).Should().Equal(InstallerKeys.Production);
        InstallerKeys.For("não é chave").Should().Equal(InstallerKeys.Production);
    }

    [Theory]
    [InlineData("0plS8gDcYxYWiqZDK32/mmdqDRN2TB5bLOLS6AiFGvY=", true)]
    [InlineData(" 0plS8gDcYxYWiqZDK32/mmdqDRN2TB5bLOLS6AiFGvY= ", true)]
    [InlineData("AAAA", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Parses_public_keys(string? text, bool valid) => (InstallerKeys.ParseKey(text) is not null).Should().Be(valid);
}
