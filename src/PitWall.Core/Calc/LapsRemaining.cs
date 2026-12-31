using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Calc;

/// <summary>Voltas restantes em corrida por tempo (docs/05 §5.2). Sempre estimativa: mostrar com "~".</summary>
public static class LapsRemaining
{
    /// <summary>
    /// Voltas que você ainda vai fazer, contando o que falta da atual. O líder termina a volta em que o tempo acaba;
    /// você termina na primeira vez que cruzar a linha depois dele (no mesmo ritmo).
    /// </summary>
    /// <param name="leaderProgress">Voltas completas + fração do líder geral.</param>
    /// <param name="playerProgress">Suas voltas completas + fração.</param>
    public static double? Timed(double timeRemainingSec, double leaderPaceSec, double leaderProgress, double playerProgress)
    {
        if (leaderPaceSec <= 0)
            return null;
        var leaderPct = leaderProgress - Math.Floor(leaderProgress);
        var toFinishCurrent = (1 - leaderPct) * leaderPaceSec;
        var afterCurrent = Math.Ceiling(Math.Max(0, timeRemainingSec - toFinishCurrent) / leaderPaceSec);
        var leaderFinish = Math.Floor(leaderProgress) + 1 + afterCurrent;
        var gap = Math.Max(0, leaderProgress - playerProgress);
        var playerFinish = Math.Ceiling(leaderFinish - gap - 1e-9);
        return Math.Max(0, playerFinish - playerProgress);
    }

    /// <summary>
    /// <see cref="Timed"/> com os dados do snapshot: ritmo do líder geral = média das últimas 3 voltas válidas dele,
    /// senão a melhor ou a última volta, senão <paramref name="fallbackPaceSec"/>. Nulo sem tempo restante ou líder.
    /// Antes da largada ninguém tem posição: todos parados no grid, a duração inteira e o ritmo de referência.
    /// </summary>
    public static double? TimedForPlayer(RaceSnapshot snap, TrackingSnapshot tracking, double? fallbackPaceSec)
    {
        if (SessionClock.Remaining(snap) is not { } remaining || snap.PlayerCar is not { } me)
            return null;
        if (SessionClock.BeforeStart(snap.State.Phase))
            return fallbackPaceSec is > 0 ? Timed(remaining, fallbackPaceSec.Value, 0, 0) : null;
        CarState? leader = null;
        foreach (var car in snap.Cars)
        {
            if (car.Position == 1)
            {
                leader = car;
                break;
            }
        }
        if (leader is null)
            return null;
        var pace = tracking.Get(leader.CarIdx)?.RecentLapAvgSec ?? leader.BestLapSec ?? leader.LastLapSec ?? fallbackPaceSec;
        return pace is > 0
            ? Timed(remaining, pace.Value, GapCalculator.Progress(leader), GapCalculator.Progress(me))
            : null;
    }

    /// <summary>"Total de voltas" equivalente para o cálculo de combustível: volta atual + o que falta − resto da atual.</summary>
    public static double TotalLapsEquivalent(int lap, double lapPct, double lapsLeft) => lap + lapsLeft - (1 - lapPct);

    /// <summary>
    /// Voltas da corrida para o Combustível (docs/05 §5.1.2 e §5.2): por voltas, o total do jogo; por tempo, o total
    /// equivalente da estimativa de <see cref="TimedForPlayer"/>, marcado como estimado. Nulo fora de corrida ou sem
    /// como estimar (aí o Combustível fica no modo treino).
    /// </summary>
    /// <param name="referenceLapSec">O tempo de volta de referência (<see cref="FuelCalculator.ReferenceLapTime"/>).</param>
    public static (double Total, bool Estimated)? RaceLaps(RaceSnapshot snap, TrackingSnapshot tracking, double? referenceLapSec)
    {
        var session = snap.Session;
        if (session.Kind != SessionKind.Race)
            return null;
        if (!session.IsTimed && session.TotalLaps is { } total)
            return (total, false);
        if (TimedForPlayer(snap, tracking, referenceLapSec) is { } lapsLeft)
            return (TotalLapsEquivalent(snap.Player.Lap, snap.Player.LapDistPct, lapsLeft), true);
        return null;
    }
}
