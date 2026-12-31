using PitWall.Core.Model;

namespace PitWall.Core.Tests;

/// <summary>Montagem rápida de pilotos, carros e snapshots para os testes de cálculo.</summary>
internal static class TestData
{
    public static readonly CarClass Gt3 = new(2708, "GT3", 0xFF5C8A, 60);
    public static readonly CarClass Gtp = new(4029, "GTP", 0xFFDA59, 90);

    public static Driver Driver(int carIdx, CarClass? cls = null, int? iRating = 2000) =>
        new(carIdx, carIdx.ToString(), $"Piloto {carIdx}", $"P{carIdx}", "PP", null, null, cls ?? Gt3,
            "Ferrari 296 GT3", null, null, iRating, null, carIdx, 0);

    public static CarState Car(
        int carIdx, int position = 1, int classPosition = 1, int lapCompleted = 0, double pct = 0,
        double? gap = 0, bool onPitRoad = false, TrackSurface surface = TrackSurface.OnTrack,
        RaceFlags flags = RaceFlags.None, int? tire = 0, CarClass? cls = null, Driver? driver = null) =>
        new(driver ?? Driver(carIdx, cls), position, classPosition, lapCompleted + 1, lapCompleted, pct,
            null, null, null, gap, onPitRoad, surface, flags, tire, null);

    public static SessionInfo Session(SessionKind kind = SessionKind.Race, int sessionNum = 1,
        IReadOnlyList<Driver>? drivers = null, IReadOnlyList<ResultPosition>? qualify = null) =>
        SessionInfo.Empty with
        {
            Kind = kind,
            SessionNum = sessionNum,
            SubSessionId = 1,
            TrackName = "Spa",
            Drivers = drivers ?? [],
            Classes = [Gt3],
            QualifyResults = qualify ?? [],
        };

    public static readonly PlayerState Player = new(50, 0.5, null, 100, 100, 0, 0, 0, 0, 0, 0, 0, false, 1, 0, 0,
        null, null, null, null, null, null, null, 0, 0, PitServiceRequest.None, true, false, true, NearbyCars.Clear,
        null, null);

    public static RaceSnapshot Snapshot(double time, SessionInfo session, SessionPhase phase, params CarState[] cars) =>
        new(0, time, DateTime.UnixEpoch.AddSeconds(time), session,
            new SessionState(session.SessionNum, phase, RaceFlags.Green, null, null, null, false),
            new WeatherState(null, null, null, null, null, null, null, TrackWetness.Dry, null),
            Player, cars, cars.Length > 0 ? cars[0].CarIdx : -1);
}
