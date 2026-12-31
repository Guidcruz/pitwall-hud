using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>Assinatura do instalador: com arquivos do .NET (assinados pela Microsoft) e os nossos (sem assinatura).</summary>
public class InstallerSignatureTests : IDisposable
{
    private static readonly string Signed = typeof(object).Assembly.Location;
    private static readonly string Unsigned = typeof(InstallerSignature).Assembly.Location;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pitwall-sign-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Reads_the_publisher_of_a_signed_file()
    {
        InstallerSignature.Publisher(Signed).Should().Contain("Microsoft Corporation");
        InstallerSignature.IsValid(Signed).Should().BeTrue();
    }

    [Fact]
    public void An_unsigned_file_has_no_publisher()
    {
        InstallerSignature.Publisher(Unsigned).Should().BeNull();
        InstallerSignature.IsValid(Unsigned).Should().BeFalse();
    }

    [Fact]
    public void A_changed_byte_breaks_the_signature()
    {
        Directory.CreateDirectory(_folder);
        var copy = Path.Combine(_folder, "setup.exe");
        var bytes = File.ReadAllBytes(Signed);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(copy, bytes);

        InstallerSignature.IsValid(copy).Should().BeFalse();
    }

    [Fact]
    public void A_signed_app_only_accepts_installers_from_the_same_publisher()
    {
        InstallerSignature.IsAcceptable(installer: Signed, currentExe: Signed).Should().BeTrue();
        InstallerSignature.IsAcceptable(installer: Unsigned, currentExe: Signed).Should().BeFalse();
    }

    [Fact]
    public void An_unsigned_app_relies_on_the_checksum_alone() =>
        InstallerSignature.IsAcceptable(installer: Unsigned, currentExe: Unsigned).Should().BeTrue();
}
