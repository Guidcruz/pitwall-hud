using System.Globalization;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using YamlDotNet.Serialization;

namespace PitWall.Connectors.IRacing.Session;

/// <summary>Converte o YAML do SessionInfo do iRacing no <see cref="SessionInfo"/> comum.</summary>
internal static class SessionInfoParser
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .IgnoreUnmatchedProperties()
        .Build();

    /// <summary>Recorta (<see cref="SessionInfoYamlFilter"/>) e lê o YAML como o jogo manda.</summary>
    public static SessionInfoDocument ParseDocument(string yaml) => ParseCropped(SessionInfoYamlFilter.Crop(yaml));

    /// <summary>Lê um YAML já recortado pelo <see cref="SessionInfoYamlFilter"/> (textos livres já entre aspas).</summary>
    public static SessionInfoDocument ParseCropped(string croppedYaml) =>
        Deserializer.Deserialize<SessionInfoDocument>(croppedYaml) ?? new SessionInfoDocument();

    /// <summary>Monta o <see cref="SessionInfo"/> da sessão <paramref name="sessionNum"/>.</summary>
    public static SessionInfo Build(SessionInfoDocument doc, int version, int sessionNum)
    {
        var weekend = doc.WeekendInfo;
        var session = doc.SessionInfo?.Sessions?.FirstOrDefault(s => Int(s.SessionNum) == sessionNum)
                      ?? doc.SessionInfo?.Sessions?.LastOrDefault();

        var laps = Int(session?.SessionLaps);
        var totalLaps = laps is > 0 and < SdkLayout.UnlimitedLaps ? laps : null;
        var time = Number(session?.SessionTime);
        var totalTime = time is > 0 and < SdkLayout.UnlimitedTimeSec ? time : null;

        var (classes, drivers) = BuildDrivers(doc.DriverInfo?.Drivers);
        var info = doc.DriverInfo;

        return new SessionInfo(
            Version: version,
            SubSessionId: Long(weekend?.SubSessionID) ?? 0,
            SessionNum: sessionNum,
            SessionName: session?.SessionName ?? "",
            Kind: ParseKind(session?.SessionType),
            TrackName: NonEmpty(weekend?.TrackDisplayName) ?? NonEmpty(weekend?.TrackName) ?? "",
            TrackConfig: NonEmpty(weekend?.TrackConfigName),
            TrackLengthKm: Number(weekend?.TrackLength) ?? 0,
            IsTimed: totalLaps is null && totalTime is not null,
            TotalLaps: totalLaps,
            TotalTimeSec: totalTime,
            IncidentLimit: Int(weekend?.WeekendOptions?.IncidentLimit),
            IsTeamRace: Int(weekend?.TeamRacing) == 1,
            Classes: classes,
            Drivers: drivers,
            QualifyResults: BuildQualifyResults(doc.QualifyResultsInfo?.Results),
            PlayerCar: new PlayerCarInfo(
                FuelCapacityLiters: Number(info?.DriverCarFuelMaxLtr) ?? 0,
                MaxFuelPct: Number(info?.DriverCarMaxFuelPct) ?? 1,
                FuelKgPerLiter: Number(info?.DriverCarFuelKgPerLtr) ?? 0,
                EstLapTimeSec: Number(info?.DriverCarEstLapTime),
                ShiftLights: ShiftLight.Create(Number(info?.DriverCarIdleRPM), Number(info?.DriverCarSLFirstRPM),
                    Number(info?.DriverCarSLShiftRPM), Number(info?.DriverCarSLBlinkRPM), Number(info?.DriverCarRedLine))),
            SeriesId: Long(weekend?.SeriesID) ?? 0,
            TrackId: Int(weekend?.TrackID),
            SectorStarts: BuildSectors(doc.SplitTimeInfo?.Sectors));
    }

    /// <summary>
    /// Início de cada setor, na ordem dos números (SplitTimeInfo, docs/06); nulo sem setores. A validação (começa em 0,
    /// crescente) fica em <see cref="Core.Tracking.SectorTimes.StartsFor"/>, que cai para os terços.
    /// </summary>
    private static IReadOnlyList<double>? BuildSectors(List<SectorDoc>? sectors)
    {
        if (sectors is not { Count: > 0 })
            return null;
        var list = sectors
            .Select(s => (Num: Int(s.SectorNum), Start: Number(s.SectorStartPct)))
            .Where(s => s.Num is not null && s.Start is not null)
            .OrderBy(s => s.Num)
            .Select(s => s.Start!.Value)
            .ToList();
        return list.Count > 0 ? list : null;
    }

    internal static SessionKind ParseKind(string? sessionType)
    {
        if (string.IsNullOrEmpty(sessionType))
            return SessionKind.Unknown;
        if (sessionType.Contains("Race", StringComparison.OrdinalIgnoreCase))
            return SessionKind.Race;
        if (sessionType.Contains("Qualify", StringComparison.OrdinalIgnoreCase))
            return SessionKind.Qualify;
        if (sessionType.Contains("Warmup", StringComparison.OrdinalIgnoreCase))
            return SessionKind.Warmup;
        if (sessionType.Contains("Practice", StringComparison.OrdinalIgnoreCase)
            || sessionType.Contains("Testing", StringComparison.OrdinalIgnoreCase))
            return SessionKind.Practice;
        return SessionKind.Unknown;
    }

    /// <summary>"A 3.41" → classe A, SR 3,41. "P"/"WC" → Pro.</summary>
    internal static License? ParseLicense(string? licString)
    {
        if (string.IsNullOrWhiteSpace(licString))
            return null;
        var parts = licString.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        LicenseClass? cls = parts[0].ToUpperInvariant() switch
        {
            "R" => LicenseClass.R,
            "D" => LicenseClass.D,
            "C" => LicenseClass.C,
            "B" => LicenseClass.B,
            "A" => LicenseClass.A,
            "P" or "PWC" or "WC" or "PRO" => LicenseClass.Pro,
            _ => null,
        };
        if (cls is null)
            return null;
        var sr = parts.Length > 1 ? Number(parts[1]) ?? 0 : 0;
        return new License(cls.Value, sr, licString.Trim());
    }

    /// <summary>
    /// Licença do piloto, sem a de preenchimento: com iRating 0 ou 1, "R 0.00" (IA, corrida em Oulton Park em
    /// 2026-11-14) e "R 0.01" (sessão de teste, 2026-10-08) não são licença de verdade e ficam nulas, como o iRating.
    /// Assim uma sessão contra a IA fica "sem rating" e as tabelas tiram a pílula (docs/04 §1 e §2).
    /// </summary>
    internal static License? DriverLicense(string? licString, int? iRating)
    {
        var license = ParseLicense(licString);
        return license is { Class: LicenseClass.R, SafetyRating: <= 0.01 } && iRating is not > 1 ? null : license;
    }

    /// <summary>"0xffda59" → 0xFFDA59.</summary>
    internal static uint? ParseColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var hex = value.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            hex = hex[2..];
        return uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
            ? rgb & 0xFFFFFF
            : null;
    }

    private static (IReadOnlyList<CarClass>, IReadOnlyList<Driver>) BuildDrivers(List<DriverDoc>? docs)
    {
        var classes = new Dictionary<int, CarClass>();
        var drivers = new List<Driver>();
        foreach (var d in docs ?? [])
        {
            var carIdx = Int(d.CarIdx);
            // Pace car e espectadores ficam fora de todas as listas (docs/06).
            if (carIdx is null or < 0 || Int(d.CarIsPaceCar) == 1 || Int(d.IsSpectator) == 1)
                continue;

            var classId = Int(d.CarClassID) ?? 0;
            if (!classes.TryGetValue(classId, out var carClass))
            {
                carClass = new CarClass(
                    classId,
                    NonEmpty(d.CarClassShortName) ?? NonEmpty(d.CarScreenNameShort) ?? NonEmpty(d.CarScreenName) ?? "",
                    ParseColor(d.CarClassColor),
                    Number(d.CarClassRelSpeed));
                classes[classId] = carClass;
            }

            var name = d.UserName?.Trim() ?? "";
            var iRating = Int(d.IRating);
            drivers.Add(new Driver(
                CarIdx: carIdx.Value,
                Number: d.CarNumber?.Trim() ?? "",
                Name: name,
                ShortName: NonEmpty(d.AbbrevName) ?? name,
                Initials: d.Initials?.Trim() ?? "",
                TeamName: NonEmpty(d.TeamName),
                // "verificar" (docs/06): o país vem do "flair" do piloto; o clube antigo era por região.
                CountryCode: Countries.Alpha3(NonEmpty(d.FlairName)) ?? Countries.Alpha3(NonEmpty(d.ClubName)),
                Class: carClass,
                CarName: d.CarScreenName?.Trim() ?? "",
                CarNameShort: NonEmpty(d.CarScreenNameShort),
                CarPath: NonEmpty(d.CarPath),
                // Em sessão de teste o jogo manda iRating 1 (e licença "R 0.01") só para preencher; a IA, 0 e "R 0.00".
                IRating: iRating is > 1 ? iRating : null,
                License: DriverLicense(d.LicString, iRating),
                UserId: Long(d.UserID) ?? 0,
                TeamId: Long(d.TeamID) ?? 0));
        }

        var orderedClasses = classes.Values
            .OrderByDescending(c => c.RelativeSpeed ?? 0)
            .ThenBy(c => c.Id)
            .ToArray();
        return (orderedClasses, drivers.OrderBy(d => d.CarIdx).ToArray());
    }

    private static IReadOnlyList<ResultPosition> BuildQualifyResults(List<ResultDoc>? results)
    {
        if (results is null)
            return [];
        // No QualifyResultsInfo do iRacing as posições começam em 0 (verificar com gravação real).
        return results
            .Select(r => (CarIdx: Int(r.CarIdx), Pos: Int(r.Position), ClassPos: Int(r.ClassPosition)))
            .Where(r => r.CarIdx is >= 0 && r.Pos is >= 0)
            .Select(r => new ResultPosition(r.CarIdx!.Value, r.Pos!.Value + 1, (r.ClassPos ?? 0) + 1))
            .OrderBy(r => r.Position)
            .ToArray();
    }

    /// <summary>Primeiro número do texto: "5.51 km" → 5,51; "unlimited" → nulo.</summary>
    internal static double? Number(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var token = value.Trim().Split(' ', 2)[0];
        return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    private static int? Int(string? value) => Number(value) is { } n ? (int)n : null;

    private static long? Long(string? value) => Number(value) is { } n ? (long)n : null;

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
