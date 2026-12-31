namespace PitWall.Connectors.IRacing.Session;

// Espelho mínimo do YAML do SessionInfo. Todos os escalares como texto: o iRacing mistura números com
// unidades ("5.51 km", "2700.0000 sec") e palavras ("unlimited"); a conversão fica no parser.
#pragma warning disable CS8618 // preenchido pelo YamlDotNet

internal sealed class SessionInfoDocument
{
    public WeekendInfoDoc? WeekendInfo { get; set; }
    public SessionListDoc? SessionInfo { get; set; }
    public QualifyResultsDoc? QualifyResultsInfo { get; set; }
    public SplitTimeInfoDoc? SplitTimeInfo { get; set; }
    public DriverInfoDoc? DriverInfo { get; set; }
}

/// <summary>Setores da pista: onde cada um começa, em fração da volta (docs/06).</summary>
internal sealed class SplitTimeInfoDoc
{
    public List<SectorDoc>? Sectors { get; set; }
}

internal sealed class SectorDoc
{
    public string? SectorNum { get; set; }
    public string? SectorStartPct { get; set; }
}

internal sealed class WeekendInfoDoc
{
    public string? TrackName { get; set; }
    public string? TrackID { get; set; }
    public string? TrackDisplayName { get; set; }
    public string? TrackConfigName { get; set; }
    public string? TrackLength { get; set; }
    public string? SubSessionID { get; set; }
    public string? SeriesID { get; set; }
    public string? TeamRacing { get; set; }
    public WeekendOptionsDoc? WeekendOptions { get; set; }
}

internal sealed class WeekendOptionsDoc
{
    public string? IncidentLimit { get; set; }
}

internal sealed class SessionListDoc
{
    public List<SessionDoc>? Sessions { get; set; }
}

internal sealed class SessionDoc
{
    public string? SessionNum { get; set; }
    public string? SessionLaps { get; set; }
    public string? SessionTime { get; set; }
    public string? SessionType { get; set; }
    public string? SessionName { get; set; }
}

internal sealed class QualifyResultsDoc
{
    public List<ResultDoc>? Results { get; set; }
}

internal sealed class ResultDoc
{
    public string? Position { get; set; }
    public string? ClassPosition { get; set; }
    public string? CarIdx { get; set; }
}

internal sealed class DriverInfoDoc
{
    public string? DriverCarIdx { get; set; }
    public string? DriverCarFuelMaxLtr { get; set; }
    public string? DriverCarMaxFuelPct { get; set; }
    public string? DriverCarFuelKgPerLtr { get; set; }
    public string? DriverCarEstLapTime { get; set; }

    // Luzes de troca do carro do jogador, em RPM (docs/06; conferidas nas gravações de 2026-11-14). O
    // DriverCarSLLastRPM (a última luz) fica de fora: a barra do Inputs não usa.
    public string? DriverCarIdleRPM { get; set; }
    public string? DriverCarRedLine { get; set; }
    public string? DriverCarSLFirstRPM { get; set; }
    public string? DriverCarSLShiftRPM { get; set; }
    public string? DriverCarSLBlinkRPM { get; set; }

    public List<DriverDoc>? Drivers { get; set; }
}

internal sealed class DriverDoc
{
    public string? CarIdx { get; set; }
    public string? UserName { get; set; }
    public string? AbbrevName { get; set; }
    public string? Initials { get; set; }
    public string? UserID { get; set; }
    public string? TeamID { get; set; }
    public string? TeamName { get; set; }
    public string? CarNumber { get; set; }
    public string? CarPath { get; set; }
    /// <summary>País escolhido pelo piloto ("Brazil"); antes de 2024, o clube regional.</summary>
    public string? FlairName { get; set; }
    public string? ClubName { get; set; }
    public string? CarScreenName { get; set; }
    public string? CarScreenNameShort { get; set; }
    public string? CarClassID { get; set; }
    public string? CarClassShortName { get; set; }
    public string? CarClassRelSpeed { get; set; }
    public string? CarClassColor { get; set; }
    public string? CarIsPaceCar { get; set; }
    public string? IsSpectator { get; set; }
    public string? IRating { get; set; }
    public string? LicString { get; set; }
}
