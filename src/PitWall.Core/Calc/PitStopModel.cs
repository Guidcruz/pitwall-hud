namespace PitWall.Core.Calc;

/// <summary>Pneus e combustível no pit: um depois do outro ou ao mesmo tempo (depende do carro/série).</summary>
public enum PitServiceMode
{
    Sequential,
    Simultaneous,
}

/// <summary>
/// Parâmetros da perda no pit (docs/05 §5.6). Os padrões valem até o app aprender pelas suas paradas
/// (tempo de pit lane por pista, vazão e troca de pneus por carro — Etapa 2.7).
/// </summary>
public sealed record PitLossParams
{
    public double PitLaneSec { get; init; } = 18;
    public double FuelRateLitersPerSec { get; init; } = 4.0;
    public double TireChangeSec { get; init; } = 8;
    public PitServiceMode Mode { get; init; } = PitServiceMode.Sequential;
}

/// <param name="Position">Posição na classe ao voltar.</param>
/// <param name="Delta">Posições perdidas (positivo = cai): "P9 (−3)".</param>
/// <param name="CarAhead">Carro logo à frente ao voltar, com a distância em segundos.</param>
/// <param name="CarBehind">Carro logo atrás ao voltar.</param>
public sealed record PitProjection(
    int Position,
    int Delta,
    double ProjectedGap,
    (int CarIdx, double Gap)? CarAhead,
    (int CarIdx, double Gap)? CarBehind);

public static class PitStopModel
{
    /// <summary>
    /// O gap de um carro para o líder da classe, como a projeção o usa (docs/05 §5.6): o líder, 0; uma volta ou mais
    /// atrás, ou sem gap, <see cref="double.PositiveInfinity"/> (fica atrás de você de qualquer jeito).
    /// </summary>
    public static double GapForProjection(GapInfo gap) =>
        gap.IsLeader ? 0 : gap.LapsBehind > 0 ? double.PositiveInfinity : gap.GapSec ?? double.PositiveInfinity;

    /// <summary>
    /// Você na sua classe, para a posição após o pit (docs/05 §5.6), com as mesmas contas do Standings: seu gap, sua
    /// posição e os gaps dos outros carros da classe (<see cref="GapForProjection"/>). Nulo se você não está na tabela
    /// ou ainda não tem posição.
    /// </summary>
    public static (double MyGap, int MyPosition, IReadOnlyList<(int CarIdx, double Gap)> Rivals)? ClassStanding(
        Standings standings, int playerCarIdx)
    {
        foreach (var cls in standings.Classes)
        {
            StandingsRow? me = null;
            foreach (var row in cls.Rows)
            {
                if (row.Car.CarIdx == playerCarIdx)
                {
                    me = row;
                    break;
                }
            }
            if (me is null)
                continue;
            if (me.Car.ClassPosition <= 0)
                return null;
            var rivals = new List<(int CarIdx, double Gap)>(cls.Rows.Count - 1);
            foreach (var row in cls.Rows)
                if (row.Car.CarIdx != playerCarIdx)
                    rivals.Add((row.Car.CarIdx, GapForProjection(row.Gap)));
            return (GapForProjection(me.Gap), me.Car.ClassPosition, rivals);
        }
        return null;
    }

    /// <summary>loss = pitLane + serviço(abastecer/vazão, pneus). Sequencial soma; simultâneo pega o maior.</summary>
    public static double Loss(double addLiters, bool changeTires, PitLossParams p)
    {
        var fuel = Math.Max(0, addLiters) / p.FuelRateLitersPerSec;
        var tires = changeTires ? p.TireChangeSec : 0;
        return p.PitLaneSec + (p.Mode == PitServiceMode.Simultaneous ? Math.Max(fuel, tires) : fuel + tires);
    }

    /// <summary>
    /// Posição na classe depois de parar agora (docs/05 §5.6): fica atrás de todos os carros com gap menor que
    /// o seu gap + a perda. <paramref name="rivals"/> são os outros carros da classe com o gap para o líder da
    /// classe (retardatários: <see cref="double.PositiveInfinity"/>).
    /// </summary>
    public static PitProjection Project(double myGap, int myPosition, IReadOnlyList<(int CarIdx, double Gap)> rivals,
        double loss)
    {
        var projected = myGap + loss;
        (int CarIdx, double Gap)? ahead = null, behind = null;
        var position = 1;
        foreach (var (carIdx, gap) in rivals)
        {
            if (gap < projected)
            {
                position++;
                if (ahead is null || gap > ahead.Value.Gap)
                    ahead = (carIdx, gap);
            }
            else if (!double.IsInfinity(gap) && (behind is null || gap < behind.Value.Gap))
            {
                behind = (carIdx, gap);
            }
        }
        return new PitProjection(
            position,
            position - myPosition,
            projected,
            ahead is { } a ? (a.CarIdx, projected - a.Gap) : null,
            behind is { } b ? (b.CarIdx, b.Gap - projected) : null);
    }
}
