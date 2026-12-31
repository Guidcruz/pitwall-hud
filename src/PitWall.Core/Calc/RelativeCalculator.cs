using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <param name="Distance">Fração de volta até o carro: positivo = à frente na pista, em (−0,5; 0,5].</param>
/// <param name="GapSec">Tempo até o carro: positivo = à frente (mostrar "−"), negativo = atrás (mostrar "+").</param>
/// <param name="LapDelta">Voltas a mais que você (ex.: +1,02 = uma volta à frente); docs/05 §5.4 "voltaRel".</param>
public sealed record RelativeEntry(CarState Car, double Distance, double GapSec, double LapDelta, bool IsPlayer)
{
    /// <summary>Está voltas à sua frente (vermelho, só em corrida: <see cref="LapColor"/>).</summary>
    public bool LapsAhead => !IsPlayer && LapDelta >= 0.5;

    /// <summary>Está voltas atrás de você, você vai colocar volta (azul, só em corrida: <see cref="LapColor"/>).</summary>
    public bool LapsBehind => !IsPlayer && LapDelta <= -0.5;

    /// <summary>
    /// Cor por volta do nome: só em corrida (<see cref="TableSessionRules.LapColors"/>). Em treino, classificação e
    /// warmup as voltas completadas de cada um não dizem nada sobre a posição, e no treino de Winton todos ficaram
    /// vermelhos; ali todos ficam na cor normal.
    /// </summary>
    public RelativeLapColor LapColor(TableSessionRules rules) =>
        !rules.LapColors ? RelativeLapColor.Same
        : LapsAhead ? RelativeLapColor.LapsAhead
        : LapsBehind ? RelativeLapColor.LapsBehind
        : RelativeLapColor.Same;
}

/// <summary>Cor do nome no Relative: normal, vermelho (voltas à frente) ou azul (voltas atrás).</summary>
public enum RelativeLapColor
{
    Same,
    LapsAhead,
    LapsBehind,
}

/// <param name="GainPerLapSec">Quanto ganha por volta, pela diferença entre as melhores voltas.</param>
public sealed record FasterClassWarning(CarState Car, double GapSec, double? GainPerLapSec);

public sealed record RelativeOptions
{
    public int Ahead { get; init; } = 3;
    public int Behind { get; init; } = 3;
    public bool ShowPitCars { get; init; } = true;
    public bool HideDisconnected { get; init; } = true;

    /// <summary>Aviso quando um carro de classe mais rápida está até tantos segundos atrás (2/3/5).</summary>
    public double FasterClassWarningSec { get; init; } = 3;
}

public sealed record RelativeResult(IReadOnlyList<RelativeEntry> Entries, FasterClassWarning? FasterClass);

/// <summary>Relative (docs/05 §5.4): carros mais próximos pela posição física na pista, com gap em segundos.</summary>
public static class RelativeCalculator
{
    public static RelativeResult Compute(RaceSnapshot snap, RelativeOptions options)
    {
        var me = snap.PlayerCar;
        if (me is null || me.LapDistPct < 0)
            return new RelativeResult([], null);

        var lapRef = ReferenceLap(snap, me);
        var ahead = new List<RelativeEntry>();
        var behind = new List<RelativeEntry>();

        foreach (var car in snap.Cars)
        {
            if (car.CarIdx == me.CarIdx || car.LapDistPct < 0)
                continue;
            if (options.HideDisconnected && car.Surface == TrackSurface.NotInWorld)
                continue;
            if (!options.ShowPitCars && car.OnPitRoad)
                continue;

            var entry = Entry(car, me, lapRef);
            (entry.Distance > 0 ? ahead : behind).Add(entry);
        }

        var selectedAhead = ahead.OrderBy(e => e.Distance).Take(options.Ahead).OrderByDescending(e => e.Distance);
        var selectedBehind = behind.OrderByDescending(e => e.Distance).Take(options.Behind);
        var entries = selectedAhead
            .Append(new RelativeEntry(me, 0, 0, 0, true))
            .Concat(selectedBehind)
            .ToArray();

        return new RelativeResult(entries, FasterClass(behind, me, options));
    }

    /// <summary>
    /// dist = pct(carro) − pct(você), normalizado para (−0,5; 0,5]. gap = EstTime(carro) − EstTime(você); se dist e gap
    /// têm sinais opostos (um dos dois já cruzou a linha), soma ou subtrai uma volta de referência.
    /// </summary>
    public static RelativeEntry Entry(CarState car, CarState me, double referenceLapSec)
    {
        var dist = car.LapDistPct - me.LapDistPct;
        if (dist > 0.5) dist -= 1;
        else if (dist <= -0.5) dist += 1;

        double gap;
        if (car.EstTimeSec is { } carEst && me.EstTimeSec is { } myEst && referenceLapSec > 0)
        {
            gap = carEst - myEst;
            if (dist > 0 && gap < 0) gap += referenceLapSec;
            else if (dist < 0 && gap > 0) gap -= referenceLapSec;
        }
        else
        {
            gap = dist * referenceLapSec;
        }

        var lapDelta = car.LapCompleted + car.LapDistPct - (me.LapCompleted + me.LapDistPct);
        return new RelativeEntry(car, dist, gap, lapDelta, false);
    }

    /// <summary>
    /// Linhas vazias para completar o Relative até o número configurado (à frente + você + atrás): a caixa fica com a
    /// mesma altura e a sua linha sempre no mesmo lugar, mesmo com poucos carros de um lado (docs/04 §2). Sem você na
    /// lista (fora do carro, sem posição), nenhuma: o Relative fica vazio como antes.
    /// </summary>
    /// <param name="entries">As linhas do <see cref="Compute"/>: à frente, você, atrás.</param>
    public static (int Above, int Below) EmptySlots(IReadOnlyList<RelativeEntry> entries, int ahead, int behind)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].IsPlayer)
                return (Math.Max(ahead - i, 0), Math.Max(behind - (entries.Count - i - 1), 0));
        }
        return (0, 0);
    }

    /// <summary>Sua volta de referência: melhor volta, senão última, senão a estimativa do jogo.</summary>
    public static double ReferenceLap(RaceSnapshot snap, CarState me) =>
        me.BestLapSec ?? me.LastLapSec ?? snap.Session.PlayerCar.EstLapTimeSec ?? 120;

    /// <summary>
    /// Carro atrás, de classe mais rápida (melhor volta mais de 2% menor que a sua, ou classe mais rápida pelo jogo),
    /// a até N segundos e que não está voltas atrás de você.
    /// </summary>
    private static FasterClassWarning? FasterClass(List<RelativeEntry> behind, CarState me, RelativeOptions options)
    {
        foreach (var e in behind.OrderBy(e => -e.GapSec))
        {
            var gapBehind = -e.GapSec;
            if (gapBehind > options.FasterClassWarningSec)
                break;
            if (e.Car.Driver.Class.Id == me.Driver.Class.Id || e.LapsBehind)
                continue;
            var faster = e.Car.BestLapSec is { } theirs && me.BestLapSec is { } mine
                ? theirs < mine * 0.98
                : (e.Car.Driver.Class.RelativeSpeed ?? 0) > (me.Driver.Class.RelativeSpeed ?? 0);
            if (!faster)
                continue;
            double? gain = e.Car.BestLapSec is { } b && me.BestLapSec is { } m ? m - b : null;
            return new FasterClassWarning(e.Car, gapBehind, gain);
        }
        return null;
    }
}
