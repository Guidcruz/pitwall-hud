namespace PitWall.Core.Calc;

/// <param name="Lap">Volta atual (a que está sendo feita), começando em 1.</param>
/// <param name="LapPct">Fração já percorrida da volta atual (0–1).</param>
/// <param name="TotalLaps">Voltas da corrida (em corrida por tempo, a estimativa de 5.2, pode ser fracionária).</param>
/// <param name="MarginLaps">Margem de segurança em voltas (½, 1 ou 2).</param>
/// <param name="UsableCapacity">min(tanque, tanque × % máximo da série).</param>
/// <param name="MandatoryStop">Parada obrigatória nesta série (opção salva por série).</param>
public sealed record FuelInputs(
    double FuelLiters,
    double AvgPerLap,
    int Lap,
    double LapPct,
    double TotalLaps,
    double MarginLaps,
    double UsableCapacity,
    bool MandatoryStop = false);

public enum StretchStatus
{
    Ok,
    /// <summary>Precisaria poupar mais de 0,35 L/v.</summary>
    OutOfReach,
    /// <summary>O combustível já dá até o fim.</summary>
    NotNeeded,
}

/// <summary>Resultado do cálculo de combustível (docs/05 §5.1.2–5.1.6).</summary>
public sealed record FuelPlan(
    double LapsInTank,
    double LapsLeft,
    bool Finishes,
    double Need,
    double Add,
    int Stops,
    double NextAdd,
    double LapsUntilEmpty,
    int WindowStart,
    int WindowEnd,
    bool BoxThisLap,
    bool StopAsap,
    bool NoStop,
    double FinishSpare,
    double FinishSpareLaps,
    bool NeedSave,
    double TargetToFinish,
    double Stretch,
    StretchStatus StretchStatus,
    bool Mandatory)
{
    /// <summary>Várias paradas: a próxima é "encher o tanque".</summary>
    public bool MultiStop => Stops > 1;
}

/// <summary>Consumo por volta usado no cálculo (docs/05 §5.1.1) e se é estimado (ainda sem voltas válidas).</summary>
public readonly record struct FuelConsumption(double PerLap, bool Estimated);

public static class FuelCalculator
{
    /// <summary>Folga para chegar ao box (docs/05 §5.1.4).</summary>
    public const double PitReserveLaps = 0.3;

    /// <summary>"No limite": falta menos que isso do total da corrida para chegar sem parar.</summary>
    public const double SaveThreshold = 0.08;

    /// <summary>Esticar o stint além disso por volta é "fora de alcance".</summary>
    public const double MaxStretchPerLap = 0.35;

    /// <summary>
    /// Tempo de volta de referência (docs/05 §5.1.1), o primeiro que existir: média das últimas voltas válidas, melhor
    /// volta, última volta, o tempo do consumo salvo e o estimado do carro para a pista. Nulo sem nenhum.
    /// </summary>
    public static double? ReferenceLapTime(double? averageLapSec, double? bestLapSec, double? lastLapSec,
        SavedConsumption? saved, double? estimatedLapSec) =>
        averageLapSec ?? bestLapSec ?? lastLapSec ?? saved?.LapTimeSec ?? estimatedLapSec;

    /// <summary>A estimativa pela volta atual começa a valer a partir desta fração da volta.</summary>
    public const double LapEstimateFromPct = 0.25;

    /// <summary>
    /// Acima disso a volta está acabando: o contador de voltas pode virar um quadro antes da posição, e a volta nova
    /// começaria em 99 % com quase nada gasto.
    /// </summary>
    public const double LapEstimateToPct = 0.99;

    /// <summary>
    /// Consumo por volta (docs/05 §5.1.1), o primeiro que existir: a média das voltas válidas; a média das voltas
    /// medidas; o consumo salvo desta combinação de carro e pista; a estimativa pela volta atual. Só a primeira não é
    /// "estimado". Nulo sem nenhum.
    /// </summary>
    public static FuelConsumption? Consumption(double? lapsAverage, double? measuredAverage, SavedConsumption? saved,
        double? lapEstimate)
    {
        if (lapsAverage is { } average)
            return new FuelConsumption(average, Estimated: false);
        if (measuredAverage is { } measured and > 0)
            return new FuelConsumption(measured, Estimated: true);
        if (saved is not null)
            return new FuelConsumption(saved.PerLap, Estimated: true);
        if (lapEstimate is { } estimate and > 0)
            return new FuelConsumption(estimate, Estimated: true);
        return null;
    }

    /// <summary>
    /// Consumo da volta inteira estimado pelo que a volta atual gastou até agora (docs/05 §5.1.1):
    /// <c>(combustível no início − agora) / fração da volta</c>, de 25 % a 99 % da volta. Nulo fora disso, numa volta
    /// que não serve (parcial, pit, reabastecimento, formação) ou sem consumo.
    /// </summary>
    public static double? LapEstimate(double startFuel, double fuelNow, double lapPct, bool lapCounts)
    {
        if (!lapCounts || lapPct is < LapEstimateFromPct or >= LapEstimateToPct || double.IsNaN(lapPct))
            return null;
        var used = startFuel - fuelNow;
        return used > 0 ? used / lapPct : null;
    }

    /// <summary>
    /// O tanque que vale para as contas (docs/05 §5.1.3, <c>cap</c>): o menor entre a capacidade e o máximo que a série
    /// deixa pôr. Sem limite informado (0), a capacidade.
    /// </summary>
    public static double UsableCapacity(double capacityLiters, double maxAllowedLiters) =>
        maxAllowedLiters > 0 ? Math.Min(capacityLiters, maxAllowedLiters) : capacityLiters;

    /// <summary>Voltas no tanque (docs/05 §5.1.2): <c>fuel / avg</c>. Nulo sem consumo.</summary>
    public static double? LapsInTank(double fuelLiters, double? avgPerLap) =>
        avgPerLap is > 0 ? fuelLiters / avgPerLap.Value : null;

    /// <summary>
    /// Combustível baixo (o aviso, a barra vermelha e o bipe, docs/04 §3): no máximo <paramref name="warnLaps"/> voltas
    /// no tanque e o que tem não chega à bandeirada. Sem consumo, nunca.
    /// </summary>
    public static bool IsLow(double? lapsInTank, double warnLaps, bool finishes) =>
        lapsInTank is { } laps && laps <= warnLaps && !finishes;

    /// <summary>Quanto do tanque está cheio, de 0 a 1 (a barra). Sem capacidade, 0.</summary>
    public static double TankFill(double fuelLiters, double capacityLiters) =>
        capacityLiters > 0 ? Math.Clamp(fuelLiters / capacityLiters, 0, 1) : 0;

    /// <summary>Nulo sem consumo médio (ainda sem voltas e sem estimativa).</summary>
    public static FuelPlan? Compute(FuelInputs i)
    {
        if (i.AvgPerLap <= 0 || i.UsableCapacity <= 0)
            return null;

        var avg = i.AvgPerLap;
        var lapsTank = i.FuelLiters / avg;
        var lapsLeft = Math.Max(0, i.TotalLaps - i.Lap + (1 - i.LapPct));
        var finishes = lapsTank >= lapsLeft;

        var margin = i.MarginLaps * avg;
        var need = lapsLeft * avg + margin - i.FuelLiters;
        var add = Math.Max(0, need);
        var stops = add <= 0 ? 0 : (int)Math.Ceiling(add / i.UsableCapacity);

        var lapsUntilEmpty = lapsTank - (1 - i.LapPct);
        var winEnd = i.Lap + (int)Math.Floor(lapsUntilEmpty - PitReserveLaps);
        var winStartRaw = (int)Math.Ceiling(i.TotalLaps - (stops * i.UsableCapacity - margin) / avg);
        var winStart = Math.Max(i.Lap, winStartRaw);

        var tankAtWinEnd = Math.Max(0, i.FuelLiters - ((1 - i.LapPct) + (winEnd - i.Lap)) * avg);
        var nextAdd = stops > 1 ? Math.Min(add, i.UsableCapacity - tankAtWinEnd) : add;

        var noStop = need <= 0;
        var finishSpare = i.FuelLiters - lapsLeft * avg;
        var raceFuel = lapsLeft * avg;
        var needSave = !noStop && raceFuel - i.FuelLiters < SaveThreshold * raceFuel;
        var target = lapsLeft > 0 ? i.FuelLiters / lapsLeft : 0;

        var stretch = i.FuelLiters / (Math.Floor(lapsTank) + 2);
        var stretchStatus = finishes ? StretchStatus.NotNeeded
            : avg - stretch > MaxStretchPerLap ? StretchStatus.OutOfReach
            : StretchStatus.Ok;

        // Parada obrigatória sem precisar de combustível: pare quando quiser entre a próxima volta e a penúltima.
        var mandatory = i.MandatoryStop;
        if (mandatory && noStop)
        {
            stops = 1;
            winStart = i.Lap + 1;
            winEnd = (int)Math.Floor(i.TotalLaps) - 1;
        }

        var needsStop = stops > 0 && (!noStop || mandatory);
        return new FuelPlan(
            LapsInTank: lapsTank,
            LapsLeft: lapsLeft,
            Finishes: finishes,
            Need: need,
            Add: add,
            Stops: stops,
            NextAdd: nextAdd,
            LapsUntilEmpty: lapsUntilEmpty,
            WindowStart: winStart,
            WindowEnd: winEnd,
            BoxThisLap: needsStop && !noStop && winEnd <= i.Lap,
            StopAsap: needsStop && winEnd < winStart,
            NoStop: noStop,
            FinishSpare: finishSpare,
            FinishSpareLaps: finishSpare / avg,
            NeedSave: needSave,
            TargetToFinish: target,
            Stretch: stretch,
            StretchStatus: stretchStatus,
            Mandatory: mandatory);
    }
}
