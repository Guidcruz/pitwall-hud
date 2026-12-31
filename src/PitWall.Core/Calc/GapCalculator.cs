using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>
/// Gap para o líder da classe e intervalo para o carro da frente (docs/05 §5.3).
/// <see cref="LapsBehind"/>/<see cref="IntervalLaps"/> ≥ 1 → mostrar "+1L", "+2L" em vez dos segundos.
/// </summary>
public readonly record struct GapInfo(
    bool IsLeader,
    double? GapSec,
    int LapsBehind,
    double? IntervalSec,
    int IntervalLaps);

public static class GapCalculator
{
    /// <summary>
    /// Calcula os gaps de uma classe. <paramref name="classOrder"/> vem ordenado pela posição na classe
    /// (sem posição no fim); <paramref name="result"/> recebe um item por carro, na mesma ordem.
    /// </summary>
    /// <param name="countLaps">Corrida: considera voltas atrás. Treino/classificação: só tempo de volta.</param>
    public static void Compute(IReadOnlyList<CarState> classOrder, bool countLaps, Span<GapInfo> result)
    {
        if (classOrder.Count == 0)
            return;
        var leader = classOrder[0];
        for (var k = 0; k < classOrder.Count; k++)
        {
            var car = classOrder[k];
            if (k == 0)
            {
                // Só é líder quem tem posição (na volta de saída de um treino, ninguém tem).
                result[k] = car.Position > 0 ? new GapInfo(true, 0, 0, null, 0) : new GapInfo(false, null, 0, null, 0);
                continue;
            }
            var ahead = classOrder[k - 1];
            result[k] = new GapInfo(
                IsLeader: false,
                GapSec: Difference(car, leader),
                LapsBehind: countLaps ? LapsBetween(leader, car) : 0,
                IntervalSec: Difference(car, ahead),
                IntervalLaps: countLaps ? LapsBetween(ahead, car) : 0);
        }
    }

    /// <summary>Voltas completas + fração da volta atual.</summary>
    public static double Progress(CarState car) =>
        car.LapCompleted + (car.LapDistPct is >= 0 and < 1 ? car.LapDistPct : 0);

    /// <summary>Voltas inteiras que <paramref name="ahead"/> tem a mais que <paramref name="car"/>.</summary>
    public static int LapsBetween(CarState ahead, CarState car)
    {
        if (car.LapCompleted < 0 || ahead.LapCompleted < 0)
            return 0;
        var laps = (int)Math.Floor(Progress(ahead) - Progress(car));
        return Math.Max(laps, 0);
    }

    private static double? Difference(CarState car, CarState reference) =>
        car.GapToLeaderSec is { } a && reference.GapToLeaderSec is { } b && car.Position > 0
            ? Math.Max(a - b, 0)
            : null;
}
