using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>Quanto a pista esquentou ou esfriou (docs/05 §5.13).</summary>
/// <param name="DeltaC">Variação em °C (positivo = esquentando).</param>
/// <param name="SpanMinutes">Janela comparada: 20 min, ou desde a primeira leitura da sessão se for menos.</param>
public sealed record TempTrend(double DeltaC, double SpanMinutes);

/// <summary>
/// Guarda a temperatura da pista a cada 30 s durante a sessão e compara a leitura mais nova com a de 20 min atrás.
/// Roda na thread da telemetria a cada frame; só aloca quando publica (a cada 30 s).
/// </summary>
public sealed class TrackTempTrendTracker
{
    public const double SampleIntervalSec = 30;
    public const double WindowSec = 20 * 60;

    /// <summary>Folga para leituras que não caem exatamente a cada 30 s.</summary>
    private const double ToleranceSec = 1;

    private const int Capacity = (int)(WindowSec / SampleIntervalSec) + 2;

    private readonly double[] _times = new double[Capacity];
    private readonly double[] _temps = new double[Capacity];
    private int _start;
    private int _count;
    private long _subSessionId = long.MinValue;
    private int _sessionNum = int.MinValue;
    private volatile TempTrend? _current;

    /// <summary>Nula até haver duas leituras na sessão.</summary>
    public TempTrend? Current => _current;

    public void Update(RaceSnapshot s)
    {
        if (s.Session.SubSessionId != _subSessionId || s.Session.SessionNum != _sessionNum)
        {
            _subSessionId = s.Session.SubSessionId;
            _sessionNum = s.Session.SessionNum;
            Reset();
        }
        if (s.Weather.TrackTempC is not { } temp || double.IsNaN(temp))
            return;

        var time = s.SessionTime;
        if (_count > 0)
        {
            var last = _times[Index(_count - 1)];
            if (time < last)
                Reset(); // tempo voltou (replay): recomeça
            else if (time - last < SampleIntervalSec)
                return;
        }
        Add(time, temp);
        Publish();
    }

    private void Add(double time, double temp)
    {
        if (_count == Capacity)
        {
            _start = (_start + 1) % Capacity;
            _count--;
        }
        var i = Index(_count);
        _times[i] = time;
        _temps[i] = temp;
        _count++;
    }

    private void Publish()
    {
        if (_count < 2)
            return;
        var nowIdx = Index(_count - 1);
        var now = _times[nowIdx];
        // A leitura mais antiga ainda dentro da janela de 20 min.
        for (var k = 0; k < _count - 1; k++)
        {
            var i = Index(k);
            if (now - _times[i] <= WindowSec + ToleranceSec)
            {
                _current = new TempTrend(_temps[nowIdx] - _temps[i], (now - _times[i]) / 60);
                return;
            }
        }
        _current = null;
    }

    private void Reset()
    {
        _start = 0;
        _count = 0;
        _current = null;
    }

    private int Index(int k) => (_start + k) % Capacity;
}
