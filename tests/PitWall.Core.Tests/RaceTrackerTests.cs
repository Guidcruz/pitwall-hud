using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class RaceTrackerTests
{
    private readonly RaceTracker _tracker = new(new RaceTrackerOptions { PublishIntervalSec = 0 });
    private SessionInfo _session = Session(SessionKind.Race);

    private CarTracking Feed(double time, SessionPhase phase, CarState car)
    {
        _tracker.Update(Snapshot(time, _session, phase, car));
        return _tracker.Current.Get(car.CarIdx)!.Value;
    }

    private CarTracking Racing(double time, CarState car) => Feed(time, SessionPhase.Racing, car);

    [Fact]
    public void Counts_stops_and_restarts_the_stint_at_pit_exit()
    {
        Racing(0, Car(5, lapCompleted: 0));
        Racing(100, Car(5, lapCompleted: 5, pct: 0.97, onPitRoad: true, surface: TrackSurface.ApproachingPits))
            .PitStops.Should().Be(1);
        Racing(110, Car(5, lapCompleted: 5, pct: 0.99, onPitRoad: true, surface: TrackSurface.InPitStall));
        var inStall = Racing(130, Car(5, lapCompleted: 5, pct: 0.99, onPitRoad: true, surface: TrackSurface.InPitStall));
        inStall.InPitLane.Should().BeTrue();
        inStall.StintLaps.Should().Be(0, "no pit lane o stint aparece zerado");

        Racing(140, Car(5, lapCompleted: 6, pct: 0.02));
        var later = Racing(400, Car(5, lapCompleted: 9, pct: 0.5));

        later.PitStops.Should().Be(1);
        later.StintLaps.Should().Be(3);
        later.StintSec.Should().Be(260);
        later.TireAgeLaps.Should().Be(3, "20 s parado ≥ 6,4 s: trocou pneus");
    }

    [Fact]
    public void Short_stop_keeps_the_tires()
    {
        Racing(0, Car(5, lapCompleted: 0));
        Racing(95, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.ApproachingPits));
        Racing(100, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.InPitStall));
        Racing(103, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.InPitStall)).Status
            .Should().Be(CarStatus.None, "entrou pelo pit lane, não foi rebocado");
        Racing(110, Car(5, lapCompleted: 5, pct: 0.02));

        var later = Racing(300, Car(5, lapCompleted: 8));
        later.StintLaps.Should().Be(3);
        later.TireAgeLaps.Should().Be(8, "3 s parado: só combustível");
    }

    [Fact]
    public void Compound_change_means_new_tires_even_on_a_short_stop()
    {
        Racing(0, Car(5, lapCompleted: 0, tire: 0));
        Racing(95, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.ApproachingPits, tire: 0));
        Racing(100, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.InPitStall, tire: 0));
        Racing(103, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.InPitStall, tire: 1));
        Racing(110, Car(5, lapCompleted: 5, pct: 0.02, tire: 1));

        Racing(300, Car(5, lapCompleted: 8, tire: 1)).TireAgeLaps.Should().Be(3);
    }

    [Fact]
    public void Off_track_only_after_half_a_second()
    {
        Racing(0, Car(5));
        Racing(10.0, Car(5, surface: TrackSurface.OffTrack)).Status.Should().Be(CarStatus.None);
        Racing(10.4, Car(5, surface: TrackSurface.OffTrack)).Status.Should().Be(CarStatus.None);
        Racing(10.6, Car(5, surface: TrackSurface.OffTrack)).Status.Should().Be(CarStatus.OffTrack);
        Racing(10.7, Car(5)).Status.Should().Be(CarStatus.None);
    }

    [Fact]
    public void Towed_when_it_appears_in_the_stall_without_using_the_pit_lane()
    {
        Racing(0, Car(5, lapCompleted: 3));
        Racing(10, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld)).Status.Should().Be(CarStatus.Disconnected);
        var towed = Racing(40, Car(5, lapCompleted: 3, onPitRoad: true, surface: TrackSurface.InPitStall));
        towed.Status.Should().Be(CarStatus.Towed);

        Racing(90, Car(5, lapCompleted: 4, pct: 0.01)).Status.Should().Be(CarStatus.None, "saiu do pit lane");
    }

    [Fact]
    public void Normal_pit_entry_is_not_a_tow()
    {
        Racing(0, Car(5));
        Racing(10, Car(5, onPitRoad: true, surface: TrackSurface.ApproachingPits));
        Racing(20, Car(5, onPitRoad: true, surface: TrackSurface.InPitStall)).Status.Should().Be(CarStatus.None);
    }

    [Fact]
    public void Garage_in_practice_is_neither_disconnected_nor_towed()
    {
        _session = Session(SessionKind.Practice);
        Feed(0, SessionPhase.Racing, Car(5, surface: TrackSurface.OnTrack));
        Feed(10, SessionPhase.Racing, Car(5, surface: TrackSurface.NotInWorld)).Status.Should().Be(CarStatus.None);
        Feed(60, SessionPhase.Racing, Car(5, onPitRoad: true, surface: TrackSurface.InPitStall))
            .Status.Should().Be(CarStatus.None);
    }

    [Theory]
    [InlineData(RaceFlags.Black | RaceFlags.Blue, TrackSurface.OffTrack, CarStatus.Black)]
    [InlineData(RaceFlags.Repair | RaceFlags.Blue, TrackSurface.OffTrack, CarStatus.Meatball)]
    [InlineData(RaceFlags.Blue, TrackSurface.OffTrack, CarStatus.OffTrack)]
    [InlineData(RaceFlags.Blue, TrackSurface.OnTrack, CarStatus.Blue)]
    [InlineData(RaceFlags.Disqualify, TrackSurface.OnTrack, CarStatus.Black)]
    public void Status_priority(RaceFlags flags, TrackSurface surface, CarStatus expected)
    {
        Racing(0, Car(5, surface: surface, flags: flags));
        Racing(1, Car(5, surface: surface, flags: flags)).Status.Should().Be(expected);
    }

    [Fact]
    public void Stops_before_the_green_do_not_count_and_the_stint_starts_at_the_green()
    {
        Feed(0, SessionPhase.GetInCar, Car(5, onPitRoad: true, surface: TrackSurface.InPitStall));
        Feed(30, SessionPhase.ParadeLaps, Car(5, lapCompleted: 0, pct: 0.3));
        Feed(60, SessionPhase.ParadeLaps, Car(5, lapCompleted: 0, pct: 0.8)).StintLaps.Should().Be(0);
        var green = Racing(100, Car(5, lapCompleted: 1, pct: 0.01));

        green.PitStops.Should().Be(0);
        Racing(250, Car(5, lapCompleted: 2, pct: 0.01)).StintLaps.Should().Be(1);
    }

    [Fact]
    public void Positions_gained_from_the_grid()
    {
        Feed(0, SessionPhase.ParadeLaps, Car(5, classPosition: 5));
        Racing(100, Car(5, classPosition: 5));
        var now = Racing(500, Car(5, classPosition: 3, lapCompleted: 4));

        now.StartClassPosition.Should().Be(5);
        now.PositionsGained.Should().Be(2);
        Racing(600, Car(5, classPosition: 7, lapCompleted: 5)).PositionsGained.Should().Be(-2);
    }

    [Fact]
    public void Joining_mid_race_uses_the_qualifying_result()
    {
        _session = Session(SessionKind.Race, qualify: [new ResultPosition(5, 6, 4)]);
        Racing(1000, Car(5, classPosition: 2, lapCompleted: 10)).PositionsGained.Should().Be(2);
    }

    [Fact]
    public void No_positions_gained_outside_a_race()
    {
        _session = Session(SessionKind.Qualify);
        Feed(0, SessionPhase.Racing, Car(5, classPosition: 3)).PositionsGained.Should().BeNull();
    }

    [Fact]
    public void New_session_or_time_going_back_starts_over()
    {
        Racing(0, Car(5));
        Racing(100, Car(5, onPitRoad: true)).PitStops.Should().Be(1);

        Racing(5, Car(5)).PitStops.Should().Be(0, "o tempo voltou (gravação em loop)");

        Racing(100, Car(5, onPitRoad: true)).PitStops.Should().Be(1);
        _session = Session(SessionKind.Race, sessionNum: 2);
        Racing(101, Car(5, onPitRoad: true)).PitStops.Should().Be(0, "sessão nova");
    }

    [Fact]
    public void Recent_lap_average_needs_three_clean_laps()
    {
        Racing(0, Car(5) with { LastLapSec = 90 });   // já estava lá: não conta
        Racing(100, Car(5, lapCompleted: 1) with { LastLapSec = 88.0 });
        Racing(200, Car(5, lapCompleted: 2) with { LastLapSec = 87.0 });
        Racing(300, Car(5, lapCompleted: 3) with { LastLapSec = 86.0 }).RecentLapAvgSec.Should().BeApproximately(87.0, 1e-9);

        // Volta com pit não entra; a média segue com as 3 últimas limpas.
        Racing(350, Car(5, lapCompleted: 3, onPitRoad: true) with { LastLapSec = 86.0 });
        Racing(420, Car(5, lapCompleted: 4) with { LastLapSec = 120.0 }).RecentLapAvgSec.Should().BeApproximately(87.0, 1e-9);
        Racing(500, Car(5, lapCompleted: 5) with { LastLapSec = 85.0 }).RecentLapAvgSec.Should().BeApproximately(86.0, 1e-9);
    }

    [Fact]
    public void Recent_lap_average_is_null_with_fewer_than_three_laps()
    {
        Racing(0, Car(5));
        Racing(100, Car(5, lapCompleted: 1) with { LastLapSec = 88.0 }).RecentLapAvgSec.Should().BeNull();
    }

    [Fact]
    public void Car_in_the_garage_has_not_left_the_pits_until_it_reaches_the_track()
    {
        // Treino em Winton (2026-11-14): 18 carros na garagem mostravam "0v · 9:08" e "S 0v", com o relógio correndo.
        _session = Session(SessionKind.Practice);
        Feed(0, SessionPhase.Racing, Car(5, surface: TrackSurface.NotInWorld)).HasLeftPits.Should().BeFalse();
        Feed(548, SessionPhase.Racing, Car(5, surface: TrackSurface.NotInWorld)).HasLeftPits.Should().BeFalse("9:08 depois, ainda na garagem");
        Feed(560, SessionPhase.Racing, Car(5, onPitRoad: true, surface: TrackSurface.InPitStall))
            .HasLeftPits.Should().BeFalse("parado no box");
        Feed(570, SessionPhase.Racing, Car(5, onPitRoad: true, surface: TrackSurface.OnTrack))
            .HasLeftPits.Should().BeFalse("ainda no pit lane");

        var out_ = Feed(580, SessionPhase.Racing, Car(5, pct: 0.05));
        out_.HasLeftPits.Should().BeTrue("saiu do pit lane para a pista");
        out_.StintSec.Should().Be(0, "o stint começa na saída do pit lane");

        Feed(900, SessionPhase.Racing, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld))
            .HasLeftPits.Should().BeTrue("acabou de sumir: espera 1 s antes de contar como garagem");
        Feed(901, SessionPhase.Racing, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld))
            .HasLeftPits.Should().BeFalse("voltou para a garagem: \"—\" de novo (decisão de 2026-11-15)");
    }

    [Fact]
    public void Back_to_the_garage_shows_dash_and_the_next_stint_starts_from_zero()
    {
        // Treino: 3 voltas, garagem às 900 s, sai de novo às 1020 s; o stint e o pneu recomeçam do zero.
        _session = Session(SessionKind.Practice);
        Feed(0, SessionPhase.Racing, Car(5, surface: TrackSurface.NotInWorld));
        Feed(10, SessionPhase.Racing, Car(5, onPitRoad: true, surface: TrackSurface.InPitStall));
        Feed(20, SessionPhase.Racing, Car(5, pct: 0.05));
        var before = Feed(890, SessionPhase.Racing, Car(5, lapCompleted: 3, pct: 0.9));
        before.StintLaps.Should().Be(3);
        before.TireAgeLaps.Should().Be(3);

        Feed(900, SessionPhase.Racing, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld));
        Feed(905, SessionPhase.Racing, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld))
            .HasLeftPits.Should().BeFalse("na garagem há 5 s");
        Feed(1000, SessionPhase.Racing, Car(5, lapCompleted: 3, onPitRoad: true, surface: TrackSurface.InPitStall))
            .HasLeftPits.Should().BeFalse("no box, as 3 voltas de antes não contam como saída");
        Feed(1010, SessionPhase.Racing, Car(5, lapCompleted: 3, onPitRoad: true, surface: TrackSurface.OnTrack))
            .HasLeftPits.Should().BeFalse("no pit lane");

        var outAgain = Feed(1020, SessionPhase.Racing, Car(5, lapCompleted: 3, pct: 0.05));
        outAgain.HasLeftPits.Should().BeTrue();
        outAgain.StintLaps.Should().Be(0);
        outAgain.StintSec.Should().Be(0);
        outAgain.TireAgeLaps.Should().Be(0, "fora de corrida, da garagem sai com o jogo do setup");

        var later = Feed(1100, SessionPhase.Racing, Car(5, lapCompleted: 4, pct: 0.06));
        later.StintLaps.Should().Be(1);
        later.StintSec.Should().Be(80);
        later.TireAgeLaps.Should().Be(1);
    }

    [Fact]
    public void Straight_from_the_garage_to_the_track_also_restarts_the_stint()
    {
        _session = Session(SessionKind.Practice);
        Feed(0, SessionPhase.Racing, Car(5, lapCompleted: 2, pct: 0.5));
        Feed(100, SessionPhase.Racing, Car(5, lapCompleted: 2, surface: TrackSurface.NotInWorld));
        Feed(102, SessionPhase.Racing, Car(5, lapCompleted: 2, surface: TrackSurface.NotInWorld)).HasLeftPits.Should().BeFalse();

        var back = Feed(130, SessionPhase.Racing, Car(5, lapCompleted: 2, pct: 0.01));
        back.HasLeftPits.Should().BeTrue();
        back.StintSec.Should().Be(0, "sem passar pelo pit lane, o stint recomeça na volta à pista");
    }

    [Fact]
    public void A_short_blip_out_of_the_world_keeps_the_stint()
    {
        _session = Session(SessionKind.Practice);
        Feed(0, SessionPhase.Racing, Car(5, pct: 0.1));
        Feed(100, SessionPhase.Racing, Car(5, lapCompleted: 1, surface: TrackSurface.NotInWorld));
        Feed(100.5, SessionPhase.Racing, Car(5, lapCompleted: 1, surface: TrackSurface.NotInWorld)).HasLeftPits.Should().BeTrue();

        var after = Feed(100.6, SessionPhase.Racing, Car(5, lapCompleted: 1, pct: 0.2));
        after.HasLeftPits.Should().BeTrue();
        after.StintSec.Should().BeApproximately(100.6, 1e-9, "0,5 s fora do mundo não é garagem: o stint continua");
    }

    [Fact]
    public void Race_pit_stop_is_not_the_garage()
    {
        // Box e pit lane da corrida seguem a regra de sempre: stint zerado no pit lane, sem "—".
        Racing(0, Car(5, lapCompleted: 0));
        Racing(100, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.ApproachingPits)).HasLeftPits.Should().BeTrue();
        var stall = Racing(130, Car(5, lapCompleted: 5, onPitRoad: true, surface: TrackSurface.InPitStall));
        stall.HasLeftPits.Should().BeTrue("o box não é garagem");
        stall.StintLaps.Should().Be(0);
    }

    [Theory]
    // Na corrida, fora do mundo pode ser um reboque: o pneu segue a regra das paradas (≥ 6,4 s parado troca).
    [InlineData(311.9, 3)]   // 1,9 s parado no box: pneus mantidos, como numa parada curta
    [InlineData(317.5, 0)]   // 7,5 s parado no box: pneus trocados
    public void Garage_in_a_race_restarts_the_stint_but_keeps_the_tire_rule(double lastStallFrame, int tireAge)
    {
        Racing(0, Car(5, lapCompleted: 0));
        Racing(300, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld));
        Racing(305, Car(5, lapCompleted: 3, surface: TrackSurface.NotInWorld)).HasLeftPits.Should().BeFalse();
        Racing(310, Car(5, lapCompleted: 3, onPitRoad: true, surface: TrackSurface.InPitStall)).HasLeftPits.Should().BeFalse();
        Racing(lastStallFrame, Car(5, lapCompleted: 3, onPitRoad: true, surface: TrackSurface.InPitStall))
            .HasLeftPits.Should().BeFalse();

        var back = Racing(lastStallFrame + 0.1, Car(5, lapCompleted: 3, pct: 0.02));
        back.HasLeftPits.Should().BeTrue();
        back.StintSec.Should().Be(0);
        back.TireAgeLaps.Should().Be(tireAge);
    }

    [Theory]
    [InlineData(3, null, null)]   // docs/05 §5.9: visto pela primeira vez na garagem com 3 voltas → "—"
    [InlineData(0, 88.1, null)]
    [InlineData(0, null, 87.6)]
    [InlineData(0, null, null)]
    public void Car_first_seen_in_the_garage_has_not_left_even_with_laps(int lapCompleted, double? last, double? best)
    {
        _session = Session(SessionKind.Practice);
        var car = Car(5, lapCompleted: lapCompleted, onPitRoad: false, surface: TrackSurface.NotInWorld)
            with
        { LastLapSec = last, BestLapSec = best };
        Feed(0, SessionPhase.Racing, car).HasLeftPits.Should().BeFalse("na garagem as voltas de antes não contam");
        Feed(5, SessionPhase.Racing, car).HasLeftPits.Should().BeFalse("e continua assim enquanto ela estiver lá");
    }

    [Theory]
    [InlineData(3, null, null, true)]   // já completou voltas antes de o app começar a olhar
    [InlineData(0, 88.1, null, true)]   // tem última volta
    [InlineData(0, null, 87.6, true)]   // tem melhor volta
    [InlineData(0, null, null, false)]
    public void Laps_or_lap_times_mean_the_car_already_went_out(int lapCompleted, double? last, double? best, bool left)
    {
        _session = Session(SessionKind.Practice);
        var car = Car(5, lapCompleted: lapCompleted, onPitRoad: true, surface: TrackSurface.InPitStall)
            with
        { LastLapSec = last, BestLapSec = best };
        Feed(0, SessionPhase.Racing, car).HasLeftPits.Should().Be(left);
    }

    [Fact]
    public void Off_track_counts_as_out_and_a_new_session_starts_over()
    {
        _session = Session(SessionKind.Qualify);
        Feed(0, SessionPhase.Racing, Car(5, surface: TrackSurface.OffTrack)).HasLeftPits.Should().BeTrue("na grama, fora do pit lane");

        _session = Session(SessionKind.Race, sessionNum: 2);
        Feed(10, SessionPhase.GetInCar, Car(5, surface: TrackSurface.NotInWorld))
            .HasLeftPits.Should().BeFalse("a corrida é outra sessão: recomeça");
    }

    [Fact]
    public void Update_does_not_allocate_between_publishes()
    {
        AllocationProbe.FewestBytes(() =>
        {
            var tracker = new RaceTracker(new RaceTrackerOptions { PublishIntervalSec = 1e9 });
            var session = Session(SessionKind.Practice);
            var frames = new List<RaceSnapshot>();
            for (var i = 0; i < 600; i++)
            {
                var surface = i < 300 ? TrackSurface.NotInWorld : TrackSurface.OnTrack;
                var cars = Enumerable.Range(0, 32).Select(idx => Car(idx, surface: surface, pct: i / 600.0)).ToArray();
                frames.Add(Snapshot(i / 60.0, session, SessionPhase.Racing, cars));
            }
            tracker.Update(frames[0]); // a primeira publica (sessão nova)
            return () =>
            {
                for (var i = 1; i < frames.Count; i++)
                    tracker.Update(frames[i]);
            };
        }).Should().Be(0);
    }

    [Fact]
    public void Publishes_at_most_at_the_configured_rate()
    {
        var tracker = new RaceTracker(new RaceTrackerOptions { PublishIntervalSec = 0.1 });
        tracker.Update(Snapshot(0, _session, SessionPhase.Racing, Car(5)) with { Sequence = 1 });
        tracker.Update(Snapshot(0.05, _session, SessionPhase.Racing, Car(5)) with { Sequence = 2 });
        tracker.Current.Sequence.Should().Be(1);
        tracker.Update(Snapshot(0.1, _session, SessionPhase.Racing, Car(5)) with { Sequence = 3 });
        tracker.Current.Sequence.Should().Be(3);
    }
}
