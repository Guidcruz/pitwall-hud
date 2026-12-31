using PitWall.Core.Tests;
using PitWall.Overlays.Map;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Os números dos carros do Mapa guardados com teto e refeitos na troca de escala do monitor (auditoria de 2026-11-23,
/// C14): antes o dicionário só crescia.
/// </summary>
public class MapNumberCacheTests
{
    private static readonly object White = new();
    private static readonly object Dark = new();

    private static string Make(List<string> made, string number, double size, object brush)
    {
        var text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{number}@{size}");
        made.Add(text);
        return text;
    }

    private static string Get(MapNumberCache<string> cache, List<string> made, string number, double size,
        object? brush = null, double pixelsPerDip = 1.0) =>
        cache.Get(number, size, brush ?? White, pixelsPerDip, made, static (m, n, s, b) => Make(m, n, s, b));

    [Fact]
    public void A_text_already_made_is_reused()
    {
        var cache = new MapNumberCache<string>(8);
        var made = new List<string>();

        Get(cache, made, "33", 5.5).Should().BeSameAs(Get(cache, made, "33", 5.5));
        made.Should().Equal("33@5.5");
        Get(cache, made, "33", 7.4); // o seu ponto, maior
        Get(cache, made, "33", 5.5, Dark); // outra cor
        made.Should().HaveCount(3);
        cache.Count.Should().Be(3);
    }

    [Fact]
    public void It_never_holds_more_than_the_capacity()
    {
        // Redimensionar no modo edição passa por dezenas de tamanhos; com 32 carros, o dicionário de antes chegava a
        // milhares de textos.
        var cache = new MapNumberCache<string>(64);
        var made = new List<string>();
        for (var size = 4.0; size < 20; size += 0.1)
        {
            for (var car = 1; car <= 32; car++)
                Get(cache, made, car.ToString(), Math.Round(size, 1));
            cache.Count.Should().BeLessThanOrEqualTo(64);
        }
    }

    [Fact]
    public void A_new_monitor_scale_starts_over()
    {
        var cache = new MapNumberCache<string>(8);
        var made = new List<string>();
        Get(cache, made, "7", 5.5, pixelsPerDip: 1.0);
        Get(cache, made, "7", 5.5, pixelsPerDip: 1.25); // o overlay levado para a tela a 125 %
        made.Should().HaveCount(2, "o texto é refeito para a escala nova");
        cache.Count.Should().Be(1);
    }

    [Fact]
    public void Reusing_a_text_does_not_allocate()
    {
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var cache = new MapNumberCache<string>(MapNumberCache<string>.DefaultCapacity);
            var made = new List<string>(64);
            var numbers = Enumerable.Range(1, 32).Select(n => n.ToString()).ToArray();
            foreach (var number in numbers)
                Get(cache, made, number, 5.5);
            return () =>
            {
                for (var frame = 0; frame < 60; frame++)
                    foreach (var number in numbers)
                        Get(cache, made, number, 5.5);
            };
        });
        bytes.Should().Be(0);
    }
}
