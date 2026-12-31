using FluentAssertions;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using Xunit;

namespace PitWall.Core.Tests;

public class TrackMapTrackerTests
{
    private const double TrackMeters = 2000;
    private const double LapSec = 60;

    [Fact]
    public void First_clean_lap_draws_the_track()
    {
        var tracker = new TrackMapTracker();
        var maps = new List<TrackMap>();
        tracker.MapReady += maps.Add;
        var drive = new Driving(tracker);

        drive.Run(fromPct: 0.9, laps: 0.5); // começa no meio: ainda sem traçado
        tracker.Current.Should().BeNull();
        drive.Run(laps: 0.7);

        maps.Should().HaveCount(1);
        var map = tracker.Current!;
        map.Line.Should().HaveCount(TrackMap.Points);
        map.Key.Should().Be("spa");

        // Pista circular em sentido horário a partir do norte: a linha fica no oeste, meia volta no leste.
        map.At(0).X.Should().BeApproximately(0, 0.02);
        map.At(0.5).X.Should().BeApproximately(1, 0.02);
        map.At(0.25).Y.Should().BeApproximately(1, 0.02);
        map.At(0.75).Y.Should().BeApproximately(0, 0.02);

        // Todos os pontos à mesma distância do centro (raio 0,5).
        foreach (var p in map.Line)
            Math.Sqrt(Math.Pow(p.X - 0.5, 2) + Math.Pow(p.Y - 0.5, 2)).Should().BeApproximately(0.5, 0.01);
    }

    [Fact]
    public void Laps_through_the_pits_or_with_jumps_do_not_count()
    {
        var tracker = new TrackMapTracker();
        new Driving(tracker) { PitUntilPct = 0.2 }.Run(fromPct: 0.9, laps: 1.2);
        tracker.Current.Should().BeNull();

        var other = new TrackMapTracker();
        var drive = new Driving(other);
        drive.Run(fromPct: 0.9, laps: 0.4);
        drive.Jump(0.2); // reboque/reset
        drive.Run(laps: 0.75);
        other.Current.Should().BeNull();
    }

    [Fact]
    public void Pit_lane_is_recorded_on_the_first_pass_and_anchored_to_the_track()
    {
        var tracker = new TrackMapTracker();
        var drive = new Driving(tracker);
        drive.Run(fromPct: 0.9, laps: 1.2); // traçado pronto na volta 1
        var maps = new List<TrackMap>();
        tracker.MapReady += maps.Add;

        drive.PitFromPct = 0.95;
        drive.PitUntilPct = 0.05;
        drive.Run(laps: 1.0); // passa pelo pit de 0,95 até 0,05

        maps.Should().HaveCount(1);
        var map = tracker.Current!;
        map.PitLane.Should().HaveCountGreaterThan(20);
        var first = map.PitLane[0];
        var last = map.PitLane[^1];
        first.Pct.Should().BeApproximately(0.95, 0.002);
        Distance(first, map.At(first.Pct)).Should().BeLessThan(0.01);
        Distance(last, map.At(last.Pct)).Should().BeLessThan(0.01);
        map.PitAt(0.0).Should().NotBeNull();
    }

    [Fact]
    public void Leaving_the_garage_does_not_record_a_half_pit_lane()
    {
        var tracker = new TrackMapTracker();
        var drive = new Driving(tracker);
        drive.Run(fromPct: 0.9, laps: 1.2);
        var map = tracker.Current!;

        var fresh = new TrackMapTracker();
        fresh.Update(drive.Frame(0.5, onPitRoad: false) with { Session = drive.Session with { TrackName = "outra" } });
        fresh.Load(map with { Key = "outra" });
        var exit = new Driving(fresh) { Session = drive.Session with { TrackName = "outra" }, PitFromPct = 0, PitUntilPct = 0.4 };
        exit.Run(fromPct: 0.3, laps: 0.3); // sai do box em 0,3 e volta à pista em 0,4
        fresh.Current!.PitLane.Should().BeEmpty();
    }

    [Fact]
    public void Key_comes_from_track_and_config()
    {
        var session = SessionInfo.Empty with { TrackName = "Circuit de Spa-Francorchamps", TrackConfig = "Grand Prix Pits" };
        TrackMap.KeyFor(session).Should().Be("circuit-de-spa-francorchamps-grand-prix-pits");
    }

    private static double Distance(PitPoint a, MapPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    /// <summary>Jogador numa pista circular de 2 km, a 60 quadros por segundo, direção = 360° × LapDistPct.</summary>
    private sealed class Driving(TrackMapTracker tracker)
    {
        private double _time;
        private double _progress;

        public SessionInfo Session { get; init; } = TestData.Session() with { TrackName = "Spa", TrackLengthKm = 2 };
        public double PitFromPct { get; set; } = -1;
        public double PitUntilPct { get; set; } = -1;

        public void Run(double laps, double? fromPct = null)
        {
            if (fromPct is { } start)
                _progress = start;
            var end = _progress + laps;
            while (_progress < end - 1e-9)
            {
                _time += 1 / 60.0;
                _progress = Math.Min(end, _progress + 1 / 60.0 / LapSec);
                var pct = _progress - Math.Floor(_progress);
                tracker.Update(Frame(pct, InPit(pct)));
            }
        }

        public void Jump(double pct)
        {
            _progress = Math.Floor(_progress) + pct;
            _time += 1 / 60.0;
            tracker.Update(Frame(pct, false));
        }

        private bool InPit(double pct)
        {
            if (PitFromPct < 0)
                return pct < PitUntilPct;
            return PitFromPct <= PitUntilPct
                ? pct >= PitFromPct && pct < PitUntilPct
                : pct >= PitFromPct || pct < PitUntilPct;
        }

        public RaceSnapshot Frame(double pct, bool onPitRoad)
        {
            var snap = TestData.Snapshot(_time, Session, SessionPhase.Racing, TestData.Car(0, pct: pct, onPitRoad: onPitRoad));
            return snap with
            {
                Player = snap.Player with
                {
                    LapDistPct = pct,
                    SpeedMs = TrackMeters / LapSec,
                    YawNorthRad = 2 * Math.PI * pct,
                },
            };
        }
    }
}
