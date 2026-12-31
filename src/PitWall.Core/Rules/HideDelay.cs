namespace PitWall.Core.Rules;

/// <summary>Continua visível por um tempo depois que a condição para aparecer deixa de valer (Radar: 1 s).</summary>
public sealed class HideDelay(double delaySec)
{
    private double _lastVisible = double.NegativeInfinity;

    /// <param name="visible">Se a regra manda mostrar agora.</param>
    /// <param name="nowSec">Relógio qualquer, em segundos, sempre crescente.</param>
    public bool Apply(bool visible, double nowSec)
    {
        if (visible)
        {
            _lastVisible = nowSec;
            return true;
        }
        return nowSec - _lastVisible < delaySec;
    }

    public void Reset() => _lastVisible = double.NegativeInfinity;
}
