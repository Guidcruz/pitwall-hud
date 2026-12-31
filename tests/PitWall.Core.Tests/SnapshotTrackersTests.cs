using System.Collections;
using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Tests;

/// <summary>
/// Os acompanhamentos de cada quadro juntos (L.29, docs/11 §Desconexão e falhas): um que falha não para os outros, e o
/// erro chega a quem registra, com o nome de quem falhou.
/// </summary>
public class SnapshotTrackersTests
{
    /// <summary>Uma lista de carros que diz ter um carro e falha ao ser lida: derruba quem percorre os carros.</summary>
    private sealed class BrokenCars : IReadOnlyList<CarState>
    {
        public int Count => 1;
        public CarState this[int index] => throw new InvalidOperationException("carro ilegível");
        public IEnumerator<CarState> GetEnumerator() => throw new InvalidOperationException("carro ilegível");
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static RaceSnapshot Frame(double time) =>
        TestData.Snapshot(time, TestData.Session(), SessionPhase.Racing) with
        {
            Cars = new BrokenCars(),
            PlayerCarIdx = 1,
            Weather = new WeatherState(38, 25, null, null, null, null, null, TrackWetness.Dry, null),
        };

    [Fact]
    public void A_tracker_that_fails_does_not_stop_the_others()
    {
        var failed = new List<string>();
        var trackers = new SnapshotTrackers((name, _) => failed.Add(name));

        var update = () =>
        {
            trackers.Update(Frame(600));
            trackers.Update(Frame(600 + TrackTempTrendTracker.SampleIntervalSec));
        };

        update.Should().NotThrow();
        failed.Should().Contain(nameof(RaceTracker), "o primeiro da fila lê os carros e falha");
        failed.Should().NotContain(nameof(TrackTempTrendTracker));
        trackers.Temp.Current.Should().NotBeNull("a temperatura da pista, depois dele na fila, seguiu com as duas leituras");
    }
}
