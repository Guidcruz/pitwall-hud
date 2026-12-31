namespace PitWall.Core.Telemetry;

/// <summary>Uma leitura dos pedais (0–1) no tempo da sessão.</summary>
public readonly record struct InputSample(double Time, double Throttle, double Brake, double Clutch);

/// <summary>
/// Últimos segundos de acelerador, freio e embreagem para o gráfico do Inputs (docs/04 §4). Buffer circular de
/// tamanho fixo: adicionar e ler não alocam.
/// </summary>
public sealed class InputHistory
{
    /// <summary>Tempo voltou mais que isso (nova sessão, replay): recomeça o histórico.</summary>
    private const double RewindToleranceSec = 0.5;

    private readonly InputSample[] _samples;
    private int _start;
    private int _count;

    public InputHistory(int capacity)
    {
        if (capacity < 2)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        _samples = new InputSample[capacity];
    }

    public int Count => _count;

    public int Capacity => _samples.Length;

    /// <summary>Amostra <paramref name="index"/> a partir da mais antiga.</summary>
    public InputSample this[int index] => _samples[(_start + index) % _samples.Length];

    public InputSample? Last => _count > 0 ? this[_count - 1] : null;

    /// <summary>Guarda uma leitura; ignora a repetida (mesmo tempo) e recomeça se o tempo voltou.</summary>
    public void Add(double time, double throttle, double brake, double clutch)
    {
        if (_count > 0)
        {
            var last = this[_count - 1].Time;
            if (time < last - RewindToleranceSec)
                Clear();
            else if (time <= last)
                return;
        }
        var sample = new InputSample(time, Math.Clamp(throttle, 0, 1), Math.Clamp(brake, 0, 1), Math.Clamp(clutch, 0, 1));
        if (_count == _samples.Length)
        {
            _samples[_start] = sample;
            _start = (_start + 1) % _samples.Length;
        }
        else
        {
            _samples[(_start + _count) % _samples.Length] = sample;
            _count++;
        }
    }

    /// <summary>Índice da primeira amostra com tempo ≥ <paramref name="time"/> (Count se nenhuma).</summary>
    public int FirstAtOrAfter(double time)
    {
        int lo = 0, hi = _count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (this[mid].Time < time)
                lo = mid + 1;
            else
                hi = mid;
        }
        return lo;
    }

    public void Clear()
    {
        _start = 0;
        _count = 0;
    }
}
