using System.IO.Compression;
using System.Text.Json;
using PitWall.Core.Tracking;

namespace PitWall.Settings.Tests;

public sealed class OfficialTrackMapsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-official-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Bundled_maps_are_found_by_track_id_or_by_name()
    {
        OfficialTrackMaps.Count.Should().BeGreaterThan(200);

        // Oulton Park Fosters (181) e Lime Rock Grand Prix (353): as duas conferidas com o traçado gravado na pista.
        var oulton = OfficialTrackMaps.For(181, "oulton-park-circuit-fosters", 2.67)!;
        oulton.Official.Should().BeTrue();
        oulton.Key.Should().Be("oulton-park-circuit-fosters");
        oulton.Line.Should().HaveCount(TrackMap.Points);
        oulton.UnitsPerMeter.Should().BeGreaterThan(0);

        OfficialTrackMaps.For(null, "lime-rock-park-grand-prix")!.Line.Should().HaveCount(TrackMap.Points);
        OfficialTrackMaps.For(999999, "pista-que-nao-existe").Should().BeNull();
    }

    /// <summary>
    /// A leitura em fluxo devolve o mesmo que ler o arquivo inteiro (como era antes da L.8): para cada ID e para cada
    /// chave, os mesmos 200 pontos; e o mesmo número de mapas.
    /// </summary>
    [Fact]
    public void Streamed_lookup_returns_the_same_lines_as_a_full_read()
    {
        using var stream = typeof(OfficialTrackMaps).Assembly.GetManifestResourceStream("official-track-maps.json.gz")!;
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var json = JsonDocument.Parse(gzip);
        var maps = json.RootElement.GetProperty("maps").EnumerateArray()
            .Select(m => (Id: m.GetProperty("id").GetInt32(), Key: m.GetProperty("key").GetString()!,
                Line: m.GetProperty("line").EnumerateArray()
                    .Select(p => new MapPoint(p[0].GetDouble(), p[1].GetDouble())).ToArray()))
            .Where(m => m.Line.Length == TrackMap.Points)
            .ToList();

        OfficialTrackMaps.Count.Should().Be(maps.Count);
        foreach (var map in maps)
        {
            OfficialTrackMaps.For(map.Id, "outra-chave")!.Line.Should().Equal(map.Line, "o ID {0}", map.Id);
            var byKey = maps.First(m => m.Key == map.Key);
            OfficialTrackMaps.For(null, map.Key)!.Line.Should().Equal(byKey.Line, "a chave {0}", map.Key);
        }
    }

    [Fact]
    public void Only_the_last_requested_line_stays_loaded()
    {
        OfficialTrackMaps.For(181, "oulton-park-circuit-fosters").Should().NotBeNull();
        OfficialTrackMaps.For(null, "lime-rock-park-grand-prix").Should().NotBeNull();
        OfficialTrackMaps.CachedLines.Should().Be(1);

        // A mesma pista de novo vem do que ficou guardado, numa cópia: mexer nela não muda o guardado.
        var first = OfficialTrackMaps.For(null, "lime-rock-park-grand-prix")!;
        var second = OfficialTrackMaps.For(null, "lime-rock-park-grand-prix")!;
        second.Line.Should().Equal(first.Line);
        second.Line.Should().NotBeSameAs(first.Line);

        OfficialTrackMaps.For(999999, "pista-que-nao-existe").Should().BeNull();
        OfficialTrackMaps.CachedLines.Should().Be(0);
    }

    [Fact]
    public void Saved_map_keeps_whether_it_is_official_or_aligned()
    {
        var store = new TrackMapStore(new AppPaths(_root));
        var official = OfficialTrackMaps.For(181, "oulton-park-circuit-fosters", 2.67)!;
        store.Save(official with { PitLane = [new PitPoint(0.1, 0.2, 0.95), new PitPoint(0.15, 0.25, 0.99)] });
        var loaded = store.Load("oulton-park-circuit-fosters")!;
        loaded.Official.Should().BeTrue();
        loaded.Aligned.Should().BeFalse();
        loaded.PitLane.Should().HaveCount(2);

        store.Save(official with { Official = false, Aligned = true });
        store.Load("oulton-park-circuit-fosters")!.Aligned.Should().BeTrue();
    }
}
