namespace PitWall.Core.Calc;

/// <summary>Parar no fim da volta <see cref="Lap"/> (docs/05 §5.1.7).</summary>
/// <param name="Add">O que falta até a bandeirada com a margem (<c>addAt</c>).</param>
/// <param name="Refuel">O que cabe no tanque nessa parada: <c>min(addAt, cap − tankAt)</c>; é o que o cartão mostra e o que entra na perda.</param>
public sealed record StopOption(int Lap, double TankAtStop, double Add, double LossSec, int FinalStintLaps, double Refuel);

/// <param name="AvoidsStop">Poupando, chega sem parar.</param>
/// <param name="LitersSaved">Sem evitar a parada: litros a menos até o fim da janela.</param>
/// <param name="PitTimeSaved">Segundos a menos abastecendo.</param>
/// <param name="TrackCostSec">Tempo perdido na pista tirando o pé.</param>
/// <param name="GainSec">Ganho líquido (negativo = não compensa).</param>
/// <param name="StopLossSec">Evitando a parada: o tempo que ela custaria.</param>
/// <param name="ExtraLaps">Sem evitar a parada: voltas a mais que o tanque atual faz na meta.</param>
public sealed record SaveOption(double SavePerLap, double Target, bool AvoidsStop, double LitersSaved,
    double PitTimeSaved, double TrackCostSec, double GainSec, double StopLossSec = 0, int ExtraLaps = 0)
{
    public bool Worth => GainSec > 0;
}

public sealed record PlannerResult(double Need, int Stops, double StartFuel);

/// <summary>Estratégia (cedo/tarde/poupar) e planejador pré-corrida (docs/05 §5.1.7 e §5.1.8).</summary>
public static class FuelStrategy
{
    /// <summary>Custo na pista por volta poupada, por L/v poupado (tirar o pé antes das frenagens).</summary>
    public const double DefaultSaveCostSecPerLiter = 2.0;

    public static StopOption StopAt(int lap, FuelInputs i, PitLossParams p, bool changeTires = true)
    {
        var tank = Math.Max(0, i.FuelLiters - ((1 - i.LapPct) + (lap - i.Lap)) * i.AvgPerLap);
        var add = Math.Max(0, (i.TotalLaps - lap) * i.AvgPerLap + i.MarginLaps * i.AvgPerLap - tank);
        var refuel = Math.Min(add, i.UsableCapacity - tank);
        var loss = PitStopModel.Loss(refuel, changeTires, p);
        return new StopOption(lap, tank, add, loss, (int)Math.Floor(i.TotalLaps) - lap, refuel);
    }

    /// <summary>
    /// Poupar X L/v: se com uma parada só dá para chegar consumindo (avg − X), evita a parada (ganha a perda inteira
    /// menos o custo na pista); senão, só abastece menos até o fim da janela.
    /// </summary>
    public static SaveOption Save(double x, FuelInputs i, FuelPlan plan, PitLossParams p,
        double costSecPerLiter = DefaultSaveCostSecPerLiter)
    {
        var target = i.AvgPerLap - x;
        if (plan.Stops == 1 && target * plan.LapsLeft <= i.FuelLiters)
        {
            var cost = x * costSecPerLiter * plan.LapsLeft;
            var loss = PitStopModel.Loss(plan.Add, changeTires: true, p);
            return new SaveOption(x, target, true, 0, 0, cost, loss - cost, StopLossSec: loss);
        }

        var laps = Math.Max(0, plan.WindowEnd - i.Lap);
        var liters = x * laps;
        var pitSaved = liters / p.FuelRateLitersPerSec;
        var trackCost = x * costSecPerLiter * laps;
        // Quantas voltas a mais o tanque faz na meta: só vale quando a janela está apertada.
        var extra = target > 0 ? (int)Math.Floor(i.FuelLiters / target) - (int)Math.Floor(i.FuelLiters / i.AvgPerLap) : 0;
        return new SaveOption(x, target, false, liters, pitSaved, trackCost, pitSaved - trackCost, ExtraLaps: Math.Max(0, extra));
    }

    /// <summary>
    /// Planejador (docs/05 §5.1.8): need = voltas × consumo + margem; paradas = ⌈need / cap⌉ − 1; largar com o
    /// combustível dividido igual entre os stints.
    /// </summary>
    public static PlannerResult Plan(double totalLaps, double consumption, double marginLaps, double capacity)
    {
        var need = totalLaps * consumption + marginLaps * consumption;
        var stops = Math.Max(0, (int)Math.Ceiling(need / capacity) - 1);
        return new PlannerResult(need, stops, Math.Min(capacity, need / (stops + 1)));
    }
}
