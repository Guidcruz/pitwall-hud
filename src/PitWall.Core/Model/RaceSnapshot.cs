namespace PitWall.Core.Model;

/// <summary>
/// Foto imutável da corrida num instante (docs/01 §Modelo comum). O conector publica uma por frame;
/// overlays e cálculos leem só isto, nunca o SDK do jogo. Campos que o jogo não fornece ficam nulos.
/// Unidades em SI: litros, m/s, °C, segundos, radianos.
/// </summary>
public sealed record RaceSnapshot(
    long Sequence,
    double SessionTime,
    DateTime CapturedAtUtc,
    SessionInfo Session,
    SessionState State,
    WeatherState Weather,
    PlayerState Player,
    IReadOnlyList<CarState> Cars,
    int PlayerCarIdx)
{
    public CarState? PlayerCar => FindCar(PlayerCarIdx);

    /// <summary>Com índice, não com foreach: pela interface, o foreach aloca um enumerador a cada chamada (regra 6).</summary>
    public CarState? FindCar(int carIdx)
    {
        var cars = Cars;
        for (var i = 0; i < cars.Count; i++)
        {
            if (cars[i].CarIdx == carIdx)
                return cars[i];
        }
        return null;
    }
}

public sealed record SessionState(
    int SessionNum,
    SessionPhase Phase,
    RaceFlags Flags,
    double? TimeRemainingSec,
    int? LapsRemaining,
    double? TimeOfDaySec,
    bool IsReplay);

public sealed record WeatherState(
    double? TrackTempC,
    double? AirTempC,
    double? WindSpeedMs,
    double? WindDirRad,
    double? HumidityPct,
    double? FogPct,
    double? PrecipitationPct,
    TrackWetness Wetness,
    int? Skies);

/// <param name="PitService">
/// O que está marcado no menu de pit (o Combustível compara com o que manda pôr, docs/05 §5.1.9); nulo quando o jogo
/// não informa.
/// </param>
/// <param name="TractionControlLevel">
/// Regulagem do controle de tração escolhida pelo piloto (não diz quando ele age): 0 = desligado; nulo = o carro não
/// tem TC (docs/04 §4).
/// </param>
public sealed record PlayerState(
    double FuelLiters,
    double? FuelPct,
    double? FuelUseLitersPerHour,
    double FuelCapacityLiters,
    double FuelMaxAllowedLiters,
    double Throttle,
    double Brake,
    double Clutch,
    double SteeringRad,
    int Gear,
    double SpeedMs,
    double Rpm,
    bool AbsActive,
    int Lap,
    int LapCompleted,
    double LapDistPct,
    double? CurrentLapSec,
    double? LastLapSec,
    double? BestLapSec,
    double? DeltaToBest,
    double? DeltaToSessionBest,
    double? DeltaToLast,
    double? DeltaToOptimal,
    int IncidentCount,
    int TeamIncidentCount,
    PitServiceRequest? PitService,
    bool IsOnTrack,
    bool InGarage,
    bool IsOnTrackCar,
    NearbyCars NearbyCars,
    double? YawNorthRad,
    int? TireCompound,
    double? SteeringMaxRad = null,
    int? TractionControlLevel = null);

/// <summary>O menu de pit: o que está marcado (pneus, combustível, reparo) e quantos litros pôr.</summary>
/// <param name="FuelToAddLiters">
/// Litros no menu. Continua com o valor mesmo com o combustível desmarcado (<see cref="PitServiceFlags.Fuel"/>).
/// </param>
public sealed record PitServiceRequest(PitServiceFlags Flags, double FuelToAddLiters)
{
    public static PitServiceRequest None { get; } = new(PitServiceFlags.None, 0);
}

/// <param name="Position">Posição geral (0 = ainda sem posição).</param>
/// <param name="GapToLeaderSec">
/// Corrida: distância em tempo para o líder, como o jogo calcula. Treino/classificação: diferença entre a melhor
/// volta do carro e a melhor volta da sessão (docs/11). Nula quando não se aplica.
/// </param>
public sealed record CarState(
    Driver Driver,
    int Position,
    int ClassPosition,
    int Lap,
    int LapCompleted,
    double LapDistPct,
    double? LastLapSec,
    double? BestLapSec,
    double? EstTimeSec,
    double? GapToLeaderSec,
    bool OnPitRoad,
    TrackSurface Surface,
    RaceFlags Flags,
    int? TireCompound,
    int? FastRepairsUsed)
{
    public int CarIdx => Driver.CarIdx;
}
