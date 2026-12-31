using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Overlays.Preview;

/// <summary>
/// Corrida de exemplo das prévias (mockup Standings.dc.html): Interlagos, 3 classes, 15 carros, você (#27 L. Pereira)
/// em 6º na GT3. Os números são os do mockup, para a prévia bater com o desenho. É uma cena só para os 9 overlays no
/// modo edição (PAD-GER-3): corrida de 90 voltas, você na volta 41 (40 completas), 50 voltas restantes pelo jogo e
/// 1:12:40 no relógio, a mesma volta e o mesmo total da cena "normal" do Combustível (49,6 voltas até a bandeirada, as
/// 50 menos os 40 % da volta 41 já andados ali).
/// </summary>
public static partial class SampleRace
{
    public const int PlayerCarIdx = 11;

    /// <summary>Nome de exemplo do jogador quando a introdução não deu outro.</summary>
    public const string DefaultPlayerName = "Lucas Pereira";

    /// <summary>
    /// Seu nome nas prévias (docs/03 §7, "nome nas prévias"); vazio = <see cref="DefaultPlayerName"/>. Lido ao montar
    /// cada cena, na thread da interface.
    /// </summary>
    public static string PlayerName { get; set; } = DefaultPlayerName;

    public static readonly CarClass Gtp = new(4029, "GTP", 0xE8C547, 90);
    public static readonly CarClass Lmp2 = new(2523, "LMP2", 0x4DA3FF, 75);
    public static readonly CarClass Gt3 = new(2708, "GT3", 0xFF5C8A, 60);

    private sealed record Entry(int Idx, CarClass Class, string Number, string First, string Last, string Country,
        int IRating, LicenseClass Lic, double Sr, string Car, string CarShort, double ClassGap, int LapsDown,
        double LastLap, double BestLap, int Gained, bool InPit, int Stint);

    // Gaps para o líder da classe e tempos de volta do mockup.
    private static readonly Entry[] Entries =
    [
        new(1, Gtp, "01", "Rafael", "Almeida", "BRA", 4310, LicenseClass.A, 4.12, "Porsche 963 GTP", "963 GTP", 0, 0, 74.812, 74.390, 1, false, 14),
        new(2, Gtp, "6", "Klaus", "Brandt", "DEU", 4020, LicenseClass.A, 3.65, "BMW M Hybrid V8", "M Hybrid V8", 3.412, 0, 75.004, 74.288, -1, false, 14),
        new(3, Gtp, "10", "Luca", "Moretti", "ITA", 3905, LicenseClass.A, 2.98, "Cadillac V-Series.R", "V-Series.R", 9.880, 0, 75.230, 74.701, 0, false, 13),
        new(4, Lmp2, "22", "Pedro", "Costa", "PRT", 3410, LicenseClass.A, 3.10, "Dallara P217", "P217", 0, 0, 78.441, 77.902, 0, false, 15),
        new(5, Lmp2, "31", "Julien", "Dupont", "FRA", 3002, LicenseClass.B, 3.77, "Dallara P217", "P217", 2.104, 0, 91.090, 78.005, 2, true, 0),
        new(6, Gt3, "88", "Masato", "Tanaka", "JPN", 3120, LicenseClass.A, 3.30, "Ferrari 296 GT3", "296 GT3", 0, 0, 87.612, 87.140, 3, false, 12),
        new(7, Gt3, "44", "Stefan", "Novak", "AUT", 2910, LicenseClass.A, 2.51, "Porsche 911 GT3 R", "911 GT3 R", 1.902, 0, 87.880, 87.355, 0, false, 12),
        new(8, Gt3, "7", "André", "Ribeiro", "BRA", 2805, LicenseClass.B, 4.02, "BMW M4 GT3", "M4 GT3", 5.330, 0, 87.701, 87.410, -2, false, 13),
        new(9, Gt3, "19", "David", "Okafor", "NGA", 2630, LicenseClass.A, 3.08, "Mercedes-AMG GT3", "AMG GT3", 8.019, 0, 88.010, 87.598, 1, false, 11),
        new(10, Gt3, "3", "Tim", "van Dijk", "NLD", 2511, LicenseClass.B, 3.40, "Ford Mustang GT3", "Mustang GT3", 11.204, 0, 87.954, 87.612, 0, false, 12),
        new(PlayerCarIdx, Gt3, "27", "Lucas", "Pereira", "BRA", 2412, LicenseClass.B, 3.21, "Ferrari 296 GT3", "296 GT3", 12.460, 0, 87.803, 87.590, 2, false, 12),
        new(12, Gt3, "55", "Emilio", "Rossi", "ITA", 2380, LicenseClass.B, 2.87, "Porsche 911 GT3 R", "911 GT3 R", 13.381, 0, 88.230, 87.801, -1, false, 12),
        new(13, Gt3, "12", "Henryk", "Kowalski", "POL", 2205, LicenseClass.C, 3.95, "BMW M4 GT3", "M4 GT3", 19.770, 0, 104.120, 87.988, -3, true, 0),
        new(14, Gt3, "91", "Felix", "Weber", "DEU", 2110, LicenseClass.B, 2.40, "Mercedes-AMG GT3", "AMG GT3", 55.115, 0, 88.405, 88.002, 0, false, 13),
        new(15, Gt3, "68", "Carlos", "Duarte", "ARG", 1930, LicenseClass.C, 3.02, "Ford Mustang GT3", "Mustang GT3", 89.0, 1, 88.660, 88.190, 1, false, 12),
    ];

    /// <summary>
    /// A mesma cena em outra sessão (o seletor de Sessão da prévia, docs/03 §9, L.24): só o tipo da sessão muda, e cada
    /// overlay mostra o que muda de verdade nela (no Standings e no Relative, as colunas só de corrida somem e a Melhor
    /// entra; no Combustível, a conta de treino; no Sessão, o tipo). Na mesma sessão, devolve a própria cena.
    /// </summary>
    public static PreviewScene InSession(PreviewScene scene, SessionKind kind)
    {
        var session = scene.Snapshot.Session;
        if (session.Kind == kind)
            return scene;
        var name = kind switch
        {
            SessionKind.Practice => "PRACTICE",
            SessionKind.Qualify => "QUALIFY",
            SessionKind.Warmup => "WARMUP",
            _ => "RACE",
        };
        return scene with { Snapshot = scene.Snapshot with { Session = session with { Kind = kind, SessionName = name } } };
    }

    /// <summary>Cena da corrida: snapshot, acompanhamento (paradas, stint, pneus) e suas voltas.</summary>
    public static PreviewScene Race()
    {
        var drivers = Entries.Select(e => e.Idx == PlayerCarIdx ? WithPlayerName(e) : e)
            .Select(e => new Driver(e.Idx, e.Number, $"{e.First} {e.Last}".Trim(),
                e.Last.Length > 0 ? $"{e.First[0]}. {e.Last}" : e.First,
                $"{e.First[0]}{(e.Last.Length > 0 ? e.Last[0] : ' ')}".Trim(), null, e.Country, e.Class, e.Car, e.CarShort,
                null, e.IRating, new License(e.Lic, e.Sr, $"{e.Lic} {e.Sr:0.00}"), 1000 + e.Idx, 0))
            .ToArray();
        var session = SessionInfo.Empty with
        {
            Kind = SessionKind.Race,
            SubSessionId = 1,
            SessionName = "RACE",
            TrackName = "Interlagos",
            TrackConfig = "GP",
            TrackLengthKm = 4.31,
            IsTimed = false,
            TotalLaps = 90,
            IncidentLimit = 25,
            Classes = [Gtp, Lmp2, Gt3],
            Drivers = drivers,
        };

        // Líderes das classes separados no geral; progresso da volta pelo gap e pelo ritmo da classe.
        var classOffset = new Dictionary<int, double> { [Gtp.Id] = 0, [Lmp2.Id] = 38.5, [Gt3.Id] = 81.2 };
        // O líder do geral na volta 42; você, 1,07 volta atrás dele (93,7 s), na 41.
        var leaderProgress = 41.62;
        var cars = new List<CarState>();
        var classPos = new Dictionary<int, int>();
        var overall = 0;
        foreach (var e in Entries)
        {
            overall++;
            classPos[e.Class.Id] = classPos.GetValueOrDefault(e.Class.Id) + 1;
            var gap = classOffset[e.Class.Id] + e.ClassGap;
            var progress = leaderProgress - gap / e.BestLap - e.LapsDown * 0.02;
            var completed = (int)Math.Floor(progress);
            cars.Add(new CarState(drivers[cars.Count], overall, classPos[e.Class.Id], completed + 1, completed,
                progress - completed, e.LastLap, e.BestLap, null, gap, e.InPit,
                e.InPit ? TrackSurface.InPitStall : TrackSurface.OnTrack, RaceFlags.None, 0, 0));
        }

        var me = cars.First(c => c.CarIdx == PlayerCarIdx);
        var player = new PlayerState(38.6, 0.39, 108, 100, 100, 0.82, 0, 0, -0.12, 4, 52.4, 7200, false,
            me.Lap, me.LapCompleted, me.LapDistPct, 48.2, 87.803, 87.590, -0.342, 0.45, 0.213, null, 2, 2,
            PitServiceRequest.None, true, false, true, NearbyCars.Clear, 1.2, 0, SteeringMaxRad: 270 * Math.PI / 180,
            TractionControlLevel: 3);
        var snapshot = new RaceSnapshot(1, 3200, DateTime.UtcNow, session,
            new SessionState(0, SessionPhase.Racing, RaceFlags.Green, 1 * 3600 + 12 * 60 + 40, 50, 14 * 3600 + 32 * 60, false),
            new WeatherState(38, 24, 12 / 3.6, 155 * Math.PI / 180, 54, 0, 0, TrackWetness.Dry, 1),
            player, cars, PlayerCarIdx);

        var tracking = TrackingSnapshot.From(Entries.Select(e => new CarTracking(
            e.Idx, PitStops: 1, InPitLane: e.InPit, StintLaps: e.Stint, StintSec: e.Stint * e.BestLap,
            TireAgeLaps: e.Stint, StartClassPosition: null, PositionsGained: e.Gained, Status: SampleStatus(e.Idx),
            RecentLapAvgSec: e.BestLap + 0.3)));

        var laps = new LapHistory(Enumerable.Range(31, 10)
            .Select(n => new LapRecord(n, 2.84 + (n % 3 - 1) * 0.04, 87.8 + (n % 4) * 0.1, LapFlags.None))
            .ToArray());
        // Pista subindo 3° em 20 min: o Sessão e a barra do Standings e do Relative mostram "▲ +3°".
        return new PreviewScene(snapshot, tracking, laps, TrackTempTrend: new TempTrend(3, 20));
    }

    /// <summary>O nome da introdução, ou o do exemplo se ficou em branco.</summary>
    public static string PlayerDisplayName => string.IsNullOrWhiteSpace(PlayerName) ? DefaultPlayerName : PlayerName.Trim();

    /// <summary>Exemplos para a coluna Status: o #55 rodou (OFF) e o retardatário #68 recebe a azul.</summary>
    private static CarStatus SampleStatus(int idx) => idx switch
    {
        12 => CarStatus.OffTrack,
        15 => CarStatus.Blue,
        _ => CarStatus.None,
    };

    /// <summary>A sua linha com o nome da introdução (nome e sobrenome pelo primeiro espaço).</summary>
    private static Entry WithPlayerName(Entry e)
    {
        var name = PlayerDisplayName;
        var space = name.IndexOf(' ');
        return space < 0 ? e with { First = name, Last = "" } : e with { First = name[..space], Last = name[(space + 1)..].Trim() };
    }

    /// <summary>
    /// Cena do Relative (mockup Relative.dc.html): os carros em volta de você na pista, com gaps de −6,8 a +8,4 s,
    /// um GTP chegando 2,1 s atrás e o #91 no pit. Os outros ficam longe, fora da lista.
    /// </summary>
    public static PreviewScene Relative()
    {
        var race = Race();
        var snap = race.Snapshot;
        var me = snap.PlayerCar!;
        var lap = me.BestLapSec ?? 87.59;
        // Número → (gap em s: − à frente, + atrás; voltas a mais que você; no pit).
        var around = new Dictionary<string, (double Gap, int Laps, bool Pit)>
        {
            ["22"] = (-6.8, 1, false),
            ["68"] = (-3.4, -1, false),
            ["91"] = (-2.6, -1, true),
            ["3"] = (-1.256, 0, false),
            ["55"] = (0.921, 0, false),
            ["01"] = (2.1, 1, false),
            ["12"] = (5.8, 0, false),
            ["31"] = (8.4, 1, false),
        };
        var far = 0;
        var cars = snap.Cars.Select(c =>
        {
            if (c.CarIdx == me.CarIdx)
                return c;
            double progress;
            var pit = false;
            if (around.TryGetValue(c.Driver.Number, out var a))
            {
                progress = me.LapCompleted + a.Laps + me.LapDistPct - a.Gap / lap;
                pit = a.Pit;
            }
            else
            {
                progress = me.LapCompleted + me.LapDistPct + (far++ % 2 == 0 ? 0.3 : -0.3) + far * 0.01;
            }
            var completed = (int)Math.Floor(progress);
            return c with
            {
                LapCompleted = completed,
                Lap = completed + 1,
                LapDistPct = progress - completed,
                OnPitRoad = pit,
                Surface = pit ? TrackSurface.InPitStall : TrackSurface.OnTrack,
            };
        }).ToArray();
        return race with { Snapshot = snap with { Cars = cars } };
    }

    /// <summary>Cenários do Combustível (docs/04 §3), na ordem das pílulas da prévia.</summary>
    public static readonly string[] FuelScenarios = ["normal", "low", "sprint", "tight", "pre"];

    /// <summary>Consumo salvo de exemplo para o planejador (mockup Fuel.dc.html): 2,81 L/v em 4 corridas.</summary>
    public static SavedConsumption SavedFuel { get; } = new("ferrari-296-gt3@interlagos-gp", "Ferrari 296 GT3", "Interlagos GP",
        [new FuelRace(new DateTime(2026, 10, 6, 21, 0, 0, DateTimeKind.Utc), 2.81, 30, 87.8)], 4);

    /// <summary>
    /// Cenas do Combustível (mockup Fuel.dc.html): corrida por voltas, tanque de 100 L, você em P6 da GT3 a 12,5 s do
    /// líder. "normal": volta 41 de 90 com 61,4 L; "low": volta 59 com 5,2 L; "sprint": 30 voltas, volta 12 com
    /// 60,2 L; "tight": idem com 51,0 L; "pre": no grid, sem voltas (sem consumo salvo, a Média fica "—", como na pista).
    /// </summary>
    public static PreviewScene Fuel(string scenario)
    {
        var race = Race();
        var snap = race.Snapshot;
        var pre = scenario == "pre";
        var (lap, fuel) = scenario switch
        {
            "low" => (59, 5.2),
            "sprint" => (12, 60.2),
            "tight" => (12, 51.0),
            "pre" => (1, 100.0),
            _ => (41, 61.4),
        };
        const double lapTime = 87.8;
        var session = snap.Session with
        {
            IsTimed = false,
            TotalLaps = scenario is "sprint" or "tight" ? 30 : 90,
            TotalTimeSec = null,
            PlayerCar = new PlayerCarInfo(100, 1, 0.75, lapTime),
        };
        var player = snap.Player with
        {
            FuelLiters = fuel,
            FuelPct = fuel / 100,
            Lap = lap,
            LapCompleted = lap - 1,
            LapDistPct = pre ? 0 : 0.4,
            LastLapSec = pre ? null : snap.Player.LastLapSec,
            BestLapSec = pre ? null : snap.Player.BestLapSec,
            // Menu de pit (docs/05 §5.1.9): na corrida, 60 L marcados para 82,3 L necessários ficam em vermelho; com
            // pouco combustível, o tanque cheio marcado basta.
            PitService = new PitServiceRequest(PitServiceFlags.AllTires | PitServiceFlags.Fuel, scenario == "low" ? 100 : 60),
        };
        var state = pre ? snap.State with { Phase = SessionPhase.ParadeLaps, LapsRemaining = 90 } : snap.State;
        return race with
        {
            Snapshot = snap with { Session = session, State = state, Player = player },
            PlayerLaps = pre ? LapHistory.Empty : FuelLaps(lap - 1),
        };
    }

    /// <summary>
    /// Voltas com o consumo do mockup: média 2,88 nas últimas 3, 2,84 nas últimas 5, 2,86 nas últimas 10 e 2,90 na
    /// corrida toda (volta 41); última volta 2,91. A 1ª volta (largada) fica de fora da média.
    /// </summary>
    private static LapHistory FuelLaps(int completed)
    {
        double[] last10 = [2.86, 2.90, 2.87, 2.89, 2.88, 2.79, 2.77, 2.85, 2.88, 2.91];
        var laps = new List<LapRecord>(completed);
        for (var n = 1; n <= completed; n++)
        {
            var fromEnd = completed - n;
            var fuel = n == 1 ? 3.4 : fromEnd < last10.Length ? last10[^(fromEnd + 1)] : 2.9138;
            laps.Add(new LapRecord(n, fuel, n == 1 ? 94.2 : 87.6 + (n % 4) * 0.1, n == 1 ? LapFlags.FirstLap : LapFlags.None));
        }
        return new LapHistory(laps);
    }
}
