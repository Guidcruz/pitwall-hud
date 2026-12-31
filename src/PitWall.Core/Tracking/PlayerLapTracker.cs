using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>Por que uma volta não entra na média (docs/05 §5.1.1 "voltas atípicas"; docs/11).</summary>
[Flags]
public enum LapFlags
{
    None = 0,
    /// <summary>Entrou ou saiu do pit lane.</summary>
    Pit = 1 << 0,
    /// <summary>Safety car (amarela na pista toda). A amarela local não invalida a volta.</summary>
    Caution = 1 << 1,
    /// <summary>Mais de 1 s fora da pista, somado na volta.</summary>
    OffTrack = 1 << 2,
    /// <summary>O combustível subiu (abasteceu, reset ou reboque).</summary>
    Refuel = 1 << 3,
    /// <summary>1ª volta da corrida (largada).</summary>
    FirstLap = 1 << 4,
    /// <summary>Volta de apresentação/formação.</summary>
    Formation = 1 << 5,
    /// <summary>Volta que não foi acompanhada do início (o app abriu no meio, saiu do carro…).</summary>
    Partial = 1 << 6,
    /// <summary>Consumo fora de ±25% da mediana das últimas 10 voltas válidas.</summary>
    Outlier = 1 << 7,
}

/// <param name="Lap">Número da volta completada.</param>
public sealed record LapRecord(int Lap, double FuelUsed, double LapTimeSec, LapFlags Flags)
{
    /// <summary>
    /// O que impede uma volta de ser "medida" (docs/05 §5.1.1): o consumo dela não é o de uma volta normal. Saída de
    /// pista, safety car e consumo esquisito não impedem.
    /// </summary>
    public const LapFlags NotMeasured =
        LapFlags.Partial | LapFlags.Refuel | LapFlags.Pit | LapFlags.FirstLap | LapFlags.Formation;

    public bool Valid => Flags == LapFlags.None;

    /// <summary>Volta medida: entra na estimativa "média das voltas medidas", não no consumo salvo.</summary>
    public bool Measured => (Flags & NotMeasured) == 0 && FuelUsed > 0;
}

/// <summary>Voltas do jogador na sessão atual (imutável; uma nova a cada volta completada).</summary>
public sealed class LapHistory
{
    public LapHistory(IReadOnlyList<LapRecord> laps)
    {
        Laps = laps;
    }

    public static LapHistory Empty { get; } = new([]);

    public IReadOnlyList<LapRecord> Laps { get; }

    public LapRecord? Last => Laps.Count > 0 ? Laps[^1] : null;

    /// <summary>
    /// O consumo da última volta, para o "Última volta" do Combustível: nulo se ela não foi acompanhada do início ou
    /// teve reabastecimento (o número não seria o de uma volta). As outras marcas não tiram o número.
    /// </summary>
    public double? LastLapFuel => Last is { } last && (last.Flags & (LapFlags.Partial | LapFlags.Refuel)) == 0
        ? last.FuelUsed
        : null;

    public int ValidCount => Laps.Count(l => l.Valid);

    /// <summary>
    /// Consumo médio das últimas <paramref name="lastN"/> voltas (0 = todas). Ignorando as atípicas, só as válidas;
    /// senão, todas que mediram consumo de verdade (sem volta parcial nem reabastecimento). Nulo sem voltas.
    /// </summary>
    public double? AverageFuel(int lastN, bool ignoreAtypical)
    {
        var laps = Candidates(ignoreAtypical).ToList();
        if (laps.Count == 0)
            return null;
        var take = lastN > 0 ? laps.TakeLast(lastN) : laps;
        return take.Average(l => l.FuelUsed);
    }

    /// <summary>
    /// Média das últimas <paramref name="lastN"/> voltas medidas (0 = todas; docs/05 §5.1.1): a estimativa quando
    /// ainda não há volta válida. Nula sem voltas medidas.
    /// </summary>
    public double? MeasuredAverageFuel(int lastN)
    {
        var laps = Laps.Where(l => l.Measured).ToList();
        if (laps.Count == 0)
            return null;
        var take = lastN > 0 ? laps.TakeLast(lastN) : laps;
        return take.Average(l => l.FuelUsed);
    }

    /// <summary>Tempo médio das últimas voltas válidas (para estimar consumo e corrida por tempo).</summary>
    public double? AverageLapTime(int lastN = 3)
    {
        var laps = Laps.Where(l => l.Valid).TakeLast(lastN).ToList();
        return laps.Count == 0 ? null : laps.Average(l => l.LapTimeSec);
    }

    private IEnumerable<LapRecord> Candidates(bool ignoreAtypical) => ignoreAtypical
        ? Laps.Where(l => l.Valid)
        : Laps.Where(l => (l.Flags & (LapFlags.Partial | LapFlags.Refuel)) == 0 && l.FuelUsed > 0);
}

/// <summary>
/// Acompanha as voltas do jogador para o consumo (docs/05 §5.1.1): ao cruzar a linha, usado = combustível no início
/// da volta − no fim. Também estima o consumo pela volta em andamento (<see cref="LapEstimate"/>). Roda na thread da
/// telemetria a cada frame; só aloca quando uma volta termina.
/// </summary>
public sealed class PlayerLapTracker
{
    private const int MaxLaps = 500;

    /// <summary>Subiu isso acima do menor valor desde o início da volta: reabasteceu.</summary>
    public const double RefuelThresholdLiters = 0.3;

    /// <summary>Fora da pista por mais que isso, somado na volta, invalida a volta.</summary>
    public const double OffTrackLimitSec = 1.0;

    /// <summary>Um intervalo entre quadros maior que isso (pausa, travada) conta só até aqui no tempo fora da pista.</summary>
    private const double MaxFrameGapSec = 0.5;

    private const double OutlierTolerance = 0.25;

    /// <summary>A volta em andamento não serve para estimar o consumo com isso.</summary>
    private const LapFlags NotEstimable = LapFlags.Partial | LapFlags.Refuel | LapFlags.Pit | LapFlags.Formation;

    private readonly List<LapRecord> _laps = new();
    private long _subSessionId = long.MinValue;
    private int _sessionNum = int.MinValue;
    private bool _lapActive;
    private int _lapCompleted;
    private double _startFuel;
    private double _startTime;
    private double _minFuel;
    private double _lastTime;
    private double _offTrackSec;
    private LapFlags _flags;
    private long _estimateBits = BitConverter.DoubleToInt64Bits(double.NaN);
    private volatile LapHistory _current = LapHistory.Empty;

    public LapHistory Current => _current;

    /// <summary>
    /// Consumo por volta estimado pela volta em andamento (docs/05 §5.1.1, <see cref="FuelCalculator.LapEstimate"/>);
    /// fora da faixa em que vale, a última estimativa: o consumo inteiro da volta anterior, se ela servia para estimar
    /// (sem parcial, pit, reabastecimento nem formação). A 1ª volta da corrida serve, mesmo sem ser uma volta medida.
    /// Nulo até a primeira. Lido de outra thread.
    /// </summary>
    public double? LapEstimate
    {
        get
        {
            var value = BitConverter.Int64BitsToDouble(Interlocked.Read(ref _estimateBits));
            return double.IsNaN(value) ? null : value;
        }
    }

    public void Update(RaceSnapshot s)
    {
        if (s.Session.SubSessionId != _subSessionId || s.Session.SessionNum != _sessionNum)
        {
            _subSessionId = s.Session.SubSessionId;
            _sessionNum = s.Session.SessionNum;
            _laps.Clear();
            _lapActive = false;
            _current = LapHistory.Empty;
            SetEstimate(double.NaN);
        }

        var me = s.PlayerCar;
        var p = s.Player;
        // Fora do carro (garagem, espectando): a volta em andamento deixa de valer.
        if (me is null || !p.IsOnTrack || p.InGarage)
        {
            _lapActive = false;
            return;
        }

        var completed = p.LapCompleted;
        var fuel = p.FuelLiters;
        var time = s.SessionTime;
        if (!_lapActive)
        {
            StartLap(completed, fuel, time, LapFlags.Partial);
            return;
        }

        var dt = Math.Clamp(time - _lastTime, 0, MaxFrameGapSec);
        _lastTime = time;
        if (me.OnPitRoad)
            _flags |= LapFlags.Pit;
        // Só o safety car muda o consumo da volta inteira; a amarela local, não (decisão de 2026-11-14).
        if ((s.State.Flags & (RaceFlags.Caution | RaceFlags.CautionWaving)) != 0)
            _flags |= LapFlags.Caution;
        if (me.Surface == TrackSurface.OffTrack)
        {
            _offTrackSec += dt;
            if (_offTrackSec > OffTrackLimitSec)
                _flags |= LapFlags.OffTrack;
        }
        // Contra o menor valor da volta: o reabastecimento sobe poucos centilitros por quadro.
        if (fuel > _minFuel + RefuelThresholdLiters)
            _flags |= LapFlags.Refuel;
        _minFuel = Math.Min(_minFuel, fuel);
        if (s.Session.Kind == SessionKind.Race && s.State.Phase is not (SessionPhase.Racing or SessionPhase.Checkered))
            _flags |= LapFlags.Formation;

        if (completed == _lapCompleted)
        {
            if (FuelCalculator.LapEstimate(_startFuel, fuel, p.LapDistPct, (_flags & NotEstimable) == 0) is { } estimate)
                SetEstimate(estimate);
            return;
        }

        if (completed == _lapCompleted + 1)
        {
            if (s.Session.Kind == SessionKind.Race && completed == 1)
                _flags |= LapFlags.FirstLap;
            var used = _startFuel - fuel;
            var flags = _flags;
            if (flags == LapFlags.None && IsOutlier(used))
                flags |= LapFlags.Outlier;
            // A volta inteira é a melhor estimativa até a próxima chegar aos 25 %.
            if ((flags & NotEstimable) == 0 && used > 0)
                SetEstimate(used);
            _laps.Add(new LapRecord(completed, used, time - _startTime, flags));
            if (_laps.Count > MaxLaps)
                _laps.RemoveAt(0);
            _current = new LapHistory(_laps.ToArray());
            StartLap(completed, fuel, time, LapFlags.None);
        }
        else
        {
            // Pulo no contador (reset, reboque, replay): a próxima volta não é confiável.
            StartLap(completed, fuel, time, LapFlags.Partial);
        }
    }

    private void StartLap(int completed, double fuel, double time, LapFlags flags)
    {
        _lapActive = true;
        _lapCompleted = completed;
        _startFuel = fuel;
        _minFuel = fuel;
        _startTime = time;
        _lastTime = time;
        _offTrackSec = 0;
        _flags = flags;
    }

    private void SetEstimate(double value) =>
        Interlocked.Exchange(ref _estimateBits, BitConverter.DoubleToInt64Bits(value));

    /// <summary>Fora de ±25% da mediana das últimas 10 voltas válidas (com pelo menos 3).</summary>
    private bool IsOutlier(double used)
    {
        if (used <= 0)
            return true;
        var recent = _laps.Where(l => l.Valid).TakeLast(10).Select(l => l.FuelUsed).OrderBy(x => x).ToArray();
        if (recent.Length < 3)
            return false;
        var median = recent.Length % 2 == 1
            ? recent[recent.Length / 2]
            : (recent[recent.Length / 2 - 1] + recent[recent.Length / 2]) / 2;
        return Math.Abs(used - median) > OutlierTolerance * median;
    }
}
