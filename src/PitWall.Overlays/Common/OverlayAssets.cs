using System.IO;
using System.Resources;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PitWall.Core.Formatting;

namespace PitWall.Overlays.Common;

/// <summary>
/// Logos dos fabricantes e bandeiras embutidas no app (Assets/Logos, Assets/Flags): lidas uma vez e guardadas
/// prontas (congeladas) para todas as linhas. Sem a imagem, nulo, e a célula mostra as iniciais ou o código.
/// </summary>
public static class OverlayAssets
{
    private static readonly object Lock = new();
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lazy<ResourceSet?> Resources = new(OpenResources);

    /// <summary>Logo do carro pelo nome do jogo ("Ferrari 296 GT3").</summary>
    public static ImageSource? CarLogo(string? carName) =>
        CarBrands.LogoKey(carName) is { } key ? Load($"assets/logos/{key}.png") : null;

    /// <summary>Bandeira pelo código de 3 letras ("BRA").</summary>
    public static ImageSource? Flag(string? countryCode) =>
        Countries.Alpha2(countryCode) is { } two ? Load($"assets/flags/{two}.png") : null;

    private static ImageSource? Load(string path)
    {
        lock (Lock)
        {
            if (Cache.TryGetValue(path, out var cached))
                return cached;
            ImageSource? image = null;
            // Direto do recurso embutido (sem endereço pack://, que só existe dentro do app WPF).
            if (Resources.Value?.GetObject(path) is Stream stream)
            {
                using (stream)
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    image = bitmap;
                }
            }
            Cache[path] = image;
            return image;
        }
    }

    /// <summary>Os recursos WPF do assembly (nomes em minúsculas, como "assets/logos/ferrari.png").</summary>
    private static ResourceSet? OpenResources()
    {
        var assembly = typeof(OverlayAssets).Assembly;
        var stream = assembly.GetManifestResourceStream(assembly.GetName().Name + ".g.resources");
        return stream is null ? null : new ResourceSet(stream);
    }
}
