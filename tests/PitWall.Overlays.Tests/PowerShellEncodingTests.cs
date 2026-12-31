// Goes in tests/PitWall.Overlays.Tests/ (next to RepositoryRulesTests.cs).
// Enforces: every .ps1 with a non-ASCII character is valid UTF-8 with a BOM, because Windows
// PowerShell 5.1 misreads accented characters without it. Fix with tools\qa\ensure-bom.ps1.
using System.Text;
using FluentAssertions;
using Xunit;

namespace PitWall.Overlays.Tests;

public class PowerShellEncodingTests
{
    private static readonly string[] SkippedFolders = ["bin", "obj", "artifacts", ".git", "pitwall-kit"];

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PitWallHUD.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("PitWallHUD.sln not found above " + AppContext.BaseDirectory);
    }

    private static bool IsSkipped(string root, string path)
    {
        var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Any(p => SkippedFolders.Contains(p, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void NonAsciiScripts_AreUtf8WithBom()
    {
        var root = FindRepoRoot();
        var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        var offenders = new List<string>();

        foreach (var path in Directory.EnumerateFiles(root, "*.ps1", SearchOption.AllDirectories))
        {
            if (IsSkipped(root, path)) continue;

            var bytes = File.ReadAllBytes(path);
            if (!bytes.Any(b => b > 0x7F)) continue;

            var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var relative = Path.GetRelativePath(root, path);
            try
            {
                strictUtf8.GetString(bytes);
                if (!hasBom) offenders.Add(relative + " (no BOM)");
            }
            catch (DecoderFallbackException)
            {
                offenders.Add(relative + " (not valid UTF-8; probably ANSI)");
            }
        }

        offenders.Should().BeEmpty("every .ps1 with non-ASCII characters must be UTF-8 with a BOM (run tools\\qa\\ensure-bom.ps1)");
    }
}
