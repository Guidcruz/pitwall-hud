using PitWall.Connectors.IRacing.Sdk;
using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing;

/// <summary>
/// Converte o frame de telemetria do iRacing em <see cref="RaceSnapshot"/>. As variáveis são localizadas uma vez
/// por layout; variáveis que não existem viram campos nulos. Nomes conferidos em docs/06.
/// </summary>
internal sealed class SnapshotBuilder
{
    private int _layoutVersion = -1;
    private PitServiceRequest _lastPitService = PitServiceRequest.None;

    // Sessão
    private SdkVar _sessionTime, _sessionNum, _sessionState, _sessionFlags, _sessionTimeRemain,
        _sessionLapsRemainEx, _sessionTimeOfDay, _isReplayPlaying, _playerCarIdx;

    // Clima
    private SdkVar _trackTempCrew, _trackTemp, _airTemp, _windVel, _windDir, _humidity, _fog,
        _precipitation, _trackWetness, _skies;

    // Jogador
    private SdkVar _steeringMax, _tractionControl;
    private SdkVar _fuelLevel, _fuelLevelPct, _fuelUsePerHour, _throttle, _brake, _clutch, _steering, _gear,
        _speed, _rpm, _abs, _lap, _lapCompleted, _lapDistPct, _lapCurrent, _lapLast, _lapBest,
        _deltaBest, _deltaBestOk, _deltaSessionBest, _deltaSessionBestOk, _deltaLast, _deltaLastOk,
        _deltaOptimal, _deltaOptimalOk, _incidents, _teamIncidents, _pitSvFlags, _pitSvFuel,
        _isOnTrack, _isInGarage, _isOnTrackCar, _carLeftRight, _yawNorth, _playerTire;

    // Todos os carros (arrays por CarIdx)
    private SdkVar _carLap, _carLapCompleted, _carLapDistPct, _carPosition, _carClassPosition, _carF2Time,
        _carEstTime, _carLastLap, _carBestLap, _carOnPitRoad, _carSurface, _carFlags, _carTire, _carFastRepairs;

    public int ReadSessionNum(SdkReader r)
    {
        Bind(r);
        return r.GetInt(_sessionNum) ?? 0;
    }

    public RaceSnapshot Build(SdkReader r, SessionInfo session, long sequence, DateTime capturedAtUtc)
    {
        Bind(r);
        var playerCarIdx = r.GetInt(_playerCarIdx) ?? -1;

        // Em treino/classificação/warmup o iRacing guarda em CarIdxF2Time o MELHOR TEMPO de cada carro
        // (é por ele que ordena), não a distância para o líder. Conferido no jogo em 2026-10-08.
        var rankedByLapTime = session.Kind != SessionKind.Race;
        var fastest = double.MaxValue;
        if (rankedByLapTime)
        {
            foreach (var driver in session.Drivers)
                if (r.GetDouble(_carF2Time, driver.CarIdx) is > 0 and var t && t < fastest)
                    fastest = t;
        }

        var cars = new CarState[session.Drivers.Count];
        for (var i = 0; i < cars.Length; i++)
            cars[i] = BuildCar(r, session.Drivers[i], rankedByLapTime, fastest);

        return new RaceSnapshot(
            Sequence: sequence,
            SessionTime: r.GetDouble(_sessionTime) ?? 0,
            CapturedAtUtc: capturedAtUtc,
            Session: session,
            State: BuildState(r),
            Weather: BuildWeather(r),
            Player: BuildPlayer(r, session.PlayerCar),
            Cars: cars,
            PlayerCarIdx: playerCarIdx);
    }

    private CarState BuildCar(SdkReader r, Driver driver, bool rankedByLapTime, double fastestLapSec)
    {
        var i = driver.CarIdx;
        var f2Time = r.GetDouble(_carF2Time, i);
        var bestLap = PositiveTime(r.GetDouble(_carBestLap, i));
        double? gap = f2Time;
        if (rankedByLapTime)
        {
            // CarIdxBestLapTime vem -1 para quem está na garagem; o melhor tempo da sessão fica no F2Time.
            bestLap ??= PositiveTime(f2Time);
            gap = f2Time is > 0 && fastestLapSec < double.MaxValue ? f2Time - fastestLapSec : null;
        }

        return new CarState(
            Driver: driver,
            Position: r.GetInt(_carPosition, i) ?? 0,
            ClassPosition: r.GetInt(_carClassPosition, i) ?? 0,
            Lap: r.GetInt(_carLap, i) ?? 0,
            LapCompleted: r.GetInt(_carLapCompleted, i) ?? 0,
            LapDistPct: r.GetDouble(_carLapDistPct, i) ?? -1,
            LastLapSec: PositiveTime(r.GetDouble(_carLastLap, i)),
            BestLapSec: bestLap,
            EstTimeSec: r.GetDouble(_carEstTime, i),
            GapToLeaderSec: gap,
            OnPitRoad: r.GetBool(_carOnPitRoad, i) ?? false,
            Surface: MapSurface(r.GetInt(_carSurface, i)),
            Flags: MapFlags(r.GetInt(_carFlags, i)),
            TireCompound: r.GetInt(_carTire, i),
            FastRepairsUsed: r.GetInt(_carFastRepairs, i));
    }

    private SessionState BuildState(SdkReader r)
    {
        var timeRemain = r.GetDouble(_sessionTimeRemain);
        var lapsRemain = r.GetInt(_sessionLapsRemainEx);
        return new SessionState(
            SessionNum: r.GetInt(_sessionNum) ?? 0,
            Phase: (r.GetInt(_sessionState) ?? 0) is var s and >= 0 and <= 6 ? (SessionPhase)s : SessionPhase.Invalid,
            Flags: MapFlags(r.GetInt(_sessionFlags)),
            TimeRemainingSec: timeRemain is >= 0 and < SdkLayout.UnlimitedTimeSec ? timeRemain : null,
            LapsRemaining: lapsRemain is >= 0 and < SdkLayout.UnlimitedLaps ? lapsRemain : null,
            TimeOfDaySec: r.GetDouble(_sessionTimeOfDay),
            IsReplay: r.GetBool(_isReplayPlaying) ?? false);
    }

    private WeatherState BuildWeather(SdkReader r)
    {
        var wetness = r.GetInt(_trackWetness);
        return new WeatherState(
            TrackTempC: r.GetDouble(_trackTempCrew) ?? r.GetDouble(_trackTemp),
            AirTempC: r.GetDouble(_airTemp),
            WindSpeedMs: r.GetDouble(_windVel),
            WindDirRad: r.GetDouble(_windDir),
            HumidityPct: r.GetDouble(_humidity) * 100,
            FogPct: r.GetDouble(_fog) * 100,
            PrecipitationPct: r.GetDouble(_precipitation) * 100,
            Wetness: wetness is >= 0 and <= 7 ? (TrackWetness)wetness : TrackWetness.Unknown,
            Skies: r.GetInt(_skies));
    }

    private PlayerState BuildPlayer(SdkReader r, PlayerCarInfo car)
    {
        var fuelUseKgPerHour = r.GetDouble(_fuelUsePerHour);
        return new PlayerState(
            FuelLiters: r.GetDouble(_fuelLevel) ?? 0,
            FuelPct: r.GetDouble(_fuelLevelPct),
            FuelUseLitersPerHour: car.FuelKgPerLiter > 0 ? fuelUseKgPerHour / car.FuelKgPerLiter : null,
            FuelCapacityLiters: car.FuelCapacityLiters,
            FuelMaxAllowedLiters: car.FuelMaxAllowedLiters,
            Throttle: r.GetDouble(_throttle) ?? 0,
            Brake: r.GetDouble(_brake) ?? 0,
            // O SDK informa a embreagem como "engatada" (1 = pedal solto). Guardamos a posição do pedal.
            // (verificar com o jogo)
            Clutch: r.GetDouble(_clutch) is { } engaged ? 1 - engaged : 0,
            SteeringRad: r.GetDouble(_steering) ?? 0,
            Gear: r.GetInt(_gear) ?? 0,
            SpeedMs: r.GetDouble(_speed) ?? 0,
            Rpm: r.GetDouble(_rpm) ?? 0,
            AbsActive: r.GetBool(_abs) ?? false,
            Lap: r.GetInt(_lap) ?? 0,
            LapCompleted: r.GetInt(_lapCompleted) ?? 0,
            LapDistPct: r.GetDouble(_lapDistPct) ?? 0,
            CurrentLapSec: r.GetDouble(_lapCurrent),
            LastLapSec: PositiveTime(r.GetDouble(_lapLast)),
            BestLapSec: PositiveTime(r.GetDouble(_lapBest)),
            DeltaToBest: Delta(r, _deltaBest, _deltaBestOk),
            DeltaToSessionBest: Delta(r, _deltaSessionBest, _deltaSessionBestOk),
            DeltaToLast: Delta(r, _deltaLast, _deltaLastOk),
            DeltaToOptimal: Delta(r, _deltaOptimal, _deltaOptimalOk),
            IncidentCount: r.GetInt(_incidents) ?? 0,
            TeamIncidentCount: r.GetInt(_teamIncidents) ?? 0,
            PitService: BuildPitService(r),
            IsOnTrack: r.GetBool(_isOnTrack) ?? false,
            InGarage: r.GetBool(_isInGarage) ?? false,
            IsOnTrackCar: r.GetBool(_isOnTrackCar) ?? false,
            NearbyCars: (r.GetInt(_carLeftRight) ?? 0) is var lr and >= 0 and <= 6 ? (NearbyCars)lr : NearbyCars.Off,
            YawNorthRad: r.GetDouble(_yawNorth),
            TireCompound: r.GetInt(_playerTire),
            SteeringMaxRad: r.GetDouble(_steeringMax),
            // Só a regulagem: o SDK não informa quando o TC age. Sem a variável (carro sem TC), nulo.
            TractionControlLevel: TractionControl.Level(r.GetDouble(_tractionControl)));
    }

    /// <summary>Menu de pit (docs/06); nulo sem as duas variáveis, para o Combustível não dizer "sem abastecer" à toa.</summary>
    private PitServiceRequest? BuildPitService(SdkReader r)
    {
        if (r.GetInt(_pitSvFlags) is not { } raw || r.GetDouble(_pitSvFuel) is not { } fuel)
            return null;
        var flags = PitServiceFlags.None;
        if ((raw & 0x01) != 0) flags |= PitServiceFlags.LeftFrontTire;
        if ((raw & 0x02) != 0) flags |= PitServiceFlags.RightFrontTire;
        if ((raw & 0x04) != 0) flags |= PitServiceFlags.LeftRearTire;
        if ((raw & 0x08) != 0) flags |= PitServiceFlags.RightRearTire;
        if ((raw & 0x10) != 0) flags |= PitServiceFlags.Fuel;
        if ((raw & 0x20) != 0) flags |= PitServiceFlags.WindshieldTearoff;
        if ((raw & 0x40) != 0) flags |= PitServiceFlags.FastRepair;

        // Muda raramente: reaproveita a instância para não alocar a cada frame.
        if (_lastPitService.Flags != flags || _lastPitService.FuelToAddLiters != fuel)
            _lastPitService = new PitServiceRequest(flags, fuel);
        return _lastPitService;
    }

    /// <summary>Bits de irsdk_Flags → <see cref="RaceFlags"/>.</summary>
    internal static RaceFlags MapFlags(int? raw)
    {
        if (raw is not { } bits || bits == 0)
            return RaceFlags.None;
        var f = RaceFlags.None;
        var u = unchecked((uint)bits);
        if ((u & 0x00000001) != 0) f |= RaceFlags.Checkered;
        if ((u & 0x00000002) != 0) f |= RaceFlags.White;
        if ((u & 0x00000004) != 0) f |= RaceFlags.Green;
        if ((u & 0x00000008) != 0) f |= RaceFlags.Yellow;
        if ((u & 0x00000010) != 0) f |= RaceFlags.Red;
        if ((u & 0x00000020) != 0) f |= RaceFlags.Blue;
        if ((u & 0x00000040) != 0) f |= RaceFlags.Debris;
        if ((u & 0x00000100) != 0) f |= RaceFlags.YellowWaving;
        if ((u & 0x00000200) != 0) f |= RaceFlags.OneLapToGreen;
        if ((u & 0x00004000) != 0) f |= RaceFlags.Caution;
        if ((u & 0x00008000) != 0) f |= RaceFlags.CautionWaving;
        if ((u & 0x00010000) != 0) f |= RaceFlags.Black;
        if ((u & 0x00020000) != 0) f |= RaceFlags.Disqualify;
        if ((u & 0x00080000) != 0) f |= RaceFlags.Furled;
        if ((u & 0x00100000) != 0) f |= RaceFlags.Repair;
        return f;
    }

    /// <summary>irsdk_TrkSurf: -1 fora do mundo, 0 fora da pista, 1 box, 2 entrando no pit, 3 na pista.</summary>
    internal static TrackSurface MapSurface(int? raw) => raw switch
    {
        0 => TrackSurface.OffTrack,
        1 => TrackSurface.InPitStall,
        2 => TrackSurface.ApproachingPits,
        3 => TrackSurface.OnTrack,
        _ => TrackSurface.NotInWorld,
    };

    private static double? PositiveTime(double? seconds) => seconds is > 0 ? seconds : null;

    private static double? Delta(SdkReader r, SdkVar value, SdkVar ok) =>
        r.GetBool(ok) == true ? r.GetDouble(value) : null;

    private void Bind(SdkReader r)
    {
        if (r.LayoutVersion == _layoutVersion)
            return;
        _layoutVersion = r.LayoutVersion;

        _sessionTime = r.Find("SessionTime");
        _sessionNum = r.Find("SessionNum");
        _sessionState = r.Find("SessionState");
        _sessionFlags = r.Find("SessionFlags");
        _sessionTimeRemain = r.Find("SessionTimeRemain");
        _sessionLapsRemainEx = r.Find("SessionLapsRemainEx");
        _sessionTimeOfDay = r.Find("SessionTimeOfDay");
        _isReplayPlaying = r.Find("IsReplayPlaying");
        _playerCarIdx = r.Find("PlayerCarIdx");

        _trackTempCrew = r.Find("TrackTempCrew");
        _trackTemp = r.Find("TrackTemp");
        _airTemp = r.Find("AirTemp");
        _windVel = r.Find("WindVel");
        _windDir = r.Find("WindDir");
        _humidity = r.Find("RelativeHumidity");
        _fog = r.Find("FogLevel");
        _precipitation = r.Find("Precipitation");
        _trackWetness = r.Find("TrackWetness");
        _skies = r.Find("Skies");

        _fuelLevel = r.Find("FuelLevel");
        _fuelLevelPct = r.Find("FuelLevelPct");
        _fuelUsePerHour = r.Find("FuelUsePerHour");
        _throttle = r.Find("Throttle");
        _brake = r.Find("Brake");
        _clutch = r.Find("Clutch");
        _steering = r.Find("SteeringWheelAngle");
        _steeringMax = r.Find("SteeringWheelAngleMax");
        _gear = r.Find("Gear");
        _speed = r.Find("Speed");
        _rpm = r.Find("RPM");
        _abs = r.Find("BrakeABSactive");
        _tractionControl = r.Find("dcTractionControl");
        _lap = r.Find("Lap");
        _lapCompleted = r.Find("LapCompleted");
        _lapDistPct = r.Find("LapDistPct");
        _lapCurrent = r.Find("LapCurrentLapTime");
        _lapLast = r.Find("LapLastLapTime");
        _lapBest = r.Find("LapBestLapTime");
        _deltaBest = r.Find("LapDeltaToBestLap");
        _deltaBestOk = r.Find("LapDeltaToBestLap_OK");
        _deltaSessionBest = r.Find("LapDeltaToSessionBestLap");
        _deltaSessionBestOk = r.Find("LapDeltaToSessionBestLap_OK");
        _deltaLast = r.Find("LapDeltaToSessionLastlLap");
        _deltaLastOk = r.Find("LapDeltaToSessionLastlLap_OK");
        _deltaOptimal = r.Find("LapDeltaToOptimalLap");
        _deltaOptimalOk = r.Find("LapDeltaToOptimalLap_OK");
        _incidents = r.Find("PlayerCarMyIncidentCount");
        _teamIncidents = r.Find("PlayerCarTeamIncidentCount");
        _pitSvFlags = r.Find("PitSvFlags");
        _pitSvFuel = r.Find("PitSvFuel");
        _isOnTrack = r.Find("IsOnTrack");
        _isInGarage = r.Find("IsInGarage");
        _isOnTrackCar = r.Find("IsOnTrackCar");
        _carLeftRight = r.Find("CarLeftRight");
        _yawNorth = r.Find("YawNorth");
        _playerTire = r.Find("PlayerTireCompound");

        _carLap = r.Find("CarIdxLap");
        _carLapCompleted = r.Find("CarIdxLapCompleted");
        _carLapDistPct = r.Find("CarIdxLapDistPct");
        _carPosition = r.Find("CarIdxPosition");
        _carClassPosition = r.Find("CarIdxClassPosition");
        _carF2Time = r.Find("CarIdxF2Time");
        _carEstTime = r.Find("CarIdxEstTime");
        _carLastLap = r.Find("CarIdxLastLapTime");
        _carBestLap = r.Find("CarIdxBestLapTime");
        _carOnPitRoad = r.Find("CarIdxOnPitRoad");
        _carSurface = r.Find("CarIdxTrackSurface");
        _carFlags = r.Find("CarIdxSessionFlags");
        _carTire = r.Find("CarIdxTireCompound");
        _carFastRepairs = r.Find("CarIdxFastRepairsUsed");
    }
}
