using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Calc;

/// <summary>Uma linha do Standings com tudo já calculado.</summary>
/// <param name="IRatingDelta">±iR estimado se a corrida terminasse agora (só em corrida e com iRating).</param>
/// <param name="IsClassFastestLap">Tem a melhor volta da classe (roxo).</param>
public sealed record StandingsRow(
    CarState Car,
    GapInfo Gap,
    double? IRatingDelta,
    bool IsClassFastestLap,
    CarTracking? Tracking);

/// <param name="Sof">Força do grid da classe (0 se ninguém tem iRating).</param>
public sealed record ClassStandings(CarClass Class, double Sof, IReadOnlyList<StandingsRow> Rows);

public sealed record Standings(double Sof, IReadOnlyList<ClassStandings> Classes);

/// <summary>
/// Monta o Standings por classe a partir do snapshot e do acompanhamento (docs/04 §1, docs/05 §5.3, 5.7–5.11).
/// Roda no ritmo do overlay (5–20 Hz), não a cada frame.
/// </summary>
public static class StandingsBuilder
{
    public static Standings Build(RaceSnapshot snapshot, TrackingSnapshot tracking)
    {
        var isRace = snapshot.Session.Kind == SessionKind.Race;
        var classes = new List<ClassStandings>(snapshot.Session.Classes.Count);
        // Na corrida, antes da largada (e em parte da 1ª volta) ninguém tem posição: vale a ordem do grid (docs/11).
        var grid = new Dictionary<int, int>();
        if (isRace)
            foreach (var q in snapshot.Session.QualifyResults)
                grid[q.CarIdx] = q.ClassPosition;

        foreach (var carClass in snapshot.Session.Classes)
        {
            var cars = snapshot.Cars
                .Where(c => c.Driver.Class.Id == carClass.Id)
                .OrderBy(c => c.ClassPosition > 0 ? 0 : 1)
                .ThenBy(c => c.ClassPosition > 0 ? c.ClassPosition : grid.GetValueOrDefault(c.CarIdx, int.MaxValue))
                .ThenBy(c => c.CarIdx)
                .ToArray();
            if (cars.Length == 0)
                continue;

            var gaps = new GapInfo[cars.Length];
            GapCalculator.Compute(cars, countLaps: isRace, gaps);

            var deltas = isRace ? EstimateIRating(cars) : new double?[cars.Length];

            var fastest = cars.Where(c => c.BestLapSec is > 0).Select(c => c.BestLapSec!.Value)
                .DefaultIfEmpty(double.NaN).Min();

            var rows = new StandingsRow[cars.Length];
            for (var i = 0; i < cars.Length; i++)
            {
                rows[i] = new StandingsRow(cars[i], gaps[i], deltas[i],
                    cars[i].BestLapSec is { } best && best == fastest,
                    tracking.Get(cars[i].CarIdx));
            }
            classes.Add(new ClassStandings(carClass, Sof(cars), rows));
        }

        return new Standings(Sof(snapshot.Cars), classes);
    }

    /// <summary>±iR por classe; pilotos sem iRating ficam de fora da conta e sem estimativa.</summary>
    private static double?[] EstimateIRating(CarState[] classOrder)
    {
        var result = new double?[classOrder.Length];
        var rated = classOrder.Select((c, i) => (Car: c, Index: i)).Where(x => x.Car.Driver.IRating is > 0).ToArray();
        if (rated.Length < 2)
            return result;

        var ratings = rated.Select(x => (double)x.Car.Driver.IRating!.Value).ToArray();
        var deltas = new double[ratings.Length];
        IRatingEstimator.Estimate(ratings, deltas);
        for (var k = 0; k < rated.Length; k++)
            result[rated[k].Index] = deltas[k];
        return result;
    }

    private static double Sof(IEnumerable<CarState> cars)
    {
        var ratings = cars.Where(c => c.Driver.IRating is > 0).Select(c => (double)c.Driver.IRating!.Value).ToArray();
        return IRatingEstimator.StrengthOfField(ratings);
    }
}
