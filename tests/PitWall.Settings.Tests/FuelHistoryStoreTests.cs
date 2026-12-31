using PitWall.Core.Calc;

namespace PitWall.Settings.Tests;

public sealed class FuelHistoryStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-fuel-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static FinishedRace Race(string key, string car, int day, double perLap) =>
        new(key, car, "Interlagos Grand Prix",
            new FuelRace(new DateTime(2026, 10, day, 21, 0, 0, DateTimeKind.Utc), perLap, 25, 87.8));

    [Fact]
    public void Saves_reloads_and_deletes_a_combo()
    {
        var store = new FuelHistoryStore(new AppPaths(_root));
        var changes = 0;
        store.Changed += (_, _) => changes++;
        store.Add(Race("ferrari@interlagos", "Ferrari 296 GT3", 1, 2.80));
        store.Add(Race("ferrari@interlagos", "Ferrari 296 GT3", 3, 2.82));
        store.Add(Race("porsche@interlagos", "Porsche 911 GT3 R", 2, 2.74));
        File.Exists(Path.Combine(_root, "data", "fuel-history.json")).Should().BeTrue();

        var reloaded = new FuelHistoryStore(new AppPaths(_root));
        var ferrari = reloaded.Find("ferrari@interlagos")!;
        ferrari.Count.Should().Be(2);
        ferrari.PerLap.Should().BeApproximately(2.81, 1e-9);
        ferrari.LapTimeSec.Should().BeApproximately(87.8, 1e-9);
        reloaded.All().Select(c => c.Car).Should().Equal("Ferrari 296 GT3", "Porsche 911 GT3 R");

        reloaded.Remove("ferrari@interlagos");
        new FuelHistoryStore(new AppPaths(_root)).All().Select(c => c.Key).Should().Equal("porsche@interlagos");
        changes.Should().Be(3);
    }

    [Fact]
    public void Missing_or_broken_file_means_nothing_saved()
    {
        var paths = new AppPaths(_root);
        new FuelHistoryStore(paths).All().Should().BeEmpty();
        Directory.CreateDirectory(paths.Data);
        File.WriteAllText(Path.Combine(paths.Data, "fuel-history.json"), "{ quebrado");
        new FuelHistoryStore(paths).Find("x").Should().BeNull();
    }
}
