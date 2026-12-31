using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>
/// O relógio da sessão como o piloto entende (docs/11 · largada). No grid e na volta de apresentação o jogo conta o
/// tempo até a largada, e depois da bandeirada conta outra coisa; nada disso é "tempo restante de corrida".
/// </summary>
public static class SessionClock
{
    /// <summary>Grid, aquecimento ou volta de apresentação: a sessão ainda não começou a valer.</summary>
    public static bool BeforeStart(SessionPhase phase) =>
        phase is SessionPhase.GetInCar or SessionPhase.Warmup or SessionPhase.ParadeLaps;

    /// <summary>
    /// Antes da largada, a duração inteira (sessão por tempo) ou nada; depois da bandeirada, zero; no resto, o que o
    /// jogo informa.
    /// </summary>
    public static double? Remaining(RaceSnapshot snap)
    {
        if (BeforeStart(snap.State.Phase))
            return snap.Session.IsTimed ? snap.Session.TotalTimeSec : null;
        if (snap.State.Phase is SessionPhase.Checkered or SessionPhase.CoolDown)
            return 0;
        return snap.State.TimeRemainingSec;
    }
}
