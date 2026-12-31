namespace PitWall.Core.Calc;

/// <summary>A idade estimada do pneu na coluna Pneu do Standings (docs/05 §5.9, docs/04 §1).</summary>
public static class TireAge
{
    /// <summary>
    /// A partir de quantas voltas o pneu fica laranja. Fixo, sem opção (decisão 30 da auditoria de 2026-11-27; até ali o
    /// texto dizia "configurável", e o número estava no overlay).
    /// </summary>
    public const int OldFromLaps = 30;

    /// <summary>O pneu com <paramref name="laps"/> voltas fica laranja.</summary>
    public static bool IsOld(int laps) => laps >= OldFromLaps;
}
