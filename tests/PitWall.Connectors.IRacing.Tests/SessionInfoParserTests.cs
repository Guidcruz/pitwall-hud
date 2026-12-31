using PitWall.Connectors.IRacing.Session;
using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing.Tests;

public class SessionInfoParserTests
{
    private static SessionInfo Race() =>
        SessionInfoParser.Build(SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), version: 3, sessionNum: 1);

    [Fact]
    public void Reads_track_and_session()
    {
        var s = Race();
        s.TrackName.Should().Be("Circuit de Spa-Francorchamps");
        s.TrackConfig.Should().Be("Grand Prix Pits");
        s.TrackLengthKm.Should().Be(6.93);
        s.SessionName.Should().Be("RACE");
        s.Kind.Should().Be(SessionKind.Race);
        s.SubSessionId.Should().Be(71234567);
        s.SeriesId.Should().Be(545);
        s.TrackId.Should().Be(524);
        s.Version.Should().Be(3);
        s.IncidentLimit.Should().Be(17);
    }

    [Fact]
    public void Time_limited_race_is_timed()
    {
        var s = Race();
        s.IsTimed.Should().BeTrue();
        s.TotalLaps.Should().BeNull();
        s.TotalTimeSec.Should().Be(2700);
    }

    [Fact]
    public void Picks_the_session_by_number()
    {
        var practice = SessionInfoParser.Build(
            SessionInfoParser.ParseDocument(SampleSessionInfo.Multiclass), 1, sessionNum: 0);
        practice.Kind.Should().Be(SessionKind.Practice);
        practice.TotalTimeSec.Should().Be(1200);
    }

    [Fact]
    public void Filters_pace_car_and_spectators()
    {
        Race().Drivers.Select(d => d.CarIdx).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Survives_names_with_colon_hash_quotes_and_apostrophe()
    {
        var lando = Race().FindDriver(2)!;
        lando.Name.Should().Be("Lando \"LP\" Pereira: #1 Fan");
        lando.TeamName.Should().Be("Equipe d'Ouro: Racing #27");
        lando.Number.Should().Be("27");
        lando.ShortName.Should().Be("Pereira, L");
    }

    [Fact]
    public void Classes_ordered_fastest_first_with_color()
    {
        var classes = Race().Classes;
        classes.Select(c => c.ShortName).Should().Equal("GTP", "GT3 Class");
        classes[0].Color.Should().Be(0xFFDA59u);
        classes[1].Color.Should().Be(0xFF5C8Au);
        Race().Multiclass.Should().BeTrue();
    }

    [Fact]
    public void Drivers_share_their_class_instance()
    {
        var s = Race();
        s.FindDriver(2)!.Class.Should().BeSameAs(s.FindDriver(3)!.Class);
    }

    [Fact]
    public void Reads_rating_license_and_car()
    {
        var max = Race().FindDriver(1)!;
        max.IRating.Should().Be(4521);
        max.License.Should().Be(new License(LicenseClass.A, 4.12, "A 4.12"));
        max.CarName.Should().Be("Porsche 963 GTP");
        max.CarNameShort.Should().Be("963 GTP");
        max.CarPath.Should().Be("porsche963gtp");
    }

    [Fact]
    public void Test_session_placeholder_irating_is_no_rating()
    {
        // Sessão de teste (visto no jogo em 2026-10-08): IRating 1 e "R 0.01" só para preencher.
        var yaml = """
            DriverInfo:
             Drivers:
             - CarIdx: 0
               UserName: Jogador D Teste
               CarNumber: "64"
               CarClassID: 1
               IRating: 1
               LicString: R 0.01
            """;
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 0);
        s.Drivers.Single().IRating.Should().BeNull();
        s.Drivers.Single().License.Should().BeNull("\"R 0.01\" com iRating 1 é só preenchimento");
    }

    [Theory]
    [InlineData("R 0.00", 0, false)]      // IA (Oulton Park, 2026-11-14)
    [InlineData("R 0.01", 1, false)]      // sessão de teste (2026-10-08)
    [InlineData("R 0.00", null, false)]
    [InlineData("R 0.00", 1350, true)]    // piloto de verdade, com iRating: a licença fica
    [InlineData("R 2.50", 0, true)]       // SR de verdade: fica
    [InlineData("D 0.00", 0, true)]       // só a "R" de preenchimento sai
    [InlineData("A 3.41", 2400, true)]
    public void Placeholder_license_is_no_license(string text, int? iRating, bool kept) =>
        (SessionInfoParser.DriverLicense(text, iRating) is not null).Should().Be(kept);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Session_against_the_ai_has_no_rating(int session)
    {
        // Oulton Park (2026-11-14): 33 pilotos da IA com IRating 0 e "R 0.00", e você com 1 e "R 0.01".
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SessionYamlSamples.Oulton(session)), 1, session);

        s.Drivers.Should().HaveCount(33, "32 da IA e você; o pace car fica de fora");
        s.Drivers.Should().OnlyContain(d => d.IRating == null && d.License == null);
        TableSessionRules.For(s).HasRating.Should().BeFalse("o Standings e o Relative tiram o bloco Lic/iR/±iR");
        TableSessionRules.For(s).RaceSession.Should().Be(session == 2, "treino, quali e corrida");
    }

    [Fact]
    public void Qualify_results_start_at_one()
    {
        Race().QualifyResults.Should().Equal(
            new ResultPosition(1, 1, 1),
            new ResultPosition(2, 2, 1),
            new ResultPosition(3, 3, 2));
    }

    [Fact]
    public void Player_car_fuel()
    {
        var car = Race().PlayerCar;
        car.FuelCapacityLiters.Should().Be(100);
        car.MaxFuelPct.Should().Be(0.9);
        car.FuelMaxAllowedLiters.Should().BeApproximately(90, 1e-9);
        car.FuelKgPerLiter.Should().Be(0.75);
        car.EstLapTimeSec.Should().Be(137.42);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Oulton_mercedes_shift_lights(int session)
    {
        // Mercedes-AMG GT3 em Oulton Park (2026-11-14): os mesmos valores no treino, na quali e na corrida.
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(SessionYamlSamples.Oulton(session)), 1, session);
        s.PlayerCar.ShiftLights.Should().Be(new ShiftLightRpm(Idle: 1447, First: 6600, Shift: 7200, Blink: 7777, Top: 7900));
    }

    [Fact]
    public void Winton_mx5_shift_lights()
    {
        // O bloco do carro do YAML do treino em Winton (2026-11-14, Mazda MX-5 Cup), como o jogo mandou.
        const string yaml = """
            ---
            DriverInfo:
             DriverCarIdx: 38
             DriverCarIsElectric: 0
             DriverCarIdleRPM: 875.000
             DriverCarRedLine: 7525.000
             DriverCarEngCylinderCount: 4
             DriverCarFuelKgPerLtr: 0.750
             DriverCarFuelMaxLtr: 44.987
             DriverCarMaxFuelPct: 1.000
             DriverCarGearNumForward: 6
             DriverCarShiftAid: Antistall_Clutch_Throttle
             DriverCarSLFirstRPM: 5600.000
             DriverCarSLShiftRPM: 7200.000
             DriverCarSLLastRPM: 7200.000
             DriverCarSLBlinkRPM: 7700.000
             DriverCarEstLapTime: 86.9685
            ...
            """;
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 0);
        s.PlayerCar.ShiftLights.Should().Be(new ShiftLightRpm(Idle: 875, First: 5600, Shift: 7200, Blink: 7700, Top: 7525));
        s.PlayerCar.FuelCapacityLiters.Should().Be(44.987);
    }

    [Fact]
    public void Without_the_shift_lights_there_is_no_bar() =>
        Race().PlayerCar.ShiftLights.Should().BeNull("o YAML de exemplo não traz as luzes de troca");

    [Theory]
    [InlineData("A 3.41", LicenseClass.A, 3.41)]
    [InlineData("R 0.00", LicenseClass.R, 0.0)]
    [InlineData("P 4.99", LicenseClass.Pro, 4.99)]
    [InlineData("WC 4.99", LicenseClass.Pro, 4.99)]
    public void Parses_license(string text, LicenseClass cls, double sr)
    {
        var lic = SessionInfoParser.ParseLicense(text)!;
        lic.Class.Should().Be(cls);
        lic.SafetyRating.Should().Be(sr);
    }

    [Theory]
    [InlineData("Race", SessionKind.Race)]
    [InlineData("Heat Race", SessionKind.Race)]
    [InlineData("Lone Qualify", SessionKind.Qualify)]
    [InlineData("Open Qualify", SessionKind.Qualify)]
    [InlineData("Warmup", SessionKind.Warmup)]
    [InlineData("Offline Testing", SessionKind.Practice)]
    [InlineData("Practice", SessionKind.Practice)]
    public void Maps_session_type(string type, SessionKind expected) =>
        SessionInfoParser.ParseKind(type).Should().Be(expected);

    [Fact]
    public void Unlimited_incidents_and_laps_race()
    {
        var yaml = """
            WeekendInfo:
             TrackDisplayName: Interlagos
             TrackLength: 4.31 km
             WeekendOptions:
              IncidentLimit: unlimited
            SessionInfo:
             Sessions:
             - SessionNum: 0
               SessionLaps: 30
               SessionTime: unlimited
               SessionType: Race
               SessionName: RACE
            """;
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 0);
        s.IncidentLimit.Should().BeNull();
        s.TotalLaps.Should().Be(30);
        s.TotalTimeSec.Should().BeNull();
        s.IsTimed.Should().BeFalse();
        s.Drivers.Should().BeEmpty();
        s.SectorStarts.Should().BeNull("sem SplitTimeInfo, o overlay Setores usa os terços");
    }

    [Fact]
    public void Track_sectors_come_in_number_order()
    {
        // Formato do SplitTimeInfo do jogo (docs/06); os setores podem vir fora de ordem.
        var yaml = """
            WeekendInfo:
             TrackDisplayName: Circuito de Navarra
            SplitTimeInfo:
             Sectors:
             - SectorNum: 0
               SectorStartPct: 0.000000
             - SectorNum: 2
               SectorStartPct: 0.684512
             - SectorNum: 1
               SectorStartPct: 0.341200
            """;
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 0);
        s.SectorStarts.Should().Equal(0.0, 0.3412, 0.684512);
    }
}
