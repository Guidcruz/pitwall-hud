namespace PitWall.Core.Model;

/// <summary>
/// Dados da sessão que mudam raramente (pista, pilotos, classes). A mesma instância é reaproveitada entre
/// snapshots até o jogo mudar as informações ou a sessão (treino → classificação → corrida).
/// Pace car e espectadores já vêm filtrados.
/// </summary>
public sealed record SessionInfo(
    int Version,
    long SubSessionId,
    int SessionNum,
    string SessionName,
    SessionKind Kind,
    string TrackName,
    string? TrackConfig,
    double TrackLengthKm,
    bool IsTimed,
    int? TotalLaps,
    double? TotalTimeSec,
    int? IncidentLimit,
    bool IsTeamRace,
    IReadOnlyList<CarClass> Classes,
    IReadOnlyList<Driver> Drivers,
    IReadOnlyList<ResultPosition> QualifyResults,
    PlayerCarInfo PlayerCar,
    long SeriesId = 0,
    int? TrackId = null,
    IReadOnlyList<double>? SectorStarts = null)
{
    public bool Multiclass => Classes.Count > 1;

    public Driver? FindDriver(int carIdx)
    {
        foreach (var driver in Drivers)
            if (driver.CarIdx == carIdx)
                return driver;
        return null;
    }

    public static SessionInfo Empty { get; } = new(
        0, 0, 0, "", SessionKind.Unknown, "", null, 0, false, null, null, null, false,
        [], [], [], PlayerCarInfo.Empty);
}

/// <param name="Color">Cor da classe no formato 0xRRGGBB, quando o jogo informa.</param>
/// <param name="RelativeSpeed">Quanto maior, mais rápida a classe (para ordenar grupos).</param>
public sealed record CarClass(int Id, string ShortName, uint? Color, double? RelativeSpeed);

public sealed record Driver(
    int CarIdx,
    string Number,
    string Name,
    string ShortName,
    string Initials,
    string? TeamName,
    string? CountryCode,
    CarClass Class,
    string CarName,
    string? CarNameShort,
    string? CarPath,
    int? IRating,
    License? License,
    long UserId,
    long TeamId);

/// <param name="Text">Como o jogo mostra, ex.: "A 3.41".</param>
public sealed record License(LicenseClass Class, double SafetyRating, string Text);

/// <summary>Resultado da classificação. Posições sempre começam em 1.</summary>
public sealed record ResultPosition(int CarIdx, int Position, int ClassPosition);

/// <param name="ShiftLights">
/// RPM das luzes de troca do carro, já conferidas (<see cref="Calc.ShiftLight.Create"/>); nulo quando o jogo não
/// informa. É a barra de RPM do Inputs (docs/04 §4, docs/05 §5.22).
/// </param>
public sealed record PlayerCarInfo(
    double FuelCapacityLiters,
    double MaxFuelPct,
    double FuelKgPerLiter,
    double? EstLapTimeSec,
    ShiftLightRpm? ShiftLights = null)
{
    /// <summary>Quanto o regulamento deixa abastecer (tanque × limite da série).</summary>
    public double FuelMaxAllowedLiters => FuelCapacityLiters * MaxFuelPct;

    public static PlayerCarInfo Empty { get; } = new(0, 1, 0, null);
}

/// <summary>
/// Onde as luzes de troca do carro acendem, em RPM (docs/05 §5.22). Monte com <see cref="Calc.ShiftLight.Create"/>,
/// que confere os valores.
/// </summary>
/// <param name="Idle">Marcha lenta: o começo da barra (0 quando o jogo não informa).</param>
/// <param name="First">A primeira luz acende: "perto da troca".</param>
/// <param name="Shift">O ponto de troca.</param>
/// <param name="Blink">As luzes piscam; nulo quando o carro não pisca acima do ponto de troca.</param>
/// <param name="Top">O fim da barra: o limite do motor (a faixa vermelha) ou, sem ele, o maior valor acima.</param>
public sealed record ShiftLightRpm(double Idle, double First, double Shift, double? Blink, double Top);
