using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class PlayerLapTrackerTests
{
    private readonly PlayerLapTracker _tracker = new();
    private SessionInfo _session = Session(SessionKind.Race);
    private double _time;

    /// <summary>Um frame, <paramref name="dt"/> segundos depois do anterior: volta completada, combustível e situação.</summary>
    private void Frame(int lapCompleted, double fuel, bool pit = false, bool offTrack = false,
        RaceFlags flags = RaceFlags.Green, SessionPhase phase = SessionPhase.Racing, bool inCar = true, double dt = 1,
        double pct = 0, double? litersPerHour = null)
    {
        _time += dt;
        var car = Car(1, lapCompleted: lapCompleted, pct: pct, onPitRoad: pit,
            surface: offTrack ? TrackSurface.OffTrack : TrackSurface.OnTrack);
        var snap = Snapshot(_time, _session, phase, car);
        snap = snap with
        {
            Player = snap.Player with
            {
                LapCompleted = lapCompleted,
                FuelLiters = fuel,
                IsOnTrack = inCar,
                LapDistPct = pct,
                FuelUseLitersPerHour = litersPerHour,
            },
            State = snap.State with { Flags = flags },
        };
        _tracker.Update(snap);
    }

    /// <summary>Volta limpa: começa em <paramref name="lap"/> com <paramref name="fuel"/> e gasta <paramref name="used"/>.</summary>
    private void CleanLap(int lap, double fuel, double used)
    {
        Frame(lap, fuel);
        Frame(lap, fuel - used / 2);
        Frame(lap + 1, fuel - used);
    }

    /// <summary>Fora da pista por <paramref name="seconds"/>, em quadros de 0,1 s.</summary>
    private void OffTrack(int lap, double fuel, double seconds)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 0.1)
            Frame(lap, fuel, offTrack: true, dt: 0.1);
        Frame(lap, fuel, dt: 0.1);
    }

    [Fact]
    public void Measures_fuel_per_lap_and_skips_the_partial_and_first_laps()
    {
        Frame(0, 100);            // começa no meio: parcial
        Frame(1, 97);             // fecha a parcial (e é a 1ª volta da corrida)
        Frame(1, 96);
        Frame(2, 94.1);           // volta 2: 97 − 94,1 = 2,9
        Frame(3, 91.3);           // volta 3: 2,8

        var h = _tracker.Current;
        h.Laps.Select(l => l.Lap).Should().Equal(1, 2, 3);
        h.Laps[0].Flags.Should().HaveFlag(LapFlags.Partial).And.HaveFlag(LapFlags.FirstLap);
        h.Laps[1].FuelUsed.Should().BeApproximately(2.9, 1e-9);
        h.Laps[1].Valid.Should().BeTrue();
        h.AverageFuel(5, ignoreAtypical: true).Should().BeApproximately(2.85, 1e-9);
        h.ValidCount.Should().Be(2);
    }

    [Fact]
    public void Atypical_laps_are_flagged()
    {
        Frame(4, 100);
        Frame(5, 97);                                       // parcial
        Frame(5, 96, pit: true); Frame(6, 94);              // pit
        Frame(6, 93, flags: RaceFlags.Caution); Frame(7, 91);   // safety car
        OffTrack(7, 90, seconds: 1.5); Frame(8, 87);        // 1,5 s fora da pista
        Frame(8, 86); Frame(8, 99); Frame(9, 97);           // reabasteceu
        Frame(9, 96); Frame(10, 94.2);                      // limpa

        var laps = _tracker.Current.Laps;
        laps.Single(l => l.Lap == 6).Flags.Should().HaveFlag(LapFlags.Pit);
        laps.Single(l => l.Lap == 7).Flags.Should().HaveFlag(LapFlags.Caution);
        laps.Single(l => l.Lap == 8).Flags.Should().HaveFlag(LapFlags.OffTrack);
        laps.Single(l => l.Lap == 9).Flags.Should().HaveFlag(LapFlags.Refuel);
        laps.Single(l => l.Lap == 10).Valid.Should().BeTrue();
        _tracker.Current.AverageFuel(5, true).Should().BeApproximately(2.8, 1e-9);
    }

    [Fact]
    public void Short_off_track_and_local_yellow_do_not_invalidate_the_lap()
    {
        // Oulton Park, volta 4: 0,8 s fora da pista; volta 3: amarela local. As duas valem.
        Frame(2, 103.08);
        Frame(3, 103.08);
        Frame(3, 101.5, flags: RaceFlags.Yellow);
        Frame(3, 101.0, flags: RaceFlags.YellowWaving);
        Frame(4, 100.295);                                  // volta 3: 2,785
        OffTrack(4, 98.4, seconds: 0.8);
        Frame(5, 97.364);                                   // volta 4: 2,931

        var laps = _tracker.Current.Laps;
        laps.Single(l => l.Lap == 4).Valid.Should().BeTrue();
        laps.Single(l => l.Lap == 5).Valid.Should().BeTrue();
        _tracker.Current.AverageFuel(5, ignoreAtypical: true).Should().BeApproximately(2.858, 0.0005);
    }

    [Fact]
    public void Off_track_time_adds_up_during_the_lap()
    {
        // Duas saídas de 0,6 s na mesma volta somam 1,2 s, acima de 1 s (como a volta 6 de Oulton: 1,2 s + 0,1 s).
        Frame(5, 94.52);
        Frame(6, 94.52);
        OffTrack(6, 94.4, seconds: 0.6);
        OffTrack(6, 94.3, seconds: 0.6);
        Frame(7, 91.74);
        _tracker.Current.Last!.Flags.Should().HaveFlag(LapFlags.OffTrack);
    }

    [Fact]
    public void A_slow_refuel_is_caught()
    {
        // O jogo sobe ~0,04 L por quadro no reabastecimento: comparar quadro a quadro com 0,3 L nunca pegava.
        Frame(1, 52.0);
        Frame(2, 51.3);
        for (var fuel = 51.3; fuel < 101.3; fuel += 0.05)
            Frame(2, fuel, pit: true, dt: 1 / 60.0);
        Frame(3, 100.5);

        var last = _tracker.Current.Last!;
        last.Flags.Should().HaveFlag(LapFlags.Refuel);
        last.Measured.Should().BeFalse();
    }

    [Fact]
    public void Measured_laps_are_the_estimate_without_valid_laps()
    {
        // Oulton Park, voltas 3 a 7 da corrida: 2,785 · 2,931 · 2,844 · 2,781 · 2,975, todas com mais de 1 s fora da
        // pista aqui. Nenhuma válida; as cinco medidas dão 2,863.
        double[] used = [2.785, 2.931, 2.844, 2.781, 2.975];
        var fuel = 103.08;
        Frame(2, fuel);
        Frame(3, fuel);
        for (var i = 0; i < used.Length; i++)
        {
            OffTrack(3 + i, fuel - 1, seconds: 1.5);
            fuel -= used[i];
            Frame(4 + i, fuel);
        }

        var h = _tracker.Current;
        h.ValidCount.Should().Be(0);
        h.AverageFuel(5, ignoreAtypical: true).Should().BeNull();
        h.MeasuredAverageFuel(5).Should().BeApproximately(2.8632, 1e-4);
        h.MeasuredAverageFuel(3).Should().BeApproximately((2.844 + 2.781 + 2.975) / 3, 1e-9);
    }

    [Fact]
    public void Pit_refuel_partial_first_and_formation_laps_are_not_measured()
    {
        new LapRecord(1, 2.8, 90, LapFlags.OffTrack | LapFlags.Caution | LapFlags.Outlier).Measured.Should().BeTrue();
        foreach (var flag in new[] { LapFlags.Pit, LapFlags.Refuel, LapFlags.Partial, LapFlags.FirstLap, LapFlags.Formation })
            new LapRecord(1, 2.8, 90, flag).Measured.Should().BeFalse();
        new LapRecord(1, -51.8, 172, LapFlags.None).Measured.Should().BeFalse();
    }

    [Fact]
    public void Current_lap_estimate_ignores_the_instant_liters_per_hour()
    {
        // Volta 4 de Oulton: começa com 100,30 L. O L/h do jogo vai de 0 a 150 e fazia a média pular de 0 a 4,3.
        Frame(2, 103.08);
        Frame(3, 100.30);
        Frame(3, 99.97, pct: 0.12, litersPerHour: 149.4);
        _tracker.LapEstimate.Should().BeNull("antes dos 25 % da primeira volta não há estimativa");

        Frame(3, 99.600, pct: 0.2521, litersPerHour: 149.6);
        _tracker.LapEstimate.Should().BeApproximately(2.777, 0.001);
        Frame(3, 98.912, pct: 0.5010, litersPerHour: 149.4);
        _tracker.LapEstimate.Should().BeApproximately(2.770, 0.001);

        // Na frenagem o L/h ia a 0 e a 70,8 (a média ia a "—" e a 2,03); a estimativa fica entre 2,86 e 2,97.
        (double Pct, double Fuel, double Lph)[] braking =
        [
            (0.7599, 98.046, 148.0), (0.7682, 98.035, 0), (0.7752, 98.033, 0), (0.7974, 98.012, 147.3),
            (0.8091, 97.965, 0), (0.8152, 97.963, 70.8), (0.8276, 97.919, 130.3), (0.8709, 97.770, 149.3),
        ];
        double? previous = null;
        foreach (var (pct, fuel, lph) in braking)
        {
            Frame(3, fuel, pct: pct, litersPerHour: lph);
            var estimate = _tracker.LapEstimate!.Value;
            estimate.Should().BeInRange(2.86, 2.97);
            if (previous is { } p)
                Math.Abs(estimate - p).Should().BeLessThan(0.06);
            previous = estimate;
        }

        // Fechou a volta (2,931): vale a volta inteira até a próxima passar dos 25 %.
        Frame(4, 97.369, pct: 0.0005);
        _tracker.LapEstimate.Should().BeApproximately(2.931, 1e-9);
        Frame(4, 97.0, pct: 0.15);
        _tracker.LapEstimate.Should().BeApproximately(2.931, 1e-9);
        Frame(4, 96.6, pct: 0.27);
        _tracker.LapEstimate.Should().BeApproximately(0.769 / 0.27, 1e-9);
    }

    [Fact]
    public void Pit_and_refuel_laps_do_not_feed_the_estimate()
    {
        Frame(2, 50);
        Frame(3, 50);
        Frame(3, 49, pct: 0.3);
        var before = _tracker.LapEstimate;
        Frame(3, 48.9, pit: true, pct: 0.31);
        Frame(3, 48.5, pct: 0.5);
        _tracker.LapEstimate.Should().Be(before, "a volta passou pelo pit lane");
        Frame(4, 47, pct: 0.001);
        _tracker.LapEstimate.Should().Be(before, "a volta pelo pit lane não é uma volta medida");

        _session = Session(SessionKind.Race, sessionNum: 2);
        Frame(0, 100);
        _tracker.LapEstimate.Should().BeNull("sessão nova");
    }

    [Fact]
    public void Frames_inside_a_lap_do_not_allocate()
    {
        // Um rastreador novo a cada tentativa da medição, com os mesmos quadros do Frame (o de 1 s e o de 2 s aquecem).
        PlayerLapTracker tracker = null!;
        AllocationProbe.FewestBytes(() =>
        {
            tracker = new PlayerLapTracker();
            tracker.Update(At(1, lap: 2, fuel: 50, pct: 0));
            tracker.Update(At(2, lap: 3, fuel: 50, pct: 0));
            var frames = new List<RaceSnapshot>();
            for (var i = 1; i <= 600; i++)
            {
                var pct = 0.2 + i * 0.001;
                frames.Add(At(2 + i / 60.0, lap: 3, fuel: 50 - pct * 2.8, pct, i % 100 < 5 ? TrackSurface.OffTrack : TrackSurface.OnTrack));
            }
            return () =>
            {
                foreach (var frame in frames)
                    tracker.Update(frame);
            };
        }).Should().Be(0);
        tracker.LapEstimate.Should().BeApproximately(2.8, 1e-9);

        RaceSnapshot At(double time, int lap, double fuel, double pct, TrackSurface surface = TrackSurface.OnTrack)
        {
            var snap = Snapshot(time, _session, SessionPhase.Racing, Car(1, lapCompleted: lap, pct: pct, surface: surface));
            return snap with { Player = snap.Player with { LapCompleted = lap, FuelLiters = fuel, IsOnTrack = true, LapDistPct = pct } };
        }
    }

    [Fact]
    public void Formation_lap_does_not_count()
    {
        Frame(0, 100, phase: SessionPhase.ParadeLaps);
        Frame(0, 99, phase: SessionPhase.ParadeLaps);
        Frame(1, 98, phase: SessionPhase.Racing);
        _tracker.Current.Laps.Single().Flags.Should().HaveFlag(LapFlags.Partial);
    }

    [Fact]
    public void Outlier_consumption_is_flagged_after_three_valid_laps()
    {
        Frame(4, 100);
        CleanLap(5, 100, 2.8);
        CleanLap(6, 97.2, 2.9);
        CleanLap(7, 94.3, 2.8);
        CleanLap(8, 91.5, 2.85);
        CleanLap(9, 88.65, 4.0);   // +40%

        var last = _tracker.Current.Last!;
        last.Flags.Should().HaveFlag(LapFlags.Outlier);
        _tracker.Current.AverageFuel(10, ignoreAtypical: true).Should().BeApproximately(2.8375, 1e-9);
        _tracker.Current.AverageFuel(10, ignoreAtypical: false).Should().BeGreaterThan(3.0);
    }

    [Fact]
    public void Leaving_the_car_invalidates_the_lap_in_progress()
    {
        Frame(4, 100);
        CleanLap(5, 100, 2.8);
        Frame(6, 96, inCar: false);
        Frame(6, 96);
        Frame(7, 93);
        _tracker.Current.Last!.Flags.Should().HaveFlag(LapFlags.Partial);
    }

    [Fact]
    public void Practice_has_no_first_lap_rule_and_new_session_resets()
    {
        _session = Session(SessionKind.Practice);
        Frame(0, 50);
        CleanLap(0, 50, 2.5);
        _tracker.Current.Last!.Flags.Should().NotHaveFlag(LapFlags.FirstLap);

        _session = Session(SessionKind.Race, sessionNum: 2);
        Frame(0, 100);
        _tracker.Current.Laps.Should().BeEmpty();
    }

    [Fact]
    public void Average_lap_time_from_valid_laps()
    {
        Frame(4, 100);
        CleanLap(5, 100, 2.8);   // 2 s de SessionTime
        CleanLap(6, 97.2, 2.8);  // 3 s (o frame inicial repete a volta)
        _tracker.Current.AverageLapTime().Should().BeApproximately(2.5, 1e-9);
    }
}
