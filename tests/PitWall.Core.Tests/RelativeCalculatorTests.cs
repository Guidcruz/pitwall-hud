using PitWall.Core.Calc;
using PitWall.Core.Model;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class RelativeCalculatorTests
{
    private static CarState At(int idx, double pct, double? est = null, int laps = 10, CarClass? cls = null,
        bool pit = false, TrackSurface surface = TrackSurface.OnTrack, double? best = null) =>
        Car(idx, lapCompleted: laps, pct: pct, onPitRoad: pit, surface: surface, cls: cls)
            with
        { EstTimeSec = est, BestLapSec = best };

    private static RaceSnapshot Snap(params CarState[] cars) =>
        Snapshot(500, Session(), SessionPhase.Racing, cars) with { PlayerCarIdx = cars[0].CarIdx };

    [Fact]
    public void Wraps_around_the_start_finish_line()
    {
        // docs/10: carros em 0,98 e 0,02 com você em 0,01 → 0,02 à frente; 0,98 atrás.
        var me = At(1, 0.01, est: 1.2, best: 120);
        var r = RelativeCalculator.Compute(Snap(me, At(2, 0.02, est: 2.4), At(3, 0.98, est: 117.6)), new RelativeOptions());

        r.Entries.Select(e => e.Car.CarIdx).Should().Equal(2, 1, 3);
        var ahead = r.Entries[0];
        ahead.Distance.Should().BeApproximately(0.01, 1e-9);
        ahead.GapSec.Should().BeApproximately(1.2, 1e-9);
        var behind = r.Entries[2];
        behind.Distance.Should().BeApproximately(-0.03, 1e-9);
        behind.GapSec.Should().BeApproximately(-3.6, 1e-9, "117,6 − 1,2 = 116,4 → menos uma volta de 120 s");
    }

    [Fact]
    public void Car_ahead_that_already_crossed_the_line()
    {
        var me = At(1, 0.98, est: 117.6, best: 120);
        var car = At(2, 0.02, est: 2.4, laps: 11);
        var e = RelativeCalculator.Entry(car, me, 120);
        e.Distance.Should().BeApproximately(0.04, 1e-9);
        e.GapSec.Should().BeApproximately(4.8, 1e-9);
        e.LapDelta.Should().BeApproximately(0.04, 1e-9, "mesma volta, só cruzou a linha antes");
    }

    [Fact]
    public void Without_est_time_uses_the_reference_lap()
    {
        var e = RelativeCalculator.Entry(At(2, 0.55), At(1, 0.50), 120);
        e.GapSec.Should().BeApproximately(6.0, 1e-9);
    }

    [Fact]
    public void Lap_colors()
    {
        var me = At(1, 0.50, laps: 10);
        RelativeCalculator.Entry(At(2, 0.52, laps: 11), me, 120).LapsAhead.Should().BeTrue("uma volta à frente");
        RelativeCalculator.Entry(At(3, 0.40, laps: 9), me, 120).LapsBehind.Should().BeTrue("uma volta atrás");
        var same = RelativeCalculator.Entry(At(4, 0.60, laps: 10), me, 120);
        same.LapsAhead.Should().BeFalse();
        same.LapsBehind.Should().BeFalse();
    }

    [Fact]
    public void Takes_the_nearest_n_on_each_side()
    {
        var me = At(1, 0.50);
        var cars = new[] { me, At(2, 0.51), At(3, 0.52), At(4, 0.53), At(5, 0.60), At(6, 0.49), At(7, 0.45), At(8, 0.30) };
        var r = RelativeCalculator.Compute(Snap(cars), new RelativeOptions { Ahead = 2, Behind = 2 });
        r.Entries.Select(e => e.Car.CarIdx).Should().Equal(3, 2, 1, 6, 7);
        r.Entries.Single(e => e.IsPlayer).Car.CarIdx.Should().Be(1);
    }

    [Fact]
    public void Filters_pit_and_disconnected_cars()
    {
        var me = At(1, 0.50);
        var cars = new[] { me, At(2, 0.51, pit: true), At(3, 0.52, surface: TrackSurface.NotInWorld), At(4, 0.53) };
        RelativeCalculator.Compute(Snap(cars), new RelativeOptions { ShowPitCars = false })
            .Entries.Select(e => e.Car.CarIdx).Should().Equal(4, 1);
        RelativeCalculator.Compute(Snap(cars), new RelativeOptions { ShowPitCars = true, HideDisconnected = false })
            .Entries.Select(e => e.Car.CarIdx).Should().Equal(4, 3, 2, 1);
    }

    [Fact]
    public void Warns_about_a_faster_class_car_close_behind()
    {
        var me = At(1, 0.50, est: 60, best: 88.0, cls: Gt3);
        var gtp = At(2, 0.485, est: 57.9, best: 75.1, cls: Gtp);
        var r = RelativeCalculator.Compute(Snap(me, gtp), new RelativeOptions { FasterClassWarningSec = 3 });

        r.FasterClass.Should().NotBeNull();
        r.FasterClass!.Car.CarIdx.Should().Be(2);
        r.FasterClass.GapSec.Should().BeApproximately(2.1, 1e-9);
        r.FasterClass.GainPerLapSec.Should().BeApproximately(12.9, 1e-9);
    }

    [Fact]
    public void No_warning_when_too_far_same_class_or_lapped()
    {
        var me = At(1, 0.50, est: 60, best: 88.0, cls: Gt3);
        RelativeCalculator.Compute(Snap(me, At(2, 0.45, est: 54, best: 75, cls: Gtp)), new RelativeOptions())
            .FasterClass.Should().BeNull("6 s atrás é mais que 3 s");
        RelativeCalculator.Compute(Snap(me, At(2, 0.49, est: 59, best: 80, cls: Gt3)), new RelativeOptions())
            .FasterClass.Should().BeNull("mesma classe");
        RelativeCalculator.Compute(Snap(me, At(2, 0.49, est: 59, best: 75, laps: 9, cls: Gtp)), new RelativeOptions())
            .FasterClass.Should().BeNull("está uma volta atrás de você");
    }

    [Fact]
    public void Player_not_on_track_gives_nothing()
    {
        var r = RelativeCalculator.Compute(Snap(At(1, -1), At(2, 0.5)), new RelativeOptions());
        r.Entries.Should().BeEmpty();
        RelativeCalculator.EmptySlots(r.Entries, 4, 4).Should().Be((0, 0), "sem você, nenhuma linha vazia");
    }

    [Fact]
    public void Lap_colors_only_in_a_race()
    {
        // Treino em Winton (2026-11-14): quem tinha mais voltas completadas aparecia vermelho, ou seja, todos.
        var me = At(1, 0.50, laps: 2);
        var ahead = RelativeCalculator.Entry(At(2, 0.52, laps: 14), me, 120);
        var behind = RelativeCalculator.Entry(At(3, 0.40, laps: 0), me, 120);
        var practice = new TableSessionRules(RaceSession: false, HasRating: true);

        ahead.LapColor(practice).Should().Be(RelativeLapColor.Same, "treino: todos na cor normal");
        behind.LapColor(practice).Should().Be(RelativeLapColor.Same);
        ahead.LapColor(TableSessionRules.All).Should().Be(RelativeLapColor.LapsAhead, "em corrida continua vermelho");
        behind.LapColor(TableSessionRules.All).Should().Be(RelativeLapColor.LapsBehind, "e azul");
        RelativeCalculator.Entry(At(4, 0.60, laps: 2), me, 120).LapColor(TableSessionRules.All)
            .Should().Be(RelativeLapColor.Same);
    }

    [Theory]
    // A sequência de Oulton Park (2026-11-14), com 4 à frente e 4 atrás: o overlay mostrou 4+1, 4+2, 3+4 e 1+4.
    [InlineData(4, 1, 0, 3)]
    [InlineData(4, 2, 0, 2)]
    [InlineData(3, 4, 1, 0)]
    [InlineData(1, 4, 3, 0)]
    [InlineData(4, 4, 0, 0)]
    [InlineData(0, 0, 4, 4)]
    public void Empty_rows_keep_the_height_and_your_line_in_place(int carsAhead, int carsBehind, int above, int below)
    {
        var cars = new List<CarState> { At(1, 0.50) };
        for (var i = 0; i < carsAhead; i++)
            cars.Add(At(10 + i, 0.51 + i * 0.01));
        for (var i = 0; i < carsBehind; i++)
            cars.Add(At(20 + i, 0.49 - i * 0.01));
        var r = RelativeCalculator.Compute(Snap([.. cars]), new RelativeOptions { Ahead = 4, Behind = 4 });

        var slots = RelativeCalculator.EmptySlots(r.Entries, 4, 4);

        slots.Should().Be((above, below));
        (slots.Above + r.Entries.Count + slots.Below).Should().Be(9, "à frente + você + atrás");
        (slots.Above + r.Entries.ToList().FindIndex(e => e.IsPlayer)).Should().Be(4, "sua linha é sempre a 5ª");
    }

    [Fact]
    public void Empty_rows_and_lap_colors_do_not_allocate()
    {
        var sum = 0;
        AllocationProbe.FewestBytes(() =>
        {
            var me = At(1, 0.50);
            var r = RelativeCalculator.Compute(Snap(me, At(2, 0.51, laps: 11), At(3, 0.49)), new RelativeOptions());
            var practice = new TableSessionRules(false, true);
            // Aquece (JIT e estáticos) fora do trecho medido, como no teste do RaceTracker.
            _ = RelativeCalculator.EmptySlots(r.Entries, 3, 3);
            _ = r.Entries[0].LapColor(practice);
            return () =>
            {
                for (var i = 0; i < 10_000; i++)
                {
                    var (above, below) = RelativeCalculator.EmptySlots(r.Entries, 3, 3);
                    sum += above + below + (int)r.Entries[0].LapColor(i % 2 == 0 ? practice : TableSessionRules.All);
                }
            };
        }).Should().Be(0);
        sum.Should().BeGreaterThan(0);
    }
}
