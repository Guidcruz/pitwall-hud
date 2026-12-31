using System.Reflection;
using PitWall.Core.Formatting;
using PitWall.Overlays.Common;

namespace PitWall.Overlays.Tests;

/// <summary>Logos e bandeiras embutidas: toda marca reconhecida tem imagem, e as imagens carregam.</summary>
public class OverlayAssetsTests
{
    private static readonly string Logos = Path.Combine(RepoRoot(), "src", "PitWall.Overlays", "Assets", "Logos");

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir!.FullName;
    }

    [Fact]
    public void Every_known_brand_has_a_logo_file()
    {
        var phrases = (Array)typeof(CarBrands).GetField("Phrases", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        foreach (var entry in phrases)
        {
            var key = (string)entry.GetType().GetField("Item2")!.GetValue(entry)!;
            File.Exists(Path.Combine(Logos, key + ".png")).Should().BeTrue($"a logo \"{key}\" precisa existir em Assets/Logos");
        }
    }

    [Fact]
    public void Logos_and_flags_load_from_the_app()
    {
        // Imagens WPF numa thread STA, como na interface.
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                OverlayAssets.CarLogo("Ferrari 296 GT3").Should().NotBeNull();
                OverlayAssets.CarLogo("Sprint Car").Should().BeNull();
                OverlayAssets.Flag("BRA").Should().NotBeNull();
                OverlayAssets.Flag(null).Should().BeNull();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error.Should().BeNull();
    }
}
