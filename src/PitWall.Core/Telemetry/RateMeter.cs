namespace PitWall.Core.Telemetry;

/// <summary>Mede eventos por segundo em janelas de ~1 s, sem alocar (usado no "conectado · 60 Hz").</summary>
public sealed class RateMeter
{
    private readonly double _windowSec;
    private double _windowStart = double.NaN;
    private int _count;

    public RateMeter(double windowSec = 1.0)
    {
        _windowSec = windowSec;
    }

    public double RateHz { get; private set; }

    public void Tick(double nowSec)
    {
        if (double.IsNaN(_windowStart))
            _windowStart = nowSec;
        _count++;
        Update(nowSec);
    }

    /// <summary>Atualiza sem contar evento, para a taxa cair a zero quando os dados param.</summary>
    public void Update(double nowSec)
    {
        if (double.IsNaN(_windowStart))
            return;
        var elapsed = nowSec - _windowStart;
        if (elapsed < _windowSec)
            return;
        RateHz = _count / elapsed;
        _count = 0;
        _windowStart = nowSec;
    }

    public void Reset()
    {
        _windowStart = double.NaN;
        _count = 0;
        RateHz = 0;
    }
}
