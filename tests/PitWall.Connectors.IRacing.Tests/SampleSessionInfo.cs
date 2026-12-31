using System.Globalization;
using System.Text;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// SessionInfo no formato do iRacing (resumido). Inclui as armadilhas conhecidas: nome com ':' e '#',
/// apóstrofo, pace car, espectador, valores com unidade e "unlimited".
/// </summary>
internal static class SampleSessionInfo
{
    /// <summary>
    /// Corrida com o pace car e <paramref name="cars"/> carros em duas classes (CarIdx 1 a N; o primeiro quarto é GTP,
    /// o resto GT3), como o SdkSimulator com --drivers. O jogador é o CarIdx <paramref name="playerCarIdx"/>.
    /// </summary>
    public static string Grid(int cars, int playerCarIdx)
    {
        var sb = new StringBuilder();
        sb.AppendLine("---");
        sb.AppendLine("WeekendInfo:");
        sb.AppendLine(" TrackName: spa 2024 up");
        sb.AppendLine(" TrackDisplayName: Circuit de Spa-Francorchamps");
        sb.AppendLine(" TrackLength: 6.93 km");
        sb.AppendLine(" SubSessionID: 71234568");
        sb.AppendLine(" TeamRacing: 0");
        sb.AppendLine(" NumCarClasses: 2");
        sb.AppendLine("SessionInfo:");
        sb.AppendLine(" Sessions:");
        sb.AppendLine(" - SessionNum: 0");
        sb.AppendLine("   SessionLaps: unlimited");
        sb.AppendLine("   SessionTime: 2700.0000 sec");
        sb.AppendLine("   SessionType: Race");
        sb.AppendLine("   SessionName: RACE");
        sb.AppendLine("DriverInfo:");
        sb.AppendLine(CultureInfo.InvariantCulture, $" DriverCarIdx: {playerCarIdx}");
        sb.AppendLine(" DriverCarFuelKgPerLtr: 0.750");
        sb.AppendLine(" DriverCarFuelMaxLtr: 100.000");
        sb.AppendLine(" DriverCarMaxFuelPct: 1.000");
        sb.AppendLine(" DriverCarEstLapTime: 136.8000");
        sb.AppendLine(" Drivers:");
        sb.AppendLine(" - CarIdx: 0");
        sb.AppendLine("   UserName: Pace Car");
        sb.AppendLine("   CarIsPaceCar: 1");
        for (var i = 1; i <= cars; i++)
        {
            var gtp = i <= cars / 4;
            sb.AppendLine(CultureInfo.InvariantCulture, $" - CarIdx: {i}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"   UserName: Piloto {i} Sobrenome");
            sb.AppendLine("   AbbrevName: Sobrenome, P");
            sb.AppendLine(CultureInfo.InvariantCulture, $"   UserID: {1000 + i}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"   CarNumber: \"{100 + i}\"");
            sb.AppendLine($"   CarScreenName: {(gtp ? "Porsche 963 GTP" : "Ferrari 296 GT3")}");
            sb.AppendLine($"   CarScreenNameShort: {(gtp ? "963 GTP" : "296 GT3")}");
            sb.AppendLine($"   CarClassID: {(gtp ? 4029 : 2708)}");
            sb.AppendLine($"   CarClassShortName: {(gtp ? "GTP" : "GT3")}");
            sb.AppendLine($"   CarClassRelSpeed: {(gtp ? 90 : 60)}");
            sb.AppendLine($"   CarClassColor: {(gtp ? "0xffda59" : "0xff5c8a")}");
            sb.AppendLine("   CarIsPaceCar: 0");
            sb.AppendLine("   IsSpectator: 0");
            sb.AppendLine(CultureInfo.InvariantCulture, $"   IRating: {4500 - 80 * i}");
            sb.AppendLine("   LicString: B 3.21");
        }
        sb.AppendLine("...");
        return sb.ToString();
    }

    public const string Multiclass = """
        ---
        WeekendInfo:
         TrackName: spa 2024 up
         TrackID: 524
         TrackLength: 6.93 km
         TrackDisplayName: Circuit de Spa-Francorchamps
         TrackDisplayShortName: Spa
         TrackConfigName: Grand Prix Pits
         TrackCity: Stavelot
         TrackCountry: Belgium
         SeriesID: 545
         SessionID: 0
         SubSessionID: 71234567
         TeamRacing: 0
         NumCarClasses: 2
         WeekendOptions:
          NumStarters: 4
          IncidentLimit: 17

        SessionInfo:
         Sessions:
         - SessionNum: 0
           SessionLaps: unlimited
           SessionTime: 1200.0000 sec
           SessionNumLapsToAvg: 0
           SessionType: Practice
           SessionName: PRACTICE
           ResultsPositions:
         - SessionNum: 1
           SessionLaps: unlimited
           SessionTime: 2700.0000 sec
           SessionType: Race
           SessionName: RACE
           ResultsPositions:

        QualifyResultsInfo:
         Results:
         - Position: 0
           ClassPosition: 0
           CarIdx: 1
           FastestLap: 3
           FastestTime: 133.1234
         - Position: 1
           ClassPosition: 0
           CarIdx: 2
           FastestLap: 2
           FastestTime: 136.5
         - Position: 2
           ClassPosition: 1
           CarIdx: 3
           FastestLap: 2
           FastestTime: 137.0

        DriverInfo:
         DriverCarIdx: 3
         DriverUserID: 111
         DriverCarFuelKgPerLtr: 0.750
         DriverCarFuelMaxLtr: 100.000
         DriverCarMaxFuelPct: 0.900
         DriverCarEstLapTime: 137.4200
         Drivers:
         - CarIdx: 0
           UserName: Pace Car
           AbbrevName: Car, P
           Initials: PC
           UserID: -1
           TeamID: 0
           TeamName: Pace Car
           CarNumber: "0"
           CarPath: safety pcporsche911cup
           CarScreenName: safety pcporsche911cup
           CarClassID: 11
           CarClassShortName:
           CarIsPaceCar: 1
           IsSpectator: 0
           IRating: 0
           LicString: R 0.00
         - CarIdx: 1
           UserName: Max Okafor
           AbbrevName: Okafor, M
           Initials: MO
           UserID: 222
           TeamID: 0
           TeamName: Max Okafor
           CarNumber: "7"
           CarPath: porsche963gtp
           CarScreenName: Porsche 963 GTP
           CarScreenNameShort: 963 GTP
           CarClassID: 4029
           CarClassShortName: GTP
           CarClassRelSpeed: 90
           CarClassColor: 0xffda59
           CarIsPaceCar: 0
           IsSpectator: 0
           IRating: 4521
           LicString: A 4.12
         - CarIdx: 2
           UserName: Lando "LP" Pereira: #1 Fan
           AbbrevName: Pereira, L
           Initials: LP
           UserID: 333
           TeamID: 0
           TeamName: Equipe d'Ouro: Racing #27
           CarNumber: "27"
           CarPath: ferrari296gt3
           CarScreenName: Ferrari 296 GT3
           CarScreenNameShort: 296 GT3
           CarClassID: 2708
           CarClassShortName: GT3 Class
           CarClassRelSpeed: 60
           CarClassColor: 0xff5c8a
           CarIsPaceCar: 0
           IsSpectator: 0
           IRating: 2412
           LicString: B 3.21
         - CarIdx: 3
           UserName: Rafael Almeida
           AbbrevName: Almeida, R
           Initials: RA
           UserID: 111
           TeamID: 0
           TeamName: Rafael Almeida
           CarNumber: "91"
           CarPath: bmwm4gt3
           CarScreenName: BMW M4 GT3
           CarScreenNameShort: M4 GT3
           CarClassID: 2708
           CarClassShortName: GT3 Class
           CarClassRelSpeed: 60
           CarClassColor: 0xff5c8a
           CarIsPaceCar: 0
           IsSpectator: 0
           IRating: 1987
           LicString: C 2.50
         - CarIdx: 4
           UserName: Ana Spectator
           AbbrevName: Spectator, A
           Initials: AS
           UserID: 444
           CarNumber: "0"
           CarScreenName: Ferrari 296 GT3
           CarClassID: 2708
           CarIsPaceCar: 0
           IsSpectator: 1
           IRating: 1500
           LicString: D 1.00

        SplitTimeInfo:
         Sectors:
         - SectorNum: 0
           SectorStartPct: 0.000000
        ...
        """;
}
