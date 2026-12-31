using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>
/// Grid e largada com os números de uma corrida de verdade (MX-5 em Oulton Park, 12 min, 12 carros; gravação de
/// 2026-10-09): no grid o jogo conta o tempo até a largada e ninguém tem posição.
/// </summary>
public class RaceStartTests
{
    private static SessionInfo Race(bool timed = true) => Session(SessionKind.Race) with
    {
        IsTimed = timed,
        TotalTimeSec = timed ? 720 : null,
        TotalLaps = timed ? null : 10,
    };

    private static RaceSnapshot At(SessionPhase phase, double? remaining, SessionInfo? session = null, params CarState[] cars)
    {
        var s = Snapshot(100, session ?? Race(), phase, cars.Length > 0 ? cars : [Car(1, position: 0, classPosition: 0)]);
        return s with { State = s.State with { TimeRemainingSec = remaining } };
    }

    [Theory]
    [InlineData(SessionPhase.GetInCar, 66.0, 720.0)]   // contagem para a largada, não tempo de corrida
    [InlineData(SessionPhase.Warmup, null, 720.0)]     // o jogo não informa nada no aquecimento
    [InlineData(SessionPhase.ParadeLaps, 30.0, 720.0)]
    [InlineData(SessionPhase.Racing, 699.0, 699.0)]
    [InlineData(SessionPhase.Checkered, 106.2, 0.0)]   // depois da bandeirada o jogo conta outra coisa
    [InlineData(SessionPhase.CoolDown, 888.4, 0.0)]
    public void Session_clock_is_the_race_clock(SessionPhase phase, double? raw, double expected)
    {
        SessionClock.Remaining(At(phase, raw)).Should().Be(expected);
    }

    [Fact]
    public void Lap_race_has_no_clock_before_the_start()
    {
        SessionClock.Remaining(At(SessionPhase.GetInCar, 66, Race(timed: false))).Should().BeNull();
    }

    [Fact]
    public void Timed_race_laps_are_estimated_on_the_grid()
    {
        // 12 min com ~66 s de volta: o líder faz 11 voltas (foram 11 na corrida de verdade). Ninguém tem posição ainda.
        var grid = At(SessionPhase.GetInCar, 66);
        LapsRemaining.TimedForPlayer(grid, TrackingSnapshot.Empty, 66).Should().Be(11);
        LapsRemaining.TimedForPlayer(grid, TrackingSnapshot.Empty, null).Should().BeNull();
    }

    [Fact]
    public void Standings_follow_the_grid_before_the_start()
    {
        // Classificação: #2, #1, #5, você (#8); no grid todos com posição 0.
        var session = Race() with
        {
            QualifyResults = [new(2, 1, 1), new(1, 2, 2), new(5, 3, 3), new(8, 4, 4)],
        };
        var cars = new[] { 1, 2, 5, 8 }.Select(i => Car(i, position: 0, classPosition: 0)).ToArray();
        var standings = StandingsBuilder.Build(At(SessionPhase.GetInCar, 66, session, cars), TrackingSnapshot.Empty);
        var rows = standings.Classes.Single().Rows;
        rows.Select(r => r.Car.CarIdx).Should().Equal(2, 1, 5, 8);
        // ±iR segue a mesma ordem: com iRatings iguais, quem larga na frente ganha.
        rows[0].IRatingDelta.Should().BeGreaterThan(0);
        rows[^1].IRatingDelta.Should().BeLessThan(0);
    }

    [Fact]
    public void Cars_with_a_live_position_come_first()
    {
        var session = Race() with { QualifyResults = [new(2, 1, 1), new(1, 2, 2), new(5, 3, 3)] };
        CarState[] cars = [Car(1, position: 1, classPosition: 1), Car(2, position: 0, classPosition: 0), Car(5, position: 2, classPosition: 2)];
        var rows = StandingsBuilder.Build(At(SessionPhase.Racing, 600, session, cars), TrackingSnapshot.Empty).Classes.Single().Rows;
        rows.Select(r => r.Car.CarIdx).Should().Equal(1, 5, 2);
    }
}
