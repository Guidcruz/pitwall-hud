using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>Estado de um setor na sua volta atual (docs/05 §5.20), para a linha (ou coluna) Atual do Setores.</summary>
public enum SectorProgress
{
    /// <summary>Ainda por vir nesta volta: célula vazia.</summary>
    Upcoming,

    /// <summary>O setor em que você está, sendo medido: o tempo corre.</summary>
    Running,

    /// <summary>Já fechado nesta volta, com tempo.</summary>
    Measured,

    /// <summary>
    /// Já passou (ou é o atual) e não vai ter tempo: pit, fora da pista, reboque, pulo ou volta que começou no meio. "—".
    /// </summary>
    Missed,
}

/// <summary>
/// Tempos por setor da sessão (docs/05 §5.20), para o overlay Setores: a sua volta atual (setores já fechados), a
/// última, o seu melhor de cada setor, o melhor da sua classe e o melhor da sessão. Imutável: lido na thread da
/// interface. Os bests valem para a sessão atual (treino, quali e corrida começam do zero).
/// </summary>
/// <param name="Starts">Início de cada setor em LapDistPct; o primeiro é 0 (a linha de chegada).</param>
/// <param name="FromGame">Setores do jogo; falso = terços da volta (pista sem setores informados).</param>
/// <param name="CurrentSector">Setor em que você está; -1 fora da pista ou antes do primeiro quadro.</param>
/// <param name="CurrentSectorStart">SessionTime em que o setor atual começou; nulo se ele não vale (pit, fora da pista, entrou no meio).</param>
public sealed record SectorTimes(
    IReadOnlyList<double> Starts,
    bool FromGame,
    IReadOnlyList<double?> Current,
    int CurrentSector,
    double? CurrentSectorStart,
    IReadOnlyList<double?> Last,
    IReadOnlyList<double?> Best,
    IReadOnlyList<double?> ClassBest,
    IReadOnlyList<double?> SessionBest)
{
    public static IReadOnlyList<double> Thirds { get; } = [0, 1 / 3.0, 2 / 3.0];

    public static SectorTimes Empty { get; } = Blank(Thirds, false);

    public int Count => Starts.Count;

    /// <summary>Soma dos setores; nula se faltar algum (volta ideal: a soma dos seus melhores).</summary>
    public static double? Sum(IReadOnlyList<double?> sectors) =>
        sectors.Count > 0 && sectors.All(v => v is > 0) ? sectors.Sum(v => v!.Value) : null;

    public double? Ideal => Sum(Best);

    /// <summary>
    /// Estado de um setor da volta atual (decisão de 2026-11-15): antes do setor em que você está, com tempo ou "—"; o
    /// setor atual corre se está sendo medido e é "—" se não vai valer (saiu da pista nele, começou no meio, está no
    /// pit); depois dele, vazio. Sem saber onde você está (fora do mundo, antes do primeiro quadro), só o que já tem
    /// tempo aparece.
    /// </summary>
    public SectorProgress ProgressOf(int sector)
    {
        var measured = (uint)sector < (uint)Current.Count && Current[sector] is not null;
        if (CurrentSector < 0)
            return measured ? SectorProgress.Measured : SectorProgress.Upcoming;
        if (sector < CurrentSector)
            return measured ? SectorProgress.Measured : SectorProgress.Missed;
        if (sector == CurrentSector)
            return CurrentSectorStart is not null ? SectorProgress.Running : SectorProgress.Missed;
        return SectorProgress.Upcoming;
    }

    public static SectorTimes Blank(IReadOnlyList<double> starts, bool fromGame)
    {
        var none = new double?[starts.Count];
        return new SectorTimes(starts, fromGame, none, -1, null, none, none, none, none);
    }

    /// <summary>
    /// Os setores da sessão: os do jogo se fizerem sentido (o primeiro em 0, crescentes, menores que 1, pelo menos dois),
    /// senão os terços da volta.
    /// </summary>
    public static (IReadOnlyList<double> Starts, bool FromGame) StartsFor(SessionInfo session)
    {
        if (session.SectorStarts is { Count: >= 2 } s && Math.Abs(s[0]) < 1e-6 && s[^1] < 1)
        {
            var ok = true;
            for (var i = 1; i < s.Count && ok; i++)
                ok = s[i] > s[i - 1] + 1e-4;
            if (ok)
                return (s, true);
        }
        return (Thirds, false);
    }

    /// <summary>Setor de uma posição na volta: o último cujo início já passou.</summary>
    public static int SectorOf(IReadOnlyList<double> starts, double pct)
    {
        var sector = 0;
        for (var i = 1; i < starts.Count; i++)
        {
            if (pct >= starts[i])
                sector = i;
        }
        return sector;
    }
}

/// <summary>
/// Mede os setores de todos os carros pela passagem nas fronteiras (docs/05 §5.20): o instante de cada passagem é
/// interpolado entre os dois quadros em volta dela. Um setor só vale se o carro o fez inteiro, na pista e fora do pit,
/// sem pulo nem pausa; o primeiro setor depois de entrar no meio não conta. Roda na thread da telemetria; aloca só
/// quando um setor fecha.
/// </summary>
public sealed class SectorTimesTracker
{
    private const int MaxCars = 64;

    /// <summary>Quadros mais espaçados que isso (pausa, travada) recomeçam o setor.</summary>
    private const double MaxFrameGapSec = 0.5;

    /// <summary>Andou mais que isso da volta num quadro: pulo (reboque, reset).</summary>
    private const double MaxStepPct = 0.05;

    /// <summary>Posição negativa até isso é a linha de chegada.</summary>
    private const double MaxNegativePct = 0.001;

    private const double MinSectorSec = 1;
    private const double MaxSectorSec = 600;

    private readonly double[] _lastPct = new double[MaxCars];
    private readonly double[] _lastTime = new double[MaxCars];
    private readonly int[] _sector = new int[MaxCars];
    private readonly double[] _sectorStart = new double[MaxCars];
    private readonly bool[] _sectorValid = new bool[MaxCars];
    private readonly Dictionary<int, double?[]> _classBest = new();
    private IReadOnlyList<double> _starts = SectorTimes.Thirds;
    private bool _fromGame;
    private double?[] _current = new double?[3];
    private double?[] _last = new double?[3];
    private double?[] _best = new double?[3];
    private double?[] _sessionBest = new double?[3];
    private bool _hasSession;
    private long _subSessionId;
    private int _sessionNum;
    private string? _track;
    private string? _trackConfig;
    private int _playerSector = -1;
    private double? _playerSectorStart;
    private int _playerClass = int.MinValue;
    private volatile SectorTimes _published = SectorTimes.Empty;

    public SectorTimesTracker()
    {
        Array.Fill(_lastPct, -1);
    }

    public SectorTimes Current => _published;

    public void Update(RaceSnapshot s)
    {
        var session = s.Session;
        var (starts, fromGame) = SectorTimes.StartsFor(session);
        // Sessão comparada campo a campo: montar "pista|configuração" a cada quadro alocava (L.29, regra 6).
        if (!_hasSession || session.SubSessionId != _subSessionId || session.SessionNum != _sessionNum
            || !string.Equals(session.TrackName, _track, StringComparison.Ordinal)
            || !string.Equals(session.TrackConfig, _trackConfig, StringComparison.Ordinal) || !SameStarts(starts))
            Reset(session, starts, fromGame);

        var n = _starts.Count;
        var time = s.SessionTime;
        var player = s.PlayerCarIdx;
        var playerClass = s.PlayerCar?.Driver.Class.Id ?? int.MinValue;
        var changed = playerClass != _playerClass;
        _playerClass = playerClass;

        // Com índice: pela interface, o foreach aloca um enumerador a cada quadro (regra 6).
        var cars = s.Cars;
        for (var c = 0; c < cars.Count; c++)
        {
            var car = cars[c];
            var i = car.CarIdx;
            if (i is < 0 or >= MaxCars)
                continue;
            var pct = car.LapDistPct;
            // O jogo dá −0,0000 no primeiro quadro depois da linha (docs/06): é a linha, como no LapDeltaTracker.
            if (pct is < 0 and >= -MaxNegativePct)
                pct = 0;
            if (pct is < 0 or > 1 || car.Surface == TrackSurface.NotInWorld)
            {
                _lastPct[i] = -1;
                continue;
            }
            if (_lastPct[i] < 0)
            {
                Begin(i, pct, time);
                continue;
            }
            var dt = time - _lastTime[i];
            if (dt <= 0)
                continue;
            var step = pct - _lastPct[i];
            if (step < -0.5)
                step += 1;
            if (dt > MaxFrameGapSec || step > MaxStepPct || step < -0.001)
            {
                Begin(i, pct, time);
                continue;
            }
            var clean = !car.OnPitRoad && car.Surface is not (TrackSurface.OffTrack or TrackSurface.InPitStall);
            if (!clean)
                _sectorValid[i] = false;

            // As fronteiras entre o quadro anterior e este (quase sempre nenhuma ou uma).
            if (step > 0)
            {
                for (var guard = 0; guard < n; guard++)
                {
                    var next = (_sector[i] + 1) % n;
                    var distance = _starts[next] - _lastPct[i];
                    if (distance <= 0)
                        distance += 1;
                    if (distance > step + 1e-12)
                        break;
                    var crossedAt = _lastTime[i] + distance / step * dt;
                    changed |= Close(car, i, _sector[i], crossedAt, i == player, playerClass);
                    _sector[i] = next;
                    _sectorStart[i] = crossedAt;
                    _sectorValid[i] = clean;
                    if (next == 0 && i == player)
                    {
                        _last = _current;
                        _current = new double?[n];
                        changed = true;
                    }
                }
            }
            // Andou um pouco para trás numa fronteira: o setor da posição manda, e o que estava em curso não conta.
            if (_sector[i] != SectorTimes.SectorOf(_starts, pct))
                Begin(i, pct, time);
            _lastPct[i] = pct;
            _lastTime[i] = time;
        }

        var playerSector = player is >= 0 and < MaxCars && _lastPct[player] >= 0 ? _sector[player] : -1;
        double? playerStart = playerSector >= 0 && _sectorValid[player] && !double.IsNaN(_sectorStart[player])
            ? _sectorStart[player]
            : null;
        if (changed || playerSector != _playerSector || playerStart != _playerSectorStart)
        {
            _playerSector = playerSector;
            _playerSectorStart = playerStart;
            Publish();
        }
    }

    private void Begin(int i, double pct, double time)
    {
        _lastPct[i] = pct;
        _lastTime[i] = time;
        _sector[i] = SectorTimes.SectorOf(_starts, pct);
        _sectorStart[i] = double.NaN;
        _sectorValid[i] = false;
    }

    /// <summary>Fecha o setor de um carro; devolve se algo que o overlay mostra mudou.</summary>
    private bool Close(CarState car, int i, int sector, double crossedAt, bool isPlayer, int playerClass)
    {
        if (double.IsNaN(_sectorStart[i]) || !_sectorValid[i])
        {
            if (isPlayer)
                _current[sector] = null;
            return isPlayer;
        }
        var value = crossedAt - _sectorStart[i];
        if (value is < MinSectorSec or > MaxSectorSec)
            return false;

        var changed = false;
        var classId = car.Driver.Class.Id;
        if (!_classBest.TryGetValue(classId, out var classBest))
            _classBest[classId] = classBest = new double?[_starts.Count];
        if (classBest[sector] is not { } cb || value < cb)
        {
            classBest[sector] = value;
            changed |= classId == playerClass;
        }
        if (_sessionBest[sector] is not { } sb || value < sb)
        {
            _sessionBest[sector] = value;
            changed = true;
        }
        if (isPlayer)
        {
            _current[sector] = value;
            if (_best[sector] is not { } b || value < b)
                _best[sector] = value;
            changed = true;
        }
        return changed;
    }

    private void Publish()
    {
        var classBest = _classBest.TryGetValue(_playerClass, out var cb) ? cb : new double?[_starts.Count];
        _published = new SectorTimes(_starts, _fromGame, (double?[])_current.Clone(), _playerSector, _playerSectorStart,
            (double?[])_last.Clone(), (double?[])_best.Clone(), (double?[])classBest.Clone(), (double?[])_sessionBest.Clone());
    }

    private bool SameStarts(IReadOnlyList<double> starts)
    {
        if (starts.Count != _starts.Count)
            return false;
        for (var i = 0; i < starts.Count; i++)
        {
            if (Math.Abs(starts[i] - _starts[i]) > 1e-9)
                return false;
        }
        return true;
    }

    private void Reset(SessionInfo session, IReadOnlyList<double> starts, bool fromGame)
    {
        _hasSession = true;
        _subSessionId = session.SubSessionId;
        _sessionNum = session.SessionNum;
        _track = session.TrackName;
        _trackConfig = session.TrackConfig;
        _starts = starts;
        _fromGame = fromGame;
        var n = starts.Count;
        _current = new double?[n];
        _last = new double?[n];
        _best = new double?[n];
        _sessionBest = new double?[n];
        _classBest.Clear();
        Array.Fill(_lastPct, -1);
        _playerSector = -1;
        _playerSectorStart = null;
        _published = SectorTimes.Blank(starts, fromGame);
    }
}
