using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>Status mostrado no Standings (docs/05 §5.10). Ordem = prioridade de exibição.</summary>
public enum CarStatus
{
    None,
    Black,
    Meatball,
    OffTrack,
    Towed,
    Disconnected,
    Blue,
}

/// <summary>O que o <see cref="RaceTracker"/> sabe de um carro (docs/05 §5.9–5.11).</summary>
/// <param name="StintLaps">Voltas desde a última saída do pit (0 no pit lane ou antes da largada).</param>
/// <param name="TireAgeLaps">Estimativa: voltas desde a última parada com troca de pneus.</param>
/// <param name="PositionsGained">Posição de largada na classe − posição atual (só em corrida).</param>
/// <param name="RecentLapAvgSec">Média das últimas 3 voltas válidas (sem pit); nula com menos de 3 (docs/11).</param>
/// <param name="HasLeftPits">
/// Já saiu do box (<see cref="RaceTracker.IsOutOfPits"/>) e não voltou para a garagem
/// (<see cref="RaceTracker.IsInGarage"/>). Fora disso stint e pneu não dizem nada e o Standings mostra "—" (docs/05 §5.9).
/// </param>
public readonly record struct CarTracking(
    int CarIdx,
    int PitStops,
    bool InPitLane,
    int StintLaps,
    double StintSec,
    int TireAgeLaps,
    int? StartClassPosition,
    int? PositionsGained,
    CarStatus Status,
    double? RecentLapAvgSec = null,
    bool HasLeftPits = true);

/// <summary>Foto imutável do acompanhamento, publicada pelo <see cref="RaceTracker"/> (~10 Hz).</summary>
public sealed class TrackingSnapshot
{
    private readonly CarTracking?[] _byCarIdx;

    internal TrackingSnapshot(long sequence, CarTracking?[] byCarIdx)
    {
        Sequence = sequence;
        _byCarIdx = byCarIdx;
    }

    public static TrackingSnapshot Empty { get; } = new(-1, new CarTracking?[RaceTracker.MaxCars]);

    /// <summary>Foto montada à mão (prévias das telas de configuração, testes).</summary>
    public static TrackingSnapshot From(IEnumerable<CarTracking> cars)
    {
        var byCarIdx = new CarTracking?[RaceTracker.MaxCars];
        foreach (var car in cars)
        {
            if ((uint)car.CarIdx < RaceTracker.MaxCars)
                byCarIdx[car.CarIdx] = car;
        }
        return new TrackingSnapshot(0, byCarIdx);
    }

    /// <summary>Sequence do <see cref="RaceSnapshot"/> que gerou esta foto.</summary>
    public long Sequence { get; }

    public CarTracking? Get(int carIdx) =>
        (uint)carIdx < (uint)_byCarIdx.Length ? _byCarIdx[carIdx] : null;
}

public sealed record RaceTrackerOptions
{
    /// <summary>Parada com o carro parado por pelo menos isso conta como troca de pneus (0,8 × 8 s, docs/05 §5.6/5.9).</summary>
    public double TireChangeMinStopSec { get; init; } = 0.8 * 8;

    /// <summary>OFF só depois de tanto tempo fora da pista (docs/05 §5.10).</summary>
    public double OffTrackDelaySec { get; init; } = 0.5;

    /// <summary>
    /// Quem já saiu volta a "não saiu" (stint e pneu em "—") só depois de tanto tempo na garagem (docs/05 §5.9): um
    /// quadro solto fora do mundo não zera o stint.
    /// </summary>
    public double GarageDelaySec { get; init; } = 1;

    /// <summary>Intervalo mínimo entre fotos publicadas.</summary>
    public double PublishIntervalSec { get; init; } = 0.1;
}

/// <summary>
/// Acompanha cada carro ao longo da sessão: paradas, stint, idade estimada do pneu, status e posições ganhas.
/// <see cref="Update"/> roda na thread da telemetria a cada frame, sem alocar; <see cref="Current"/> pode ser lido
/// de qualquer thread. Reinicia sozinho quando a sessão muda.
/// </summary>
public sealed class RaceTracker
{
    public const int MaxCars = 64;
    private const int RecentLaps = 3;

    private readonly RaceTrackerOptions _options;
    private readonly Track[] _tracks = new Track[MaxCars];
    private readonly double[] _recentLaps = new double[MaxCars * RecentLaps];
    private long _subSessionId = long.MinValue;
    private int _sessionNum = int.MinValue;
    private bool _sawPreRace;
    private bool _raceStarted;
    private double _lastPublishAt = double.NegativeInfinity;
    private double _lastTime = double.NegativeInfinity;
    private volatile TrackingSnapshot _current = TrackingSnapshot.Empty;

    public RaceTracker(RaceTrackerOptions? options = null)
    {
        _options = options ?? new RaceTrackerOptions();
    }

    public TrackingSnapshot Current => _current;

    public void Update(RaceSnapshot s)
    {
        var time = s.SessionTime;
        // Sessão nova, ou o tempo voltou (gravação reproduzida em loop): recomeça do zero.
        var sessionChanged = s.Session.SubSessionId != _subSessionId || s.Session.SessionNum != _sessionNum
                             || time < _lastTime - 1;
        if (sessionChanged)
            Reset(s.Session);
        _lastTime = time;

        var isRace = s.Session.Kind == SessionKind.Race;
        var phase = s.State.Phase;
        var preRace = isRace && phase is SessionPhase.GetInCar or SessionPhase.Warmup or SessionPhase.ParadeLaps;
        var racing = isRace && phase is SessionPhase.Racing or SessionPhase.Checkered or SessionPhase.CoolDown;
        _sawPreRace |= preRace;

        var greenNow = racing && !_raceStarted;
        _raceStarted |= racing;

        // Com índice: pela interface, o foreach alocava um enumerador a cada quadro (32 bytes, 60 vezes por segundo).
        var cars = s.Cars;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if ((uint)car.CarIdx >= MaxCars)
                continue;
            ref var t = ref _tracks[car.CarIdx];

            if (!t.Seen)
                t.Start(car, time);

            // Largada: stint e pneus começam na bandeira verde (a volta de apresentação não conta, docs/11).
            if (greenNow)
            {
                t.StintStartLap = car.LapCompleted;
                t.StintStartTime = time;
                t.TireStartLap = car.LapCompleted;
                if (_sawPreRace && t.StartClassPosition == 0 && car.ClassPosition > 0)
                    t.StartClassPosition = car.ClassPosition;
            }
            if (isRace && phase == SessionPhase.ParadeLaps && car.ClassPosition > 0)
                t.StartClassPosition = car.ClassPosition; // ordem do grid, atualizada até a verde

            // Entrada e saída do pit lane.
            if (car.OnPitRoad && !t.LastOnPitRoad && racing)
                t.PitStops++;
            if (!car.OnPitRoad && t.LastOnPitRoad)
            {
                t.StintStartLap = car.LapCompleted;
                t.StintStartTime = time;
                if (t.LastStopSec >= _options.TireChangeMinStopSec || t.CompoundChanged)
                    t.TireStartLap = car.LapCompleted;
                t.LastStopSec = 0;
                t.CompoundChanged = false;
                t.Towed = false;
            }

            // Tempo parado no box e reboque: apareceu no box sem ter entrado pelo pit lane.
            if (car.Surface == TrackSurface.InPitStall)
            {
                if (t.LastSurface != TrackSurface.InPitStall)
                {
                    t.StallEnteredAt = time;
                    if (isRace && !t.LastOnPitRoad && t.LastInWorldSurface is TrackSurface.OnTrack or TrackSurface.OffTrack)
                        t.Towed = true;
                }
                t.LastStopSec = time - t.StallEnteredAt;
            }

            if (car.TireCompound is { } compound && t.LastCompound is { } previous && compound != previous)
                t.CompoundChanged = true;

            if (car.Surface == TrackSurface.OffTrack)
            {
                if (double.IsNaN(t.OffTrackSince))
                    t.OffTrackSince = time;
            }
            else
            {
                t.OffTrackSince = double.NaN;
            }

            TrackGarage(ref t, car, time, isRace);
            TrackLapTimes(ref t, car);
            t.Status = StatusOf(car, t, time, isRace);
            t.InPitLane = car.OnPitRoad;
            t.StintLaps = car.OnPitRoad || (isRace && !_raceStarted) ? 0 : Math.Max(car.LapCompleted - t.StintStartLap, 0);
            t.StintSec = car.OnPitRoad || (isRace && !_raceStarted) ? 0 : Math.Max(time - t.StintStartTime, 0);
            t.TireAgeLaps = Math.Max(car.LapCompleted - t.TireStartLap, 0);
            t.ClassPosition = car.ClassPosition;

            t.LastSurface = car.Surface;
            if (car.Surface != TrackSurface.NotInWorld)
                t.LastInWorldSurface = car.Surface;
            t.LastOnPitRoad = car.OnPitRoad;
            t.LastCompound = car.TireCompound ?? t.LastCompound;
        }

        if (sessionChanged || time - _lastPublishAt >= _options.PublishIntervalSec)
        {
            Publish(s, isRace);
            _lastPublishAt = time;
        }
    }

    /// <summary>
    /// Guarda as últimas voltas válidas: cada vez que a "última volta" do carro muda é uma volta nova; volta com pit
    /// lane no meio não conta. Sem alocar (array fixo de 3 por carro).
    /// </summary>
    private void TrackLapTimes(ref Track t, CarState car)
    {
        t.PitThisLap |= car.OnPitRoad;
        if (car.LastLapSec is not { } last || last <= 0 || last == t.LastLapSeen)
            return;
        t.LastLapSeen = last;
        if (!t.PitThisLap)
        {
            var slot = car.CarIdx * RecentLaps + t.RecentCount % RecentLaps;
            _recentLaps[slot] = last;
            t.RecentCount++;
        }
        t.PitThisLap = car.OnPitRoad;
    }

    /// <summary>
    /// O carro já saiu do box (docs/05 §5.9): está na pista (ou fora dela, na grama) sem estar no pit lane, ou, fora da
    /// garagem, já tem volta completada ou tempo de volta (saiu antes de o app começar a olhar). Na garagem, parado no
    /// box ou no pit lane, sem volta nenhuma, ainda não saiu. No treino de Winton, 18 carros na garagem mostravam
    /// "0v · 9:08" com o relógio correndo igual em todos.
    /// </summary>
    public static bool IsOutOfPits(CarState car) =>
        IsOnTrack(car)
        || (!IsInGarage(car) && (car.LapCompleted > 0 || car.LastLapSec is > 0 || car.BestLapSec is > 0));

    /// <summary>Na pista ou fora dela (grama), sem estar no pit lane.</summary>
    public static bool IsOnTrack(CarState car) =>
        !car.OnPitRoad && car.Surface is TrackSurface.OnTrack or TrackSurface.OffTrack;

    /// <summary>
    /// Na garagem: fora do mundo (<see cref="TrackSurface.NotInWorld"/>) e fora do pit lane. O box e o pit lane não
    /// são garagem (o carro aparece neles com <see cref="TrackSurface.InPitStall"/> ou no pit lane), e ali o stint
    /// segue a regra de sempre. Decisão de 2026-11-15: quem volta para a garagem volta a mostrar "—" no stint e no pneu.
    /// </summary>
    public static bool IsInGarage(CarState car) => car.Surface == TrackSurface.NotInWorld && !car.OnPitRoad;

    /// <summary>
    /// "Já saiu" de um carro neste quadro (sem alocar). Na garagem por <see cref="RaceTrackerOptions.GarageDelaySec"/>
    /// volta a "não saiu" (um quadro solto fora do mundo não apaga o stint); na saída seguinte da garagem só conta a
    /// pista (as voltas de antes não valem) e o stint recomeça do zero; fora de corrida, o pneu também (do treino a
    /// pessoa sai da garagem com o jogo do setup; na corrida, o carro fora do mundo pode ser um reboque, e o pneu segue
    /// a regra das paradas).
    /// </summary>
    private void TrackGarage(ref Track t, CarState car, double time, bool isRace)
    {
        if (IsInGarage(car))
        {
            if (double.IsNaN(t.GarageSince))
                t.GarageSince = time;
            if (!t.LeftPits || time - t.GarageSince >= _options.GarageDelaySec)
            {
                t.LeftPits = false;
                t.FromGarage = true;
            }
            return;
        }

        t.GarageSince = double.NaN;
        if (t.LeftPits || !(t.FromGarage ? IsOnTrack(car) : IsOutOfPits(car)))
            return;
        t.LeftPits = true;
        if (!t.FromGarage)
            return;
        t.FromGarage = false;
        t.StintStartLap = car.LapCompleted;
        t.StintStartTime = time;
        if (!isRace)
            t.TireStartLap = car.LapCompleted;
    }

    private double? RecentAverage(int carIdx, in Track t)
    {
        if (t.RecentCount < RecentLaps)
            return null;
        var sum = 0.0;
        for (var i = 0; i < RecentLaps; i++)
            sum += _recentLaps[carIdx * RecentLaps + i];
        return sum / RecentLaps;
    }

    private CarStatus StatusOf(CarState car, in Track t, double time, bool isRace)
    {
        if ((car.Flags & (RaceFlags.Black | RaceFlags.Disqualify)) != 0)
            return CarStatus.Black;
        if ((car.Flags & RaceFlags.Repair) != 0)
            return CarStatus.Meatball;
        if (car.Surface == TrackSurface.OffTrack && time - t.OffTrackSince > _options.OffTrackDelaySec)
            return CarStatus.OffTrack;
        // Fora de corrida, NotInWorld é só "na garagem" (conferido no jogo, docs/06): sem REB nem DC.
        if (isRace && t.Towed)
            return CarStatus.Towed;
        if (isRace && car.Surface == TrackSurface.NotInWorld)
            return CarStatus.Disconnected;
        if ((car.Flags & RaceFlags.Blue) != 0)
            return CarStatus.Blue;
        return CarStatus.None;
    }

    private void Publish(RaceSnapshot s, bool isRace)
    {
        var byCarIdx = new CarTracking?[MaxCars];
        foreach (var car in s.Cars)
        {
            if ((uint)car.CarIdx >= MaxCars)
                continue;
            ref var t = ref _tracks[car.CarIdx];
            int? start = t.StartClassPosition > 0 ? t.StartClassPosition : QualifyClassPosition(s.Session, car.CarIdx);
            int? gained = isRace && start is > 0 && t.ClassPosition > 0 ? start - t.ClassPosition : null;
            byCarIdx[car.CarIdx] = new CarTracking(car.CarIdx, t.PitStops, t.InPitLane, t.StintLaps, t.StintSec,
                t.TireAgeLaps, start, gained, t.Status, RecentAverage(car.CarIdx, t), t.LeftPits);
        }
        _current = new TrackingSnapshot(s.Sequence, byCarIdx);
    }

    private static int? QualifyClassPosition(SessionInfo session, int carIdx)
    {
        foreach (var r in session.QualifyResults)
            if (r.CarIdx == carIdx)
                return r.ClassPosition;
        return null;
    }

    private void Reset(SessionInfo session)
    {
        Array.Clear(_tracks);
        Array.Clear(_recentLaps);
        _subSessionId = session.SubSessionId;
        _sessionNum = session.SessionNum;
        _sawPreRace = false;
        _raceStarted = false;
        _lastPublishAt = double.NegativeInfinity;
    }

    private struct Track
    {
        public bool Seen;
        public int PitStops;
        public int StintStartLap;
        public double StintStartTime;
        public int TireStartLap;
        public double StallEnteredAt;
        public double LastStopSec;
        public bool CompoundChanged;
        public bool Towed;
        public double OffTrackSince;
        public int StartClassPosition;
        public int ClassPosition;
        public TrackSurface LastSurface;
        public TrackSurface LastInWorldSurface;
        public bool LastOnPitRoad;
        public int? LastCompound;
        public double LastLapSeen;
        public bool PitThisLap;
        public int RecentCount;
        public bool LeftPits;
        public bool FromGarage;
        public double GarageSince;

        public CarStatus Status;
        public bool InPitLane;
        public int StintLaps;
        public double StintSec;
        public int TireAgeLaps;

        public void Start(CarState car, double time)
        {
            Seen = true;
            StintStartLap = car.LapCompleted;
            StintStartTime = time;
            TireStartLap = car.LapCompleted;
            OffTrackSince = double.NaN;
            GarageSince = double.NaN;
            LastSurface = car.Surface;
            LastInWorldSurface = car.Surface == TrackSurface.NotInWorld ? TrackSurface.NotInWorld : car.Surface;
            LastOnPitRoad = car.OnPitRoad;
            LastCompound = car.TireCompound;
            LastLapSeen = car.LastLapSec ?? 0; // a volta que já estava lá quando o app viu o carro não conta
        }
    }
}
