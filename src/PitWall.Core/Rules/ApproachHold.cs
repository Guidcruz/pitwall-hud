using PitWall.Core.Calc;

namespace PitWall.Core.Rules;

/// <summary>
/// Folga e espera do Radar em "com carro chegando" (docs/05 §5.16): entra com um carro a até a distância escolhida
/// (15 m com 3 carros), só sai quando ninguém está a até essa distância mais a folga (20 m) e some
/// <see cref="VisibilityRules.ApproachHideDelaySec"/> depois. Sem a folga, um carro que anda a 15 m de você faria o
/// radar piscar.
/// </summary>
public sealed class ApproachHold
{
    private readonly HideDelay _delay = new(VisibilityRules.ApproachHideDelaySec);
    private bool _inside;

    /// <summary>A distância que vale agora: a de entrada, ou ela mais a folga enquanto já há carro dentro.</summary>
    public double Threshold(double enterMeters) =>
        _inside ? enterMeters + Radar.ApproachExitMarginMeters : enterMeters;

    /// <param name="rule">
    /// Se a regra manda mostrar agora (<see cref="VisibilityRules.ShouldShow"/> com a distância de
    /// <see cref="Threshold"/>).
    /// </param>
    /// <param name="nowSec">Relógio qualquer, em segundos, sempre crescente.</param>
    public bool Apply(bool rule, double nowSec)
    {
        _inside = rule;
        return _delay.Apply(rule, nowSec);
    }

    public void Reset()
    {
        _inside = false;
        _delay.Reset();
    }
}
