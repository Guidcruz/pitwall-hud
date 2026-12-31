using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class StandingsBuilderTests
{
    private static RaceSnapshot Multiclass(SessionKind kind = SessionKind.Race)
    {
        var gtp1 = Driver(1, Gtp, 4500);
        var gtp2 = Driver(2, Gtp, 4000);
        var gt3a = Driver(5, Gt3, 2400);
        var gt3b = Driver(6, Gt3, 2000);
        var gt3c = Driver(7, Gt3, null);
        var session = Session(kind, drivers: [gtp1, gtp2, gt3a, gt3b, gt3c]) with { Classes = [Gtp, Gt3] };
        CarState C(Driver d, int pos, int cls, double gap, double? best) =>
            Car(d.CarIdx, position: pos, classPosition: cls, lapCompleted: 10, pct: 0.5, gap: gap, driver: d)
                with
            { BestLapSec = best };
        return Snapshot(1000, session, SessionPhase.Racing,
            C(gt3b, 4, 2, 31.9, 87.4),
            C(gtp1, 1, 1, 0, 76.0),
            C(gt3a, 3, 1, 30.0, 87.2),
            C(gtp2, 2, 2, 3.4, 75.9),
            C(gt3c, 5, 3, 44.0, null));
    }

    [Fact]
    public void Groups_by_class_in_session_order_and_sorts_by_class_position()
    {
        var s = StandingsBuilder.Build(Multiclass(), TrackingSnapshot.Empty);

        s.Classes.Select(c => c.Class.ShortName).Should().Equal("GTP", "GT3");
        s.Classes[0].Rows.Select(r => r.Car.CarIdx).Should().Equal(1, 2);
        s.Classes[1].Rows.Select(r => r.Car.CarIdx).Should().Equal(5, 6, 7);
    }

    [Fact]
    public void Gaps_are_per_class()
    {
        var gt3 = StandingsBuilder.Build(Multiclass(), TrackingSnapshot.Empty).Classes[1].Rows;
        gt3[0].Gap.IsLeader.Should().BeTrue();
        gt3[1].Gap.GapSec.Should().BeApproximately(1.9, 1e-9);
        gt3[2].Gap.IntervalSec.Should().BeApproximately(12.1, 1e-9);
    }

    [Fact]
    public void Fastest_lap_of_each_class()
    {
        var s = StandingsBuilder.Build(Multiclass(), TrackingSnapshot.Empty);
        s.Classes[0].Rows.Single(r => r.IsClassFastestLap).Car.CarIdx.Should().Be(2);
        s.Classes[1].Rows.Single(r => r.IsClassFastestLap).Car.CarIdx.Should().Be(5);
    }

    [Fact]
    public void IRating_delta_per_class_skipping_drivers_without_rating()
    {
        var gt3 = StandingsBuilder.Build(Multiclass(), TrackingSnapshot.Empty).Classes[1].Rows;
        gt3[0].IRatingDelta.Should().BePositive();
        gt3[1].IRatingDelta.Should().BeNegative();
        gt3[2].IRatingDelta.Should().BeNull("sem iRating");
    }

    [Fact]
    public void No_irating_delta_outside_a_race()
    {
        var s = StandingsBuilder.Build(Multiclass(SessionKind.Qualify), TrackingSnapshot.Empty);
        s.Classes.SelectMany(c => c.Rows).Should().OnlyContain(r => r.IRatingDelta == null);
    }

    [Fact]
    public void Sof_per_class_and_overall()
    {
        var s = StandingsBuilder.Build(Multiclass(), TrackingSnapshot.Empty);
        s.Classes[0].Sof.Should().BeApproximately(IRatingEstimator.StrengthOfField([4500, 4000]), 1e-9);
        s.Classes[1].Sof.Should().BeApproximately(IRatingEstimator.StrengthOfField([2400, 2000]), 1e-9);
        s.Sof.Should().BeApproximately(IRatingEstimator.StrengthOfField([4500, 4000, 2400, 2000]), 1e-9);
    }

    [Fact]
    public void Attaches_tracking()
    {
        var snapshot = Multiclass();
        var tracker = new RaceTracker(new RaceTrackerOptions { PublishIntervalSec = 0 });
        tracker.Update(snapshot);

        var row = StandingsBuilder.Build(snapshot, tracker.Current).Classes[1].Rows[0];
        row.Tracking!.Value.CarIdx.Should().Be(5);
    }
}
