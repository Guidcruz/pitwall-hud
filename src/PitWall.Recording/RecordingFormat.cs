using MessagePack;
using MessagePack.Resolvers;
using PitWall.Core.Model;

namespace PitWall.Recording;

/// <summary>
/// Arquivo .pwrec: "PWREC" + versão (1 byte), seguido de registros [tipo (1 byte)][tamanho (int32)][MessagePack+LZ4].
/// O SessionInfo (pilotos, pista) é gravado só quando muda; cada frame guarda só o que varia.
/// </summary>
internal static class RecordingFormat
{
    public static readonly byte[] Magic = "PWREC"u8.ToArray();
    public const byte Version = 1;

    public const byte KindHeader = 1;
    public const byte KindSession = 2;
    public const byte KindFrame = 3;

    public static readonly MessagePackSerializerOptions Options = ContractlessStandardResolver.Options
        .WithCompression(MessagePackCompression.Lz4BlockArray)
        .WithSecurity(MessagePackSecurity.UntrustedData);
}

public sealed record RecordingHeader(
    string GameId,
    string GameName,
    ConnectorCapabilities Capabilities,
    DateTime StartedAtUtc,
    double TargetHz,
    string AppVersion);

[MessagePackObject]
public sealed class FrameRecord
{
    [Key(0)] public long Sequence { get; set; }
    [Key(1)] public double SessionTime { get; set; }
    [Key(2)] public DateTime CapturedAtUtc { get; set; }
    [Key(3)] public int SessionVersion { get; set; }
    [Key(4)] public SessionState State { get; set; } = null!;
    [Key(5)] public WeatherState Weather { get; set; } = null!;
    [Key(6)] public PlayerState Player { get; set; } = null!;
    [Key(7)] public int PlayerCarIdx { get; set; }
    [Key(8)] public CarFrame[] Cars { get; set; } = [];

    public static FrameRecord From(RaceSnapshot s)
    {
        var cars = new CarFrame[s.Cars.Count];
        for (var i = 0; i < cars.Length; i++)
            cars[i] = CarFrame.From(s.Cars[i]);
        return new FrameRecord
        {
            Sequence = s.Sequence,
            SessionTime = s.SessionTime,
            CapturedAtUtc = s.CapturedAtUtc,
            SessionVersion = s.Session.Version,
            State = s.State,
            Weather = s.Weather,
            Player = s.Player,
            PlayerCarIdx = s.PlayerCarIdx,
            Cars = cars,
        };
    }

    public RaceSnapshot ToSnapshot(SessionInfo session)
    {
        var cars = new List<CarState>(Cars.Length);
        foreach (var c in Cars)
        {
            var driver = session.FindDriver(c.CarIdx);
            if (driver is not null)
                cars.Add(c.ToCarState(driver));
        }
        return new RaceSnapshot(Sequence, SessionTime, CapturedAtUtc, session, State, Weather, Player, cars,
            PlayerCarIdx);
    }
}

/// <summary>Parte de <see cref="CarState"/> que muda a cada frame (o piloto vem do SessionInfo).</summary>
[MessagePackObject]
public sealed class CarFrame
{
    [Key(0)] public int CarIdx { get; set; }
    [Key(1)] public int Position { get; set; }
    [Key(2)] public int ClassPosition { get; set; }
    [Key(3)] public int Lap { get; set; }
    [Key(4)] public int LapCompleted { get; set; }
    [Key(5)] public double LapDistPct { get; set; }
    [Key(6)] public double? LastLapSec { get; set; }
    [Key(7)] public double? BestLapSec { get; set; }
    [Key(8)] public double? EstTimeSec { get; set; }
    [Key(9)] public double? GapToLeaderSec { get; set; }
    [Key(10)] public bool OnPitRoad { get; set; }
    [Key(11)] public TrackSurface Surface { get; set; }
    [Key(12)] public RaceFlags Flags { get; set; }
    [Key(13)] public int? TireCompound { get; set; }
    [Key(14)] public int? FastRepairsUsed { get; set; }

    public static CarFrame From(CarState c) => new()
    {
        CarIdx = c.CarIdx,
        Position = c.Position,
        ClassPosition = c.ClassPosition,
        Lap = c.Lap,
        LapCompleted = c.LapCompleted,
        LapDistPct = c.LapDistPct,
        LastLapSec = c.LastLapSec,
        BestLapSec = c.BestLapSec,
        EstTimeSec = c.EstTimeSec,
        GapToLeaderSec = c.GapToLeaderSec,
        OnPitRoad = c.OnPitRoad,
        Surface = c.Surface,
        Flags = c.Flags,
        TireCompound = c.TireCompound,
        FastRepairsUsed = c.FastRepairsUsed,
    };

    public CarState ToCarState(Driver driver) => new(driver, Position, ClassPosition, Lap, LapCompleted,
        LapDistPct, LastLapSec, BestLapSec, EstTimeSec, GapToLeaderSec, OnPitRoad, Surface, Flags, TireCompound,
        FastRepairsUsed);
}
