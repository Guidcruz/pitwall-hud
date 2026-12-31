using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Tests;

/// <summary>
/// As contas que o overlay do Combustível fazia fora do Core (auditoria de 2026-11-23, C9; regra 1), com os números de
/// docs/05 §5.1, §5.2 e §5.6 e da tabela do docs/10.
/// </summary>
public class FuelOverlayMathTests
{
    // "Na corrida": total 90, volta 41 com 40% feita, 61,4 L, média 2,84, margem 1 volta, tanque 100.
    private static readonly FuelInputs Racing = new(61.4, 2.84, 41, 0.4, 90, 1, 100);

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(100, 85, 85)] // a série deixa pôr 85 %
    [InlineData(100, 0, 100)] // sem limite informado
    [InlineData(80, 100, 80)]
    public void Usable_capacity_is_the_smaller_of_the_tank_and_the_series_limit(double capacity, double maxAllowed,
        double expected) =>
        FuelCalculator.UsableCapacity(capacity, maxAllowed).Should().Be(expected);

    [Fact]
    public void Laps_in_the_tank_match_the_racing_example()
    {
        // docs/05 §5.1.2: 61,4 L a 2,84 L/v → 21,6 voltas.
        FuelCalculator.LapsInTank(61.4, 2.84)!.Value.Should().BeApproximately(21.6, 0.05);
        // "Combustível baixo": 5,2 L → 1,8 volta.
        FuelCalculator.LapsInTank(5.2, 2.84)!.Value.Should().BeApproximately(1.8, 0.05);
        FuelCalculator.LapsInTank(61.4, null).Should().BeNull("sem consumo não há voltas no tanque");
        FuelCalculator.LapsInTank(61.4, 0).Should().BeNull();
    }

    [Fact]
    public void Low_fuel_needs_few_laps_in_the_tank_and_not_reaching_the_flag()
    {
        // Aviso padrão em 3 voltas (FuelSettings.WarnLapsInTank).
        var low = FuelCalculator.Compute(Racing with { Lap = 59, FuelLiters = 5.2 })!;
        FuelCalculator.IsLow(low.LapsInTank, 3, low.Finishes).Should().BeTrue("1,8 volta e não chega");
        var racing = FuelCalculator.Compute(Racing)!;
        FuelCalculator.IsLow(racing.LapsInTank, 3, racing.Finishes).Should().BeFalse("21,6 voltas");
        FuelCalculator.IsLow(1.8, 3, finishes: true).Should().BeFalse("chega à bandeirada: não é aviso");
        FuelCalculator.IsLow(null, 3, finishes: false).Should().BeFalse("sem consumo, nada a avisar");
        FuelCalculator.IsLow(3.0, 3, finishes: false).Should().BeTrue("o limite conta");
    }

    [Theory]
    [InlineData(61.4, 100, 0.614)]
    [InlineData(120, 100, 1)]
    [InlineData(-1, 100, 0)]
    [InlineData(50, 0, 0)]
    public void Tank_fill_goes_from_zero_to_one(double fuel, double capacity, double expected) =>
        FuelCalculator.TankFill(fuel, capacity).Should().BeApproximately(expected, 1e-9);

    [Fact]
    public void A_stop_puts_in_what_is_missing_when_it_fits()
    {
        // Parar cedo (56) e tarde (61) na corrida do exemplo: falta 82,3 L e cabe; a perda é a de 82,3 L (~47 s).
        var early = FuelStrategy.StopAt(56, Racing, new PitLossParams());
        early.Refuel.Should().BeApproximately(early.Add, 1e-9);
        early.Refuel.Should().BeApproximately(82.3, 0.05);
        early.LossSec.Should().BeApproximately(46.6, 0.05);
        var late = FuelStrategy.StopAt(61, Racing, new PitLossParams());
        late.Refuel.Should().BeApproximately(82.3, 0.05);
    }

    [Fact]
    public void A_stop_puts_in_only_what_fits_in_the_tank()
    {
        // Várias paradas (volta 1, 50 L): na volta 17 o tanque tem 1,72 L e faltam 208,44 L; cabem 98,28 L.
        var inputs = Racing with { Lap = 1, LapPct = 0, FuelLiters = 50 };
        var stop = FuelStrategy.StopAt(17, inputs, new PitLossParams());
        stop.TankAtStop.Should().BeApproximately(1.72, 1e-9);
        stop.Add.Should().BeApproximately(208.44, 1e-9);
        stop.Refuel.Should().BeApproximately(98.28, 1e-9);
        stop.LossSec.Should().BeApproximately(PitStopModel.Loss(98.28, true, new PitLossParams()), 1e-9);
    }

    [Fact]
    public void Last_lap_fuel_skips_partial_laps_and_refuels()
    {
        new LapHistory([new LapRecord(5, 2.85, 92, LapFlags.None)]).LastLapFuel.Should().Be(2.85);
        new LapHistory([new LapRecord(5, 2.97, 99, LapFlags.OffTrack)]).LastLapFuel.Should().Be(2.97,
            "saída de pista não tira o número da última volta");
        new LapHistory([new LapRecord(5, 2.85, 92, LapFlags.None), new LapRecord(6, 1.1, 60, LapFlags.Partial)])
            .LastLapFuel.Should().BeNull("a última volta não foi acompanhada do início");
        new LapHistory([new LapRecord(6, -40, 140, LapFlags.Refuel | LapFlags.Pit)]).LastLapFuel.Should().BeNull();
        LapHistory.Empty.LastLapFuel.Should().BeNull();
    }

    [Fact]
    public void Race_laps_by_laps_are_the_total()
    {
        var snap = Race(SessionPhase.Racing, isTimed: false, totalLaps: 90);
        LapsRemaining.RaceLaps(snap, TrackingSnapshot.Empty, 100).Should().Be((90.0, false));
    }

    [Fact]
    public void Race_laps_outside_a_race_do_not_exist()
    {
        var race = Race(SessionPhase.Racing, isTimed: false, totalLaps: 90);
        var practice = race with { Session = race.Session with { Kind = SessionKind.Practice } };
        LapsRemaining.RaceLaps(practice, TrackingSnapshot.Empty, 100).Should().BeNull();
    }

    [Fact]
    public void Race_laps_by_time_are_an_estimate()
    {
        // docs/05 §5.2: líder em 20,5 voltas, ritmo 100 s, 600 s restantes; você em 19,3 → 6,7 voltas, ou seja, o
        // total equivalente 20 + 6,7 − 0,7 = 26 voltas, estimado.
        var me = TestData.Car(2, position: 2, classPosition: 2, lapCompleted: 19, pct: 0.3);
        var leader = TestData.Car(1, position: 1, classPosition: 1, lapCompleted: 20, pct: 0.5);
        var snap = Race(SessionPhase.Racing, isTimed: true, totalLaps: null, me, leader) with
        {
            State = new SessionState(1, SessionPhase.Racing, RaceFlags.Green, 600, null, null, false),
            Player = TestData.Player with { Lap = 20, LapCompleted = 19, LapDistPct = 0.3 },
        };
        var laps = LapsRemaining.RaceLaps(snap, TrackingSnapshot.Empty, 100);
        laps!.Value.Total.Should().BeApproximately(26, 1e-9);
        laps.Value.Estimated.Should().BeTrue();
    }

    [Fact]
    public void Race_laps_by_time_on_the_grid_use_the_whole_duration()
    {
        // No grid: a duração inteira (3600 s) no ritmo de referência (100 s) → 36 voltas, estimado.
        var grid = Race(SessionPhase.GetInCar, isTimed: true, totalLaps: null, TestData.Car(1));
        var snap = grid with { Session = grid.Session with { TotalTimeSec = 3600 } };
        LapsRemaining.RaceLaps(snap, TrackingSnapshot.Empty, 100).Should().Be((36.0, true));
        LapsRemaining.RaceLaps(snap, TrackingSnapshot.Empty, null).Should().BeNull("sem ritmo não dá para estimar");
    }

    // docs/10 › Posição após o pit: gap 12,46 em P6, rivais [0; 1,902; 5,33; 8,019; 11,204; 13,381; 19,77; 55,115].
    private static readonly double[] RivalGaps = [0, 1.902, 5.33, 8.019, 11.204, 13.381, 19.77, 55.115];

    [Fact]
    public void Class_standing_feeds_the_projection_with_the_docs_example()
    {
        const int me = 10;
        var rows = new List<StandingsRow>();
        for (var i = 0; i < RivalGaps.Length; i++)
        {
            var position = i < 5 ? i + 1 : i + 2; // você em P6, no meio deles
            rows.Add(Row(i + 1, position, new GapInfo(i == 0, RivalGaps[i], 0, null, 0)));
        }
        rows.Insert(5, Row(me, 6, new GapInfo(false, 12.46, 0, null, 0)));
        rows.Add(Row(20, 10, new GapInfo(false, 80, 1, null, 0))); // uma volta atrás
        rows.Add(Row(21, 11, new GapInfo(false, null, 0, null, 0))); // sem gap
        var standings = new Standings(0, [new ClassStandings(TestData.Gt3, 0, rows)]);

        var standing = PitStopModel.ClassStanding(standings, me)!.Value;
        standing.MyGap.Should().Be(12.46);
        standing.MyPosition.Should().Be(6);
        standing.Rivals.Select(r => r.Gap).Should().Equal([.. RivalGaps, double.PositiveInfinity, double.PositiveInfinity]);

        // ~47 s parado → P9 (−3), como o Combustível mostra.
        var loss = PitStopModel.Loss(82.3, true, new PitLossParams());
        var projection = PitStopModel.Project(standing.MyGap, standing.MyPosition, standing.Rivals, loss);
        projection.Position.Should().Be(9);
        projection.Delta.Should().Be(3);
    }

    [Fact]
    public void Class_standing_looks_in_your_class_only()
    {
        var gtp = new ClassStandings(TestData.Gtp, 0, [Row(1, 1, new GapInfo(true, 0, 0, null, 0))]);
        var gt3 = new ClassStandings(TestData.Gt3, 0,
        [
            Row(2, 1, new GapInfo(true, 0, 0, null, 0)),
            Row(3, 2, new GapInfo(false, 4.5, 0, null, 0)),
        ]);
        var standing = PitStopModel.ClassStanding(new Standings(0, [gtp, gt3]), 3)!.Value;
        standing.MyGap.Should().Be(4.5);
        standing.MyPosition.Should().Be(2);
        standing.Rivals.Should().Equal([(2, 0.0)]);
    }

    [Fact]
    public void Class_standing_without_you_or_your_position_is_null()
    {
        var rows = new[] { Row(1, 1, new GapInfo(true, 0, 0, null, 0)), Row(2, 0, new GapInfo(false, null, 0, null, 0)) };
        var standings = new Standings(0, [new ClassStandings(TestData.Gt3, 0, rows)]);
        PitStopModel.ClassStanding(standings, 9).Should().BeNull("você não está na tabela");
        PitStopModel.ClassStanding(standings, 2).Should().BeNull("ainda sem posição");
    }

    private static StandingsRow Row(int carIdx, int classPosition, GapInfo gap) =>
        new(TestData.Car(carIdx, position: classPosition, classPosition: classPosition), gap, null, false, null);

    private static RaceSnapshot Race(SessionPhase phase, bool isTimed, int? totalLaps, params CarState[] cars)
    {
        var session = TestData.Session() with { IsTimed = isTimed, TotalLaps = totalLaps };
        return TestData.Snapshot(0, session, phase, cars);
    }
}
