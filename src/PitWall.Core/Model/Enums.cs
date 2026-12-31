namespace PitWall.Core.Model;

/// <summary>Tipo da sessão atual.</summary>
public enum SessionKind
{
    Unknown,
    Practice,
    Qualify,
    Warmup,
    Race,
}

/// <summary>Fase da sessão (largada, bandeirada…).</summary>
public enum SessionPhase
{
    Invalid,
    GetInCar,
    Warmup,
    ParadeLaps,
    Racing,
    Checkered,
    CoolDown,
}

/// <summary>Onde o carro está.</summary>
public enum TrackSurface
{
    NotInWorld,
    OffTrack,
    InPitStall,
    ApproachingPits,
    OnTrack,
}

/// <summary>Bandeiras da sessão ou de um carro.</summary>
[Flags]
public enum RaceFlags : uint
{
    None = 0,
    Green = 1 << 0,
    Yellow = 1 << 1,
    YellowWaving = 1 << 2,
    Caution = 1 << 3,
    CautionWaving = 1 << 4,
    Red = 1 << 5,
    White = 1 << 6,
    Checkered = 1 << 7,
    Blue = 1 << 8,
    Black = 1 << 9,
    Disqualify = 1 << 10,
    /// <summary>Meatball: dano que obriga a ir ao box.</summary>
    Repair = 1 << 11,
    Furled = 1 << 12,
    Debris = 1 << 13,
    OneLapToGreen = 1 << 14,
}

/// <summary>Carros ao lado do jogador (Radar).</summary>
public enum NearbyCars
{
    Off,
    Clear,
    Left,
    Right,
    LeftAndRight,
    TwoLeft,
    TwoRight,
}

/// <summary>Serviços marcados no menu de pit.</summary>
[Flags]
public enum PitServiceFlags
{
    None = 0,
    LeftFrontTire = 1 << 0,
    RightFrontTire = 1 << 1,
    LeftRearTire = 1 << 2,
    RightRearTire = 1 << 3,
    Fuel = 1 << 4,
    WindshieldTearoff = 1 << 5,
    FastRepair = 1 << 6,
    AllTires = LeftFrontTire | RightFrontTire | LeftRearTire | RightRearTire,
}

public enum TrackWetness
{
    Unknown,
    Dry,
    MostlyDry,
    VeryLightlyWet,
    LightlyWet,
    ModeratelyWet,
    VeryWet,
    ExtremelyWet,
}

public enum LicenseClass
{
    R,
    D,
    C,
    B,
    A,
    Pro,
}

/// <summary>O que um conector consegue fornecer; as telas escondem o que não existe (docs/01 §Vários jogos).</summary>
[Flags]
public enum ConnectorCapabilities
{
    None = 0,
    IRating = 1 << 0,
    License = 1 << 1,
    TireCompound = 1 << 2,
    CarFlags = 1 << 3,
    CountryCode = 1 << 4,
    TrackWetness = 1 << 5,
    PitService = 1 << 6,
    TeamRacing = 1 << 7,
}
