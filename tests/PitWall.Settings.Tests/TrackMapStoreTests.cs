using FluentAssertions;
using PitWall.Core.Tracking;
using PitWall.Settings;
using Xunit;

namespace PitWall.Settings.Tests;

public sealed class TrackMapStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-maps-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Saves_and_loads_a_track_with_its_pit_lane()
    {
        var store = new TrackMapStore(new AppPaths(_root));
        var line = Enumerable.Range(0, TrackMap.Points)
            .Select(k => new MapPoint(0.5 + 0.5 * Math.Cos(k * Math.PI / 100), 0.5 + 0.5 * Math.Sin(k * Math.PI / 100)))
            .ToArray();
        var map = new TrackMap("spa", line, [new PitPoint(0.1, 0.2, 0.95), new PitPoint(0.15, 0.25, 0.99)], 0.00025);

        store.Save(map);
        File.Exists(Path.Combine(_root, "data", "track-maps", "spa.json")).Should().BeTrue();

        var loaded = store.Load("spa")!;
        loaded.Line.Should().HaveCount(TrackMap.Points);
        loaded.Line[50].X.Should().BeApproximately(line[50].X, 1e-5);
        loaded.PitLane.Should().Equal(map.PitLane);
        loaded.UnitsPerMeter.Should().Be(0.00025);
    }

    [Fact]
    public void Missing_or_broken_files_give_no_track()
    {
        var store = new TrackMapStore(new AppPaths(_root));
        store.Load("nada").Should().BeNull();

        Directory.CreateDirectory(store.Folder);
        File.WriteAllText(store.PathFor("ruim"), "{ \"line\": [[1, 2]] }");
        store.Load("ruim").Should().BeNull();
    }
}
