using PitWall.Connectors.IRacing.Sdk;
using PitWall.Connectors.IRacing.Session;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing.Tests;

public class SnapshotBuilderTests
{
    private static (FakeSdkMemory Mem, SdkReader Reader, SessionInfo Session) Setup()
    {
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        var reader = new SdkReader(mem);
        var session = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), 1, 1);
        return (mem, reader, session);
    }

    private static RaceSnapshot BuildFrame(FakeSdkMemory mem, SdkReader reader, SessionInfo session, int tick = 1)
    {
        mem.Commit(tick);
        reader.TryReadFrame().Should().BeTrue();
        return new SnapshotBuilder().Build(reader, session, tick, new DateTime(2026, 10, 8, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Player_fuel_inputs_and_laps()
    {
        var (mem, reader, session) = Setup();
        mem.Set("PlayerCarIdx", 3).Set("FuelLevel", 61.4).Set("FuelLevelPct", 0.614).Set("FuelUsePerHour", 75)
            .Set("Throttle", 0.8).Set("Brake", 0.1).Set("Clutch", 1).Set("Gear", 4).Set("Speed", 50)
            .Set("Lap", 41).Set("LapCompleted", 40).Set("LapDistPct", 0.4).Set("LapLastLapTime", 137.5)
            .Set("LapBestLapTime", -1).Set("PlayerCarMyIncidentCount", 4);

        var p = BuildFrame(mem, reader, session).Player;

        p.FuelLiters.Should().BeApproximately(61.4, 1e-4);
        p.FuelUseLitersPerHour.Should().BeApproximately(100, 1e-4); // 75 kg/h ÷ 0,75 kg/L
        p.FuelCapacityLiters.Should().Be(100);
        p.FuelMaxAllowedLiters.Should().BeApproximately(90, 1e-9);
        p.Throttle.Should().BeApproximately(0.8, 1e-6);
        p.Clutch.Should().Be(0, "embreagem engatada = pedal solto");
        p.Gear.Should().Be(4);
        p.Lap.Should().Be(41);
        p.LapDistPct.Should().BeApproximately(0.4, 1e-6);
        p.LastLapSec.Should().BeApproximately(137.5, 1e-4);
        p.BestLapSec.Should().BeNull("o SDK manda -1 quando não há volta");
        p.IncidentCount.Should().Be(4);
    }

    [Fact]
    public void Deltas_are_null_when_not_ok()
    {
        var (mem, reader, session) = Setup();
        mem.Set("LapDeltaToBestLap", -0.35).Set("LapDeltaToBestLap_OK", 1)
            .Set("LapDeltaToSessionLastlLap", 0.2).Set("LapDeltaToSessionLastlLap_OK", 0);

        var p = BuildFrame(mem, reader, session).Player;

        p.DeltaToBest.Should().BeApproximately(-0.35, 1e-6);
        p.DeltaToLast.Should().BeNull();
        p.DeltaToOptimal.Should().BeNull("a variável não existe nesta memória");
    }

    [Fact]
    public void One_car_per_driver_with_positions_and_status()
    {
        var (mem, reader, session) = Setup();
        mem.Set("PlayerCarIdx", 3)
            .Set("CarIdxPosition", 1, 1).Set("CarIdxClassPosition", 1, 1)
            .Set("CarIdxPosition", 2, 2).Set("CarIdxClassPosition", 1, 2)
            .Set("CarIdxPosition", 3, 3).Set("CarIdxClassPosition", 2, 3)
            .Set("CarIdxLapDistPct", 0.52, 2).Set("CarIdxF2Time", 12.46, 3)
            .Set("CarIdxOnPitRoad", 1, 2).Set("CarIdxTrackSurface", 1, 2)
            .Set("CarIdxTrackSurface", 3, 3).Set("CarIdxTrackSurface", -1, 1)
            .Set("CarIdxSessionFlags", 0x00010000 | 0x00000020, 3)
            .Set("CarIdxLastLapTime", 136.9, 2).Set("CarIdxLastLapTime", -1, 3);

        var snap = BuildFrame(mem, reader, session);

        snap.Cars.Select(c => c.CarIdx).Should().Equal(1, 2, 3);
        snap.PlayerCarIdx.Should().Be(3);
        snap.PlayerCar!.Driver.Name.Should().Be("Rafael Almeida");
        snap.PlayerCar.Position.Should().Be(3);
        snap.PlayerCar.ClassPosition.Should().Be(2);
        snap.PlayerCar.GapToLeaderSec.Should().BeApproximately(12.46, 1e-4);
        snap.PlayerCar.Flags.Should().Be(RaceFlags.Black | RaceFlags.Blue);
        snap.PlayerCar.LastLapSec.Should().BeNull();

        var lando = snap.FindCar(2)!;
        lando.OnPitRoad.Should().BeTrue();
        lando.Surface.Should().Be(TrackSurface.InPitStall);
        lando.LapDistPct.Should().BeApproximately(0.52, 1e-6);
        lando.LastLapSec.Should().BeApproximately(136.9, 1e-4);

        snap.FindCar(1)!.Surface.Should().Be(TrackSurface.NotInWorld);
    }

    [Fact]
    public void Practice_uses_f2time_as_best_lap_and_gap_to_fastest()
    {
        // Treino real (Oulton Park, 2026-10-08): F2Time = melhor volta; BestLapTime = -1 para quem está na garagem.
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        var reader = new SdkReader(mem);
        var practice = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), 1, 0);
        mem.Set("CarIdxF2Time", 65.644, 1).Set("CarIdxBestLapTime", -1, 1)
            .Set("CarIdxF2Time", 65.665, 2).Set("CarIdxBestLapTime", 65.665, 2)
            .Set("CarIdxF2Time", 0, 3).Set("CarIdxBestLapTime", -1, 3);

        var snap = BuildFrame(mem, reader, practice);

        snap.FindCar(1)!.BestLapSec.Should().BeApproximately(65.644, 1e-4);
        snap.FindCar(1)!.GapToLeaderSec.Should().BeApproximately(0, 1e-6);
        snap.FindCar(2)!.GapToLeaderSec.Should().BeApproximately(0.021, 1e-4);
        snap.FindCar(3)!.BestLapSec.Should().BeNull("sem volta válida");
        snap.FindCar(3)!.GapToLeaderSec.Should().BeNull();
    }

    [Fact]
    public void Race_keeps_f2time_as_gap_to_leader()
    {
        var (mem, reader, race) = Setup();
        mem.Set("CarIdxF2Time", 0, 1).Set("CarIdxF2Time", 3.99, 2).Set("CarIdxBestLapTime", -1, 2);

        var snap = BuildFrame(mem, reader, race);

        snap.FindCar(2)!.GapToLeaderSec.Should().BeApproximately(3.99, 1e-4);
        snap.FindCar(2)!.BestLapSec.Should().BeNull("na corrida o F2Time não é tempo de volta");
    }

    [Fact]
    public void Session_state_and_weather()
    {
        var (mem, reader, session) = Setup();
        mem.Set("SessionNum", 1).Set("SessionState", 4).Set("SessionTimeRemain", 1500.5)
            .Set("SessionLapsRemainEx", 32767).Set("SessionFlags", 0x4000)
            .Set("TrackTempCrew", 31.2).Set("AirTemp", 22).Set("RelativeHumidity", 0.55).Set("TrackWetness", 1);

        var snap = BuildFrame(mem, reader, session);

        snap.State.Phase.Should().Be(SessionPhase.Racing);
        snap.State.TimeRemainingSec.Should().Be(1500.5);
        snap.State.LapsRemaining.Should().BeNull("32767 = sem limite");
        snap.State.Flags.Should().Be(RaceFlags.Caution);
        snap.Weather.TrackTempC.Should().BeApproximately(31.2, 1e-4);
        snap.Weather.HumidityPct.Should().BeApproximately(55, 1e-4);
        snap.Weather.Wetness.Should().Be(TrackWetness.Dry);
    }

    [Fact]
    public void Pit_service_flags_and_instance_reuse()
    {
        var (mem, reader, session) = Setup();
        mem.Set("PitSvFlags", 0x1F).Set("PitSvFuel", 82.3);
        var builder = new SnapshotBuilder();
        mem.Commit(1);
        reader.TryReadFrame();
        var a = builder.Build(reader, session, 1, DateTime.UtcNow).Player.PitService;
        mem.Commit(2);
        reader.TryReadFrame();
        var b = builder.Build(reader, session, 2, DateTime.UtcNow).Player.PitService;

        a!.Flags.Should().Be(PitServiceFlags.AllTires | PitServiceFlags.Fuel);
        a.FuelToAddLiters.Should().BeApproximately(82.3, 1e-4);
        b.Should().BeSameAs(a);
    }

    [Fact]
    public void Pit_service_is_unknown_without_the_variables()
    {
        // O simulador (e um jogo sem menu de pit) não tem PitSvFlags/PitSvFuel: o Combustível não pode dizer "sem
        // abastecer" (docs/05 §5.1.9). Antes, virava "nada marcado, 0 L".
        var vars = FakeSdkMemory.StandardVars().Where(v => v.Item1 is not ("PitSvFlags" or "PitSvFuel"));
        var mem = new FakeSdkMemory(vars, SampleSessionInfo.Multiclass);
        var reader = new SdkReader(mem);
        var session = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), 1, 1);

        BuildFrame(mem, reader, session).Player.PitService.Should().BeNull();
    }

    [Fact]
    public void Pit_service_with_fuel_unchecked_keeps_the_liters()
    {
        // Oulton Park (2026-11-14): depois do reabastecimento o jogo desmarca o combustível e mantém os 106 L.
        var (mem, reader, session) = Setup();
        mem.Set("PitSvFlags", 0x0F | 0x40).Set("PitSvFuel", 106);
        var pit = BuildFrame(mem, reader, session).Player.PitService!;
        pit.Flags.HasFlag(PitServiceFlags.Fuel).Should().BeFalse();
        pit.FuelToAddLiters.Should().Be(106);
    }

    [Theory]
    [InlineData(3.0, 3)]
    [InlineData(2.5, 3)]
    [InlineData(0.0, 0)]
    public void Traction_control_level_from_the_setting(double setting, int expected)
    {
        var (mem, reader, session) = Setup();
        mem.Set("dcTractionControl", setting);

        BuildFrame(mem, reader, session).Player.TractionControlLevel.Should().Be(expected);
    }

    [Fact]
    public void Traction_control_level_is_null_in_a_car_without_it()
    {
        var vars = FakeSdkMemory.StandardVars().Where(v => v.Item1 != "dcTractionControl");
        var mem = new FakeSdkMemory(vars, SampleSessionInfo.Multiclass);
        var reader = new SdkReader(mem);
        var session = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), 1, 1);

        BuildFrame(mem, reader, session).Player.TractionControlLevel.Should().BeNull("a variável não existe nesse carro");
    }
}
