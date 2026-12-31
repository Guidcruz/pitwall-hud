using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>
/// Contra qual volta o Delta compara (docs/04 §6): só as referências que o jogo publica. Os nomes ficam gravados no
/// perfil; um nome que deixou de existir abre em <see cref="SessionBest"/>.
/// </summary>
public enum DeltaReference
{
    /// <summary>Sua melhor volta limpa no evento (treino, classificação e corrida da mesma inscrição).</summary>
    EventBest,

    /// <summary>Sua melhor volta limpa nesta sessão, a do painel do carro (padrão).</summary>
    SessionBest,

    /// <summary>Sua última volta limpa nesta sessão (não a última volta).</summary>
    LastCleanLap,
}

/// <summary>Tempo da volta que o jogo usa em cada referência do Delta; nulo enquanto não se sabe (docs/05 §5.12).</summary>
public sealed class DeltaReferenceTimes
{
    private readonly double?[] _times;

    /// <param name="times">Um tempo por referência, na ordem de <see cref="DeltaReference"/>.</param>
    public DeltaReferenceTimes(double?[] times)
    {
        if (times.Length != DeltaReferences.Count)
            throw new ArgumentException("Tamanho inválido.", nameof(times));
        _times = times;
    }

    public static DeltaReferenceTimes Empty { get; } = new(new double?[DeltaReferences.Count]);

    public double? Get(DeltaReference reference) =>
        (uint)reference < (uint)_times.Length ? _times[(int)reference] : null;
}

/// <summary>Diferença em cada um dos 3 setores (iguais por LapDistPct) para cada referência (docs/05 §5.12).</summary>
public sealed class DeltaSectors
{
    public const int Count = 3;
    private const int References = DeltaReferences.Count;
    private readonly int[] _laps;
    private readonly double?[] _values;

    /// <param name="laps">Volta de cada setor (3).</param>
    /// <param name="values">Diferença por referência e setor: índice = referência × 3 + setor (9).</param>
    public DeltaSectors(int[] laps, double?[] values)
    {
        if (laps.Length != Count || values.Length != Count * References)
            throw new ArgumentException("Tamanho inválido.");
        _laps = laps;
        _values = values;
    }

    public static DeltaSectors Empty { get; } = new([-1, -1, -1], new double?[Count * References]);

    /// <summary>Volta em que o setor foi fechado pela última vez (−1 = ainda não).</summary>
    public int LapOf(int sector) => _laps[sector];

    /// <summary>Tempo ganho (−) ou perdido (+) no setor; nulo se o jogo não deu esse delta o setor todo.</summary>
    public double? Get(DeltaReference reference, int sector) =>
        (uint)reference < References ? _values[(int)reference * Count + sector] : null;
}

/// <summary>Deltas do jogo e as contas em volta deles (docs/05 §5.12).</summary>
public static class DeltaReferences
{
    /// <summary>Quantas referências existem (<see cref="DeltaReference"/>).</summary>
    public const int Count = 3;

    /// <summary>Menos que isso não é uma volta (pulo, reset).</summary>
    public const double MinLapSec = 10;

    /// <summary>Delta agora, como o jogo publica (nulo sem o <c>_OK</c> da variável).</summary>
    public static double? Delta(RaceSnapshot s, DeltaReference reference)
    {
        var p = s.Player;
        return reference switch
        {
            DeltaReference.EventBest => p.DeltaToBest,
            DeltaReference.SessionBest => p.DeltaToSessionBest,
            DeltaReference.LastCleanLap => p.DeltaToLast,
            _ => null,
        };
    }

    /// <summary>
    /// Referência implícita: tempo da volta menos o delta, no último quadro antes da linha (a volta que o jogo usou
    /// como referência naquela volta). Nula se faltar um dos dois ou se não der uma volta.
    /// </summary>
    public static double? Implied(double? lapSec, double? delta) =>
        lapSec is { } lap && delta is { } d && lap - d is var r and > MinLapSec ? r : null;

    /// <summary>Volta prevista = tempo da referência + delta atual; nula sem um dos dois.</summary>
    public static double? Predicted(double? referenceSec, double? delta) =>
        referenceSec is { } r && delta is { } d ? r + d : null;
}

/// <summary>
/// Acompanha, para o Delta (docs/05 §5.12), o tempo da volta que o jogo usa em cada referência e a diferença em cada
/// setor da sua volta. Roda na thread da telemetria a cada frame, sem alocar; só aloca ao publicar um setor ou uma
/// referência nova.
/// <para>
/// A cada passagem pela linha, a referência de cada variável vira a implícita da volta que terminou (tempo − delta
/// logo antes da linha), se o <c>_OK</c> ficou ligado a volta toda. Antes da primeira volta conhecida, e quando a
/// referência pode ter mudado: a melhor volta da sessão do jogo (<c>LapBestLapTime</c>) para a sessão e para o
/// evento (a menor das sessões desta inscrição), e a sua volta limpa (sem pit lane nem fora da pista) para as três.
/// </para>
/// </summary>
public sealed class LapDeltaTracker
{
    private const int References = DeltaReferences.Count;

    /// <summary>Andou mais que isso num frame: pulo (reboque, reset, replay), a volta deixa de valer.</summary>
    private const double MaxStepPct = 0.05;

    /// <summary>Posição negativa até isso é a linha de chegada.</summary>
    private const double MaxNegativePct = 0.001;

    private long _subSessionId = long.MinValue;
    private int _sessionNum = int.MinValue;

    // Referências
    private readonly double?[] _refs = new double?[References];
    private readonly bool[] _okWholeLap = new bool[References];
    private bool _fromLine;
    private bool _clean;
    private bool _bestSeen;
    private double? _lastBest;
    private double? _lastCur;
    private double _lastTime;
    private volatile DeltaReferenceTimes _times = DeltaReferenceTimes.Empty;

    // Setores do jogador
    private readonly double?[] _deltas = new double?[References];
    private readonly double?[] _prevDeltas = new double?[References];
    private readonly double?[] _boundary = new double?[References];
    private readonly bool[] _sectorOk = new bool[References];
    private readonly int[] _sectorLaps = [-1, -1, -1];
    private readonly double?[] _sectorValues = new double?[DeltaSectors.Count * References];
    private bool _boundaryValid;
    private double _playerLastPct = -1;
    private int _playerLap;
    private volatile DeltaSectors _sectors = DeltaSectors.Empty;

    public DeltaSectors Sectors => _sectors;

    /// <summary>Tempo da volta de referência de cada variável do jogo (nulo enquanto não se sabe).</summary>
    public DeltaReferenceTimes ReferenceTimes => _times;

    public void Update(RaceSnapshot s)
    {
        var changed = false;
        if (s.Session.SubSessionId != _subSessionId || s.Session.SessionNum != _sessionNum)
        {
            // A melhor do evento atravessa as sessões da mesma inscrição; as outras são desta sessão.
            if (s.Session.SubSessionId != _subSessionId)
                _refs[(int)DeltaReference.EventBest] = null;
            _refs[(int)DeltaReference.SessionBest] = null;
            _refs[(int)DeltaReference.LastCleanLap] = null;
            _subSessionId = s.Session.SubSessionId;
            _sessionNum = s.Session.SessionNum;
            _bestSeen = false;
            _lastBest = null;
            _fromLine = false;
            ResetSectors();
            changed = true;
        }

        var p = s.Player;
        for (var r = 0; r < References; r++)
        {
            _prevDeltas[r] = _deltas[r];
            _deltas[r] = DeltaReferences.Delta(s, (DeltaReference)r);
        }

        changed |= WatchSessionBest(p.BestLapSec);
        changed |= UpdateLap(s);

        if (changed)
            _times = new DeltaReferenceTimes((double?[])_refs.Clone());
    }

    /// <summary>
    /// A melhor volta da sessão do jogo: é a referência da sessão; mais rápida que a do evento, vira a do evento; e,
    /// quando melhora depois da primeira leitura da sessão, a volta que acabou foi limpa e é a última volta limpa. Não
    /// confere se o carro está na pista: o jogo só melhora esse tempo quando uma volta sua termina.
    /// </summary>
    private bool WatchSessionBest(double? best)
    {
        if (!_bestSeen)
        {
            _bestSeen = true;
            _lastBest = best;
            return best is { } first && Offer(first, lastClean: false);
        }
        if (best is not { } b || b == _lastBest)
            return false;
        var improved = _lastBest is not { } before || b < before;
        _lastBest = b;
        return Offer(b, lastClean: improved);
    }

    /// <summary>Uma volta limpa de <paramref name="lapSec"/>: melhor da sessão e do evento se for mais rápida.</summary>
    private bool Offer(double lapSec, bool lastClean)
    {
        if (lapSec <= DeltaReferences.MinLapSec)
            return false;
        if (lastClean)
            _refs[(int)DeltaReference.LastCleanLap] = lapSec;
        SetMin(DeltaReference.SessionBest, lapSec);
        SetMin(DeltaReference.EventBest, lapSec);
        return true;
    }

    private void SetMin(DeltaReference reference, double lapSec)
    {
        var i = (int)reference;
        if (_refs[i] is not { } current || lapSec < current)
            _refs[i] = lapSec;
    }

    /// <summary>Acompanha a volta do jogador: referências implícitas na linha e diferença por setor.</summary>
    private bool UpdateLap(RaceSnapshot s)
    {
        var p = s.Player;
        var me = s.PlayerCar;
        // Logo depois da linha o jogo às vezes dá −0,0000: é a linha, não "fora da volta" (Oulton, volta 6).
        var pct = p.LapDistPct is < 0 and > -MaxNegativePct ? 0 : p.LapDistPct;
        if (me is null || !p.IsOnTrack || p.InGarage || pct is < 0 or > 1 || double.IsNaN(pct))
        {
            _boundaryValid = false;
            _fromLine = false;
            _playerLastPct = -1;
            return false;
        }

        var last = _playerLastPct;
        var lastCur = _lastCur;
        var lastTime = _lastTime;
        _playerLastPct = pct;
        _lastCur = p.CurrentLapSec;
        _lastTime = s.SessionTime;
        var dirty = me.OnPitRoad || me.Surface == TrackSurface.OffTrack;
        if (last < 0)
        {
            _boundaryValid = false;
            _fromLine = false;
            _playerLap = p.Lap;
            return false;
        }

        if (pct - last < -0.5)
        {
            var changed = false;
            var unwrapped = pct + 1;
            var jump = unwrapped - last > MaxStepPct;
            if (!jump)
            {
                // Linha de chegada: fecha o S3 com o delta de logo antes da linha; na linha o delta volta a zero.
                CloseSector(DeltaSectors.Count - 1, _prevDeltas);
                if (_fromLine)
                    changed = LapFinished(lastCur, last, lastTime, unwrapped, s.SessionTime);
            }
            StartLap(p.Lap, valid: !jump, dirty);
            return changed;
        }

        _clean &= !dirty;
        for (var r = 0; r < References; r++)
        {
            if (_deltas[r] is null)
            {
                _okWholeLap[r] = false;
                _sectorOk[r] = false;
            }
        }

        var step = pct - last;
        if (step > MaxStepPct || step < -0.01)
        {
            _fromLine = false; // pulo ou andou para trás: esta volta não serve de referência
            _boundaryValid = false;
            return false;
        }

        var before = Sector(last);
        var now = Sector(pct);
        if (now == before + 1)
        {
            CloseSector(before, _deltas);
            Array.Copy(_deltas, _boundary, References);
            for (var r = 0; r < References; r++)
                _sectorOk[r] = _deltas[r] is not null;
            _boundaryValid = true; // depois de um pulo, o setor seguinte já começa na fronteira
        }
        else if (now != before)
        {
            _boundaryValid = false; // pulou setores ou andou para trás
        }
        return false;
    }

    /// <summary>
    /// A volta acompanhada desde a linha terminou: a referência implícita de cada variável que ficou com o
    /// <c>_OK</c> ligado a volta toda; e, se a volta foi limpa, ela mesma como última limpa (e melhor, se for).
    /// </summary>
    private bool LapFinished(double? lastCur, double lastPct, double lastTime, double unwrapped, double now)
    {
        var changed = false;
        for (var r = 0; r < References; r++)
        {
            if (_okWholeLap[r] && DeltaReferences.Implied(lastCur, _prevDeltas[r]) is { } implied)
            {
                _refs[r] = implied;
                changed = true;
            }
        }
        if (_clean && lastCur is { } cur)
        {
            // Tempo até a linha, interpolado entre os dois quadros.
            var lap = cur + (1 - lastPct) / (unwrapped - lastPct) * Math.Max(0, now - lastTime);
            changed |= Offer(lap, lastClean: true);
        }
        return changed;
    }

    private void StartLap(int lap, bool valid, bool dirty)
    {
        _fromLine = valid;
        _clean = !dirty;
        _boundaryValid = valid;
        _playerLap = lap;
        for (var r = 0; r < References; r++)
        {
            var ok = _deltas[r] is not null;
            _okWholeLap[r] = ok;
            _sectorOk[r] = ok;
            _boundary[r] = 0;
        }
    }

    private void CloseSector(int sector, double?[] deltas)
    {
        var laps = (int[])_sectorLaps.Clone();
        var values = (double?[])_sectorValues.Clone();
        laps[sector] = _playerLap;
        for (var r = 0; r < References; r++)
        {
            values[r * DeltaSectors.Count + sector] =
                _boundaryValid && _sectorOk[r] && deltas[r] is { } d && _boundary[r] is { } b ? d - b : null;
        }
        Array.Copy(laps, _sectorLaps, laps.Length);
        Array.Copy(values, _sectorValues, values.Length);
        _sectors = new DeltaSectors(laps, values);
    }

    private static int Sector(double pct) => Math.Min(DeltaSectors.Count - 1, (int)(pct * DeltaSectors.Count));

    private void ResetSectors()
    {
        _boundaryValid = false;
        _playerLastPct = -1;
        _lastCur = null;
        Array.Fill(_sectorLaps, -1);
        Array.Clear(_sectorValues);
        Array.Clear(_deltas);
        Array.Clear(_prevDeltas);
        Array.Clear(_sectorOk);
        Array.Clear(_okWholeLap);
        _sectors = DeltaSectors.Empty;
    }
}
