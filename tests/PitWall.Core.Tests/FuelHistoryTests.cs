using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>Consumo salvo por carro e pista para o planejador (docs/05 §5.1.8).</summary>
public class FuelHistoryTests
{
    private static readonly DateTime Day = new(2026, 10, 1, 20, 0, 0, DateTimeKind.Utc);

    private static FinishedRace Race(int day, double perLap, int laps = 20, double? lapTime = 87.8) =>
        new("ferrari-296-gt3@spa", "Ferrari 296 GT3", "Spa", new FuelRace(Day.AddDays(day), perLap, laps, lapTime));

    [Fact]
    public void Weighted_by_valid_laps()
    {
        var saved = FuelHistory.Add(FuelHistory.Add(null, Race(0, 2.80, laps: 30)), Race(1, 2.90, laps: 10));
        saved.PerLap.Should().BeApproximately((2.80 * 30 + 2.90 * 10) / 40, 1e-9);
        saved.Count.Should().Be(2);
        saved.LastRaceUtc.Should().Be(Day.AddDays(1));
    }

    [Fact]
    public void Keeps_the_last_five_races_and_the_total_count()
    {
        SavedConsumption? saved = null;
        for (var i = 0; i < 7; i++)
            saved = FuelHistory.Add(saved, Race(i, 2.0 + i * 0.1));
        saved!.Races.Should().HaveCount(FuelHistory.KeptRaces);
        saved.Races[0].PerLap.Should().BeApproximately(2.2, 1e-9);
        saved.PerLap.Should().BeApproximately(2.4, 1e-9);
        saved.Count.Should().Be(7);
    }

    [Fact]
    public void Lap_time_ignores_races_without_it()
    {
        var saved = FuelHistory.Add(FuelHistory.Add(null, Race(0, 2.8, lapTime: null)), Race(1, 2.8, lapTime: 90));
        saved.LapTimeSec.Should().Be(90);
        FuelHistory.Add(null, Race(0, 2.8, lapTime: null)).LapTimeSec.Should().BeNull();
    }

    [Fact]
    public void A_race_needs_three_valid_laps()
    {
        var laps = new LapHistory(
        [
            new LapRecord(1, 3.4, 94, LapFlags.FirstLap),
            new LapRecord(2, 2.8, 88, LapFlags.None),
            new LapRecord(3, 2.9, 87, LapFlags.None),
            new LapRecord(4, 2.1, 120, LapFlags.Caution),
        ]);
        FuelHistory.FromLaps(laps, Day).Should().BeNull();

        var more = new LapHistory([.. laps.Laps, new LapRecord(5, 3.0, 89, LapFlags.None)]);
        var race = FuelHistory.FromLaps(more, Day)!;
        race.PerLap.Should().BeApproximately(2.9, 1e-9);
        race.Laps.Should().Be(3);
        race.LapTimeSec.Should().BeApproximately(88, 1e-9);
    }

    [Fact]
    public void Measured_laps_do_not_go_into_the_saved_consumption()
    {
        // As voltas de Oulton com saída de pista longa são medidas (a estimativa usa), mas não válidas.
        var laps = new LapHistory(
        [
            new LapRecord(5, 2.844, 164, LapFlags.OffTrack),
            new LapRecord(6, 2.781, 99, LapFlags.OffTrack),
            new LapRecord(7, 2.975, 115, LapFlags.Caution | LapFlags.OffTrack),
        ]);
        laps.MeasuredAverageFuel(0).Should().NotBeNull();
        FuelHistory.FromLaps(laps, Day).Should().BeNull();
    }

    [Fact]
    public void Key_is_car_and_track_with_layout()
    {
        FuelHistory.KeyFor("Ferrari 296 GT3", "interlagos-grand-prix").Should().Be("ferrari-296-gt3@interlagos-grand-prix");
    }
}

public class RaceFuelRecorderTests
{
    private static readonly DateTime Now = new(2026, 10, 9, 22, 0, 0, DateTimeKind.Utc);
    private readonly RaceFuelRecorder _recorder = new(() => Now);

    private static readonly LapHistory FourLaps = new(
    [
        new LapRecord(1, 3.4, 94, LapFlags.FirstLap),
        new LapRecord(2, 2.8, 88, LapFlags.None),
        new LapRecord(3, 2.9, 87, LapFlags.None),
        new LapRecord(4, 3.0, 89, LapFlags.None),
    ]);

    private static RaceSnapshot Snap(SessionPhase phase, SessionKind kind = SessionKind.Race, int sessionNum = 1)
    {
        var session = Session(kind, sessionNum) with { TrackName = "Interlagos", TrackConfig = "Grand Prix" };
        return Snapshot(1, session, phase, Car(1));
    }

    [Fact]
    public void Saves_once_at_the_checkered_flag()
    {
        _recorder.Update(Snap(SessionPhase.Racing), FourLaps).Should().BeNull();
        var race = _recorder.Update(Snap(SessionPhase.Checkered), FourLaps)!;
        race.Key.Should().Be("ferrari-296-gt3@interlagos-grand-prix");
        race.Car.Should().Be("Ferrari 296 GT3");
        race.Track.Should().Be("Interlagos Grand Prix");
        race.Race.PerLap.Should().BeApproximately(2.9, 1e-9);
        race.Race.DateUtc.Should().Be(Now);

        _recorder.Update(Snap(SessionPhase.Checkered), FourLaps).Should().BeNull();
        _recorder.Update(Snap(SessionPhase.CoolDown), FourLaps).Should().BeNull();
    }

    [Fact]
    public void Leaving_the_race_before_the_flag_still_saves()
    {
        _recorder.Update(Snap(SessionPhase.Racing), FourLaps);
        // Próxima sessão: o histórico de voltas já zerou, mas o da corrida ficou guardado.
        var race = _recorder.Update(Snap(SessionPhase.GetInCar, SessionKind.Practice, sessionNum: 2), LapHistory.Empty);
        race.Should().NotBeNull();
        race!.Race.Laps.Should().Be(3);
    }

    [Fact]
    public void Practice_and_short_races_are_not_saved()
    {
        _recorder.Update(Snap(SessionPhase.Checkered, SessionKind.Practice), FourLaps).Should().BeNull();
        var recorder = new RaceFuelRecorder(() => Now);
        recorder.Update(Snap(SessionPhase.Racing), new LapHistory(FourLaps.Laps.Take(2).ToList()));
        recorder.Update(Snap(SessionPhase.Checkered), new LapHistory(FourLaps.Laps.Take(2).ToList())).Should().BeNull();
    }
}
