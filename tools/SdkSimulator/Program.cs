using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Text;
using PitWall.Connectors.IRacing.Sdk;

// Simulador do SDK do iRacing para desenvolvimento: cria a mesma memória compartilhada e o mesmo evento que o
// jogo e publica uma corrida inventada a 60 Hz (12 carros, 2 classes). Não precisa do jogo.
// Uso: SdkSimulator [segundos] [velocidade] [combustível inicial] [opções]   (sem argumento: até Ctrl+C, tempo real;
// velocidade 20 = 20× mais rápido). Opções para os casos especiais (docs/11):
//   --caution A-B   bandeira amarela / safety car do segundo A ao B da sessão (todos mais lentos, consumo menor)
//   --pause S:W     no segundo S da sessão, para de publicar por W segundos de relógio (jogo travado ou fechado)
//   --team          corrida de equipe: cada carro tem o nome da equipe; o jogador troca de piloto na volta 3
//   --drivers N     N carros (12 a 60): os 12 de sempre mais clones com outros nomes, números e ritmos (desempenho)
//   --yaml-every S  como o jogo: o SessionInfo traz resultados, câmeras, acerto e campos de piloto que o app não lê,
//                   e é reenviado a cada S segundos de relógio só com esses valores mudando (desempenho; docs/06)
//   --session T     tipo da sessão no SessionInfo: race (padrão), practice, qualify ou warmup. Só o tipo muda (os
//                   carros andam igual), para conferir na tela as regras por sessão das tabelas (docs/04 §1, L.18)

Console.OutputEncoding = Encoding.UTF8;
var duration = args.Length > 0 && double.TryParse(args[0], CultureInfo.InvariantCulture, out var d) ? d : double.MaxValue;
var speed = args.Length > 1 && double.TryParse(args[1], CultureInfo.InvariantCulture, out var sp) ? sp : 1;
var startFuel = args.Length > 2 && double.TryParse(args[2], CultureInfo.InvariantCulture, out var sf) ? sf : 85;
var caution = Range("--caution", '-');
var pause = Range("--pause", ':');
var driversArg = Array.IndexOf(args, "--drivers");
if (driversArg >= 0 && driversArg + 1 < args.Length && int.TryParse(args[driversArg + 1], out var driverCount))
    RaceSim.SetDriverCount(driverCount);
var yamlEveryArg = Array.IndexOf(args, "--yaml-every");
double? yamlEvery = yamlEveryArg >= 0 && yamlEveryArg + 1 < args.Length
    && double.TryParse(args[yamlEveryArg + 1], CultureInfo.InvariantCulture, out var ye) && ye > 0 ? ye : null;
var sessionArg = Array.IndexOf(args, "--session");
var sessionType = (sessionArg >= 0 && sessionArg + 1 < args.Length ? args[sessionArg + 1] : "race").ToLowerInvariant() switch
{
    "practice" => ("Practice", "PRACTICE"),
    "qualify" => ("Lone Qualify", "QUALIFY"),
    "warmup" => ("Warmup", "WARMUP"),
    "race" => ("Race", "RACE"),
    var other => throw new ArgumentException($"--session {other}: use race, practice, qualify ou warmup"),
};
var sim = new RaceSim(startFuel, caution, args.Contains("--team"), gameLikeYaml: yamlEvery is not null, session: sessionType);
if (sessionType.Item1 != "Race")
    Console.WriteLine($"Sessão: {sessionType.Item1}");
using var memory = new SimulatedSdkMemory(RaceSim.Vars, sim.SessionInfoYaml());
var nextYamlAt = yamlEvery ?? double.MaxValue;
if (yamlEvery is { } every)
    Console.WriteLine($"SessionInfo de {Encoding.Latin1.GetByteCount(sim.SessionInfoYaml()) / 1024} KB reenviado a cada {every:0.#} s");

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine($"Simulando o SDK ({RaceSim.Drivers.Length} carros). Ctrl+C para parar.");

var tick = 0;
var started = System.Diagnostics.Stopwatch.StartNew();
var paused = false;
var pausedFor = 0.0;
while (!stop.IsCancellationRequested && started.Elapsed.TotalSeconds < duration)
{
    if (pause is { } pz && !paused && sim.SessionTime >= pz.From)
    {
        // Nada novo na memória: o app tem de mostrar "Aguardando o jogo…" e esconder os overlays.
        paused = true;
        Console.WriteLine($"t={sim.SessionTime:0}s  pausa de {pz.To:0} s sem publicar");
        Thread.Sleep(TimeSpan.FromSeconds(pz.To));
        pausedFor = pz.To;
        Console.WriteLine("de volta");
    }
    tick++;
    if (sim.UpdateDriverSwap())
        memory.UpdateSessionInfo(sim.SessionInfoYaml());
    if (started.Elapsed.TotalSeconds - pausedFor >= nextYamlAt)
    {
        // O jogo reenvia o YAML inteiro a cada ~5 s: resultados e contadores novos, o resto igual.
        nextYamlAt += yamlEvery!.Value;
        sim.Resends++;
        memory.UpdateSessionInfo(sim.SessionInfoYaml());
    }
    sim.Step(speed / 60);
    memory.Publish(tick, sim);
    if (tick % 300 == 0)
        Console.WriteLine($"t={sim.SessionTime:0}s  volta do jogador {sim.PlayerLap}  combustível {sim.Fuel:0.0} L");
    var next = tick / 60.0;
    var wait = next - (started.Elapsed.TotalSeconds - pausedFor);
    if (wait > 0)
        Thread.Sleep(TimeSpan.FromSeconds(wait));
}
Console.WriteLine("Fim da simulação.");

(double From, double To)? Range(string name, char separator)
{
    var i = Array.IndexOf(args, name);
    if (i < 0 || i + 1 >= args.Length)
        return null;
    var parts = args[i + 1].Split(separator);
    return (double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
}

/// <summary>Corrida inventada: carros com ritmos diferentes, pit, combustível do jogador.</summary>
internal sealed class RaceSim
{
    public const int PlayerIdx = 7;
    private const double TrackKm = 6.93;

    private static readonly (int Idx, string Name, string Number, int ClassId, double LapTime, int IRating, string Lic)[] BaseDrivers =
    [
        (1, "Max Okafor", "7", 4029, 120.2, 4521, "A 4.12"),
        (2, "Kenji Watanabe", "8", 4029, 120.9, 3980, "A 3.77"),
        (3, "Lucía Fernández", "31", 4029, 121.4, 3410, "B 3.05"),
        (4, "Tom Becker", "63", 4029, 122.0, 2890, "B 2.61"),
        (5, "Lando Pereira", "27", 2708, 136.1, 2412, "B 3.21"),
        (6, "Sofia Rossi", "33", 2708, 136.4, 2655, "A 2.98"),
        (7, "Rafael Almeida", "91", 2708, 136.8, 1987, "C 2.50"),
        (8, "Jonas Lindqvist", "12", 2708, 137.0, 2210, "B 1.80"),
        (9, "Amara Diallo", "48", 2708, 137.3, 1750, "C 3.40"),
        (10, "Pierre Laurent", "55", 2708, 137.6, 1640, "D 2.10"),
        (11, "Chen Wei", "71", 2708, 138.0, 1520, "C 1.95"),
        (12, "Ana Souza", "88", 2708, 138.5, 1390, "D 3.80"),
    ];

    public static (int Idx, string Name, string Number, int ClassId, double LapTime, int IRating, string Lic)[] Drivers { get; private set; } = BaseDrivers;

    private static readonly string[] Surnames =
    [
        "Moreira", "Haddad", "Novak", "Tanaka", "Ribeiro", "Dubois", "Kowalski", "Oyelaran", "Castro", "Meyer", "Ito", "Nakamura",
    ];

    /// <summary>--drivers N: mais carros (12 a 60; o SDK tem 64 vagas), clonando os 12 com outros nomes, números e ritmos.</summary>
    public static void SetDriverCount(int count)
    {
        count = Math.Clamp(count, BaseDrivers.Length, 60);
        var list = new List<(int, string, string, int, double, int, string)>(BaseDrivers);
        for (var i = BaseDrivers.Length; i < count; i++)
        {
            var b = BaseDrivers[i % BaseDrivers.Length];
            var wave = i / BaseDrivers.Length;
            list.Add((i + 1, $"{b.Name.Split(' ')[0]} {Surnames[i % Surnames.Length]}", (100 + i).ToString(CultureInfo.InvariantCulture),
                b.ClassId, b.LapTime + 0.7 * wave + 0.13 * (i % 5), Math.Max(400, b.IRating - 120 * wave), b.Lic));
        }
        Drivers = list.ToArray();
    }

    private static readonly string[] Teams =
    [
        "Apex Endurance", "Nordic Speed", "Rojo Racing", "Becker Motorsport", "Atlântico Racing", "Scuderia Sole",
        "PitWall Racing", "Lindqvist Lab", "Sahel Motorsport", "Laurent Autosport", "Dragon Line", "Equipe Cerrado",
    ];

    public static readonly (string Name, SdkVarType Type, int Count)[] Vars =
    [
        ("SessionTime", SdkVarType.Double, 1), ("SessionNum", SdkVarType.Int, 1),
        ("SessionState", SdkVarType.Int, 1), ("SessionFlags", SdkVarType.BitField, 1),
        ("SessionTimeRemain", SdkVarType.Double, 1), ("SessionLapsRemainEx", SdkVarType.Int, 1),
        ("SessionTimeOfDay", SdkVarType.Float, 1), ("IsReplayPlaying", SdkVarType.Bool, 1),
        ("PlayerCarIdx", SdkVarType.Int, 1),
        ("TrackTempCrew", SdkVarType.Float, 1), ("AirTemp", SdkVarType.Float, 1),
        ("RelativeHumidity", SdkVarType.Float, 1), ("TrackWetness", SdkVarType.Int, 1),
        ("WindVel", SdkVarType.Float, 1), ("WindDir", SdkVarType.Float, 1), ("Skies", SdkVarType.Int, 1),
        ("Precipitation", SdkVarType.Float, 1),
        ("FuelLevel", SdkVarType.Float, 1), ("FuelLevelPct", SdkVarType.Float, 1),
        ("Throttle", SdkVarType.Float, 1), ("Brake", SdkVarType.Float, 1), ("Clutch", SdkVarType.Float, 1),
        ("Gear", SdkVarType.Int, 1), ("Speed", SdkVarType.Float, 1), ("RPM", SdkVarType.Float, 1),
        ("SteeringWheelAngle", SdkVarType.Float, 1), ("SteeringWheelAngleMax", SdkVarType.Float, 1),
        ("BrakeABSactive", SdkVarType.Bool, 1), ("dcTractionControl", SdkVarType.Float, 1),
        ("YawNorth", SdkVarType.Float, 1), ("CarLeftRight", SdkVarType.Int, 1),
        ("LapDeltaToBestLap", SdkVarType.Float, 1), ("LapDeltaToBestLap_OK", SdkVarType.Bool, 1),
        ("LapDeltaToSessionBestLap", SdkVarType.Float, 1), ("LapDeltaToSessionBestLap_OK", SdkVarType.Bool, 1),
        ("LapDeltaToSessionLastlLap", SdkVarType.Float, 1), ("LapDeltaToSessionLastlLap_OK", SdkVarType.Bool, 1),
        ("Lap", SdkVarType.Int, 1), ("LapCompleted", SdkVarType.Int, 1), ("LapDistPct", SdkVarType.Float, 1),
        ("LapCurrentLapTime", SdkVarType.Float, 1), ("LapLastLapTime", SdkVarType.Float, 1),
        ("LapBestLapTime", SdkVarType.Float, 1),
        ("PlayerCarMyIncidentCount", SdkVarType.Int, 1),
        ("IsOnTrack", SdkVarType.Bool, 1), ("IsInGarage", SdkVarType.Bool, 1), ("IsOnTrackCar", SdkVarType.Bool, 1),
        ("CarIdxLap", SdkVarType.Int, 64), ("CarIdxLapCompleted", SdkVarType.Int, 64),
        ("CarIdxLapDistPct", SdkVarType.Float, 64), ("CarIdxPosition", SdkVarType.Int, 64),
        ("CarIdxClassPosition", SdkVarType.Int, 64), ("CarIdxF2Time", SdkVarType.Float, 64),
        ("CarIdxEstTime", SdkVarType.Float, 64), ("CarIdxLastLapTime", SdkVarType.Float, 64),
        ("CarIdxBestLapTime", SdkVarType.Float, 64), ("CarIdxOnPitRoad", SdkVarType.Bool, 64),
        ("CarIdxTrackSurface", SdkVarType.Int, 64), ("CarIdxSessionFlags", SdkVarType.BitField, 64),
        ("CarIdxTireCompound", SdkVarType.Int, 64),
    ];

    private readonly double[] _progress = new double[64];   // voltas completas + fração
    private readonly double[] _lapStart = new double[64];
    private readonly double[] _last = new double[64];
    private readonly double[] _best = new double[64];

    private readonly (double From, double To)? _caution;
    private readonly bool _team;
    private bool _swapped;

    private readonly bool _gameLikeYaml;

    /// <summary>SessionType e SessionName do SessionInfo (--session).</summary>
    private readonly (string Type, string Name) _session;

    public RaceSim(double startFuel, (double From, double To)? caution = null, bool team = false, bool gameLikeYaml = false,
        (string Type, string Name)? session = null)
    {
        _session = session ?? ("Race", "RACE");
        // Grid em fila: cada carro um pouco atrás do anterior.
        for (var i = 0; i < Drivers.Length; i++)
            _progress[Drivers[i].Idx] = -0.004 * i;
        Fuel = startFuel;
        _caution = caution;
        _team = team;
        _gameLikeYaml = gameLikeYaml;
    }

    /// <summary>Quantas vezes o YAML foi reenviado (--yaml-every); muda os resultados e os contadores dele.</summary>
    public int Resends { get; set; }

    /// <summary>Bandeira amarela / safety car: todos andam 60% mais devagar e o jogador gasta menos.</summary>
    private bool Caution => _caution is { } c && SessionTime >= c.From && SessionTime < c.To;

    /// <summary>Corrida de equipe: na volta 3 o carro do jogador troca de piloto (o SessionInfo muda).</summary>
    public bool UpdateDriverSwap()
    {
        if (!_team || _swapped || PlayerLap < 3)
            return false;
        _swapped = true;
        Console.WriteLine($"t={SessionTime:0}s  troca de piloto no carro do jogador");
        return true;
    }

    public double SessionTime { get; private set; }

    /// <summary>Volta de apresentação nos primeiros 30 s (dá a posição de largada para "posições ganhas").</summary>
    private bool Parade => SessionTime < 30;
    public double Fuel { get; private set; }
    public int PlayerLap => (int)Math.Floor(Math.Max(_progress[PlayerIdx], 0)) + 1;

    public void Step(double dt)
    {
        SessionTime += dt;
        foreach (var dr in Drivers)
        {
            var before = _progress[dr.Idx];
            var pit = PitPhase(dr.Idx);
            var pace = Parade ? dr.LapTime * 40
                : dr.LapTime * (pit switch { 2 => 2.5, 1 or 3 => 1.5, _ => 1 + 0.004 * Math.Sin(SessionTime / 7 + dr.Idx) })
                  * (Caution ? 1.6 : 1);
            if (dr.Idx == PlayerIdx && !Parade)
                pace *= PlayerPace(Frac(before));
            _progress[dr.Idx] += dt / pace;
            if (Math.Floor(_progress[dr.Idx]) > Math.Floor(before) && before >= 0)
            {
                var lapTime = SessionTime - _lapStart[dr.Idx];
                _last[dr.Idx] = lapTime;
                if (_best[dr.Idx] == 0 || lapTime < _best[dr.Idx])
                    _best[dr.Idx] = lapTime;
                _lapStart[dr.Idx] = SessionTime;
                if (dr.Idx == PlayerIdx)
                    Fuel = Math.Max(0, Fuel - (Caution ? 1.70 : 2.84));
            }
            else if (before < 0 && _progress[dr.Idx] >= 0)
            {
                _lapStart[dr.Idx] = SessionTime;
            }
        }
    }

    private static double Frac(double progress) => Math.Max(progress, 0) % 1;

    /// <summary>
    /// O jogador anda mais devagar em 3 trechos da volta (curvas) e mais rápido entre eles; na média, o mesmo
    /// tempo de volta. Multiplicador do tempo por trecho.
    /// </summary>
    private static double PlayerPace(double pct) => 1 + 0.25 * Math.Sin(6 * Math.PI * pct);

    /// <summary>Fração do tempo da volta gasta até <paramref name="pct"/> (integral de <see cref="PlayerPace"/>).</summary>
    private static double PlayerElapsed(double pct) => pct + 0.25 * (1 - Math.Cos(6 * Math.PI * pct)) / (6 * Math.PI);

    /// <summary>Traçado inventado: a direção dá uma volta completa com duas "ondas" (laço fechado).</summary>
    private static double PlayerYaw(double pct) => 2 * Math.PI * pct + 0.6 * Math.Sin(4 * Math.PI * pct);

    /// <summary>
    /// O carro #33 (idx 6) para no box a cada 5 voltas: 1 = entrando pelo pit lane, 2 = parado no box (~10 s),
    /// 3 = saindo pelo pit lane, 0 = na pista.
    /// </summary>
    private int PitPhase(int idx)
    {
        var p = _progress[idx];
        if (idx != 6 || p < 1)
            return 0;
        var lap = (int)Math.Floor(p);
        var frac = p - lap;
        if ((lap + 1) % 5 == 0 && frac > 0.97)
            return 1;
        if (lap % 5 == 0 && frac < 0.03)
            return 2;
        if (lap % 5 == 0 && frac < 0.05)
            return 3;
        return 0;
    }

    public void Write(SimulatedSdkMemory.Frame f)
    {
        f.Set("SessionTime", SessionTime);
        f.Set("SessionNum", 0);
        // Apresentação nos primeiros 30 s; bandeirada quando acaba o tempo (45 min), para o consumo salvo do planejador.
        f.Set("SessionState", Parade ? 3 : SessionTime >= 2700 ? 5 : 4);
        // Verde (0x4) ou amarela + caution (0x8 | 0x4000).
        f.Set("SessionFlags", Caution ? 0x8 | 0x4000 : 0x4);
        f.Set("SessionTimeRemain", Math.Max(0, 2700 - SessionTime));
        f.Set("SessionLapsRemainEx", 32767);
        f.Set("SessionTimeOfDay", 14 * 3600 + SessionTime);
        f.Set("PlayerCarIdx", PlayerIdx);
        f.Set("TrackTempCrew", 31.2 + SessionTime / 600);
        f.Set("AirTemp", 22.4);
        f.Set("RelativeHumidity", 0.55);
        f.Set("TrackWetness", 1);
        f.Set("WindVel", 12 / 3.6);
        f.Set("WindDir", 155 * Math.PI / 180);
        f.Set("Skies", 1);
        f.Set("Precipitation", 0);

        var p = Math.Max(_progress[PlayerIdx], 0);
        f.Set("FuelLevel", Fuel);
        f.Set("FuelLevelPct", Fuel / 100);
        // Pedais e volante coerentes com o trecho: acelera saindo das curvas, freia chegando nelas.
        var pct = p % 1;
        var player = Drivers.First(dr => dr.Idx == PlayerIdx);
        // Velocidade coerente com o quanto o carro anda na volta (o Mapa da pista integra velocidade × direção).
        var speedMs = TrackKm * 1000 / (player.LapTime * (Parade ? 40 : PlayerPace(pct)));
        var phase = Math.Cos(6 * Math.PI * pct);
        var throttle = Parade ? 0.2 : phase <= 0 ? 1 : Math.Max(0, 1 - 2 * phase);
        var brake = Parade || phase < 0.5 ? 0 : (phase - 0.5) * 2;
        var kmh = speedMs * 3.6;
        var gear = Math.Clamp(1 + (int)(kmh / 45), 1, 6);
        f.Set("Throttle", throttle);
        f.Set("Brake", brake);
        f.Set("BrakeABSactive", brake > 0.9 ? 1 : 0);
        // Regulagem do TC (o jogo não informa a atuação): 3, 4 e desligado, 20 s cada, para o Inputs mostrar a pílula
        // acesa com o número e apagada com o X (minuto a minuto: 0–20 s nível 3, 20–40 s nível 4, 40–60 s desligado).
        f.Set("dcTractionControl", (SessionTime % 60) switch { < 20 => 3, < 40 => 4, _ => 0 });
        f.Set("Clutch", 1);
        f.Set("Gear", gear);
        f.Set("Speed", speedMs);
        f.Set("RPM", 4500 + 3500 * (kmh % 45) / 45);
        f.Set("SteeringWheelAngle", 0.9 * (1 + 1.2 * Math.Cos(4 * Math.PI * pct)) * Math.Sin(6 * Math.PI * pct));
        f.Set("SteeringWheelAngleMax", 270 * Math.PI / 180); // 540° de batente a batente
        var yaw = PlayerYaw(pct) % (2 * Math.PI);
        f.Set("YawNorth", yaw < 0 ? yaw + 2 * Math.PI : yaw);
        // Radar: a cada minuto, um carro passa pela esquerda, fica um em cada lado e sai pela direita.
        var cycle = SessionTime % 60;
        f.Set("CarLeftRight", Parade ? 1 : cycle switch { >= 40 and < 44 => 2, >= 44 and < 47 => 4, >= 47 and < 50 => 3, _ => 1 });

        // Deltas do jogo: tempo da volta atual contra a referência no mesmo ponto da pista.
        var current = SessionTime - _lapStart[PlayerIdx];
        var started = _progress[PlayerIdx] >= 1 && !Parade;
        var sessionBest = Drivers.Where(dr => _best[dr.Idx] > 0).Select(dr => _best[dr.Idx]).DefaultIfEmpty(0).Min();
        SetDelta(f, "LapDeltaToBestLap", started, current, _best[PlayerIdx], pct);
        SetDelta(f, "LapDeltaToSessionBestLap", started, current, sessionBest, pct);
        SetDelta(f, "LapDeltaToSessionLastlLap", started, current, _last[PlayerIdx], pct);
        f.Set("Lap", PlayerLap);
        f.Set("LapCompleted", PlayerLap - 1);
        f.Set("LapDistPct", p % 1);
        f.Set("LapCurrentLapTime", SessionTime - _lapStart[PlayerIdx]);
        f.Set("LapLastLapTime", _last[PlayerIdx] > 0 ? _last[PlayerIdx] : -1);
        f.Set("LapBestLapTime", _best[PlayerIdx] > 0 ? _best[PlayerIdx] : -1);
        f.Set("PlayerCarMyIncidentCount", (int)(SessionTime / 400));
        f.Set("IsOnTrack", 1);
        f.Set("IsInGarage", 0);
        f.Set("IsOnTrackCar", 1);

        var order = Drivers.OrderByDescending(dr => _progress[dr.Idx]).ToArray();
        var leader = order[0];
        foreach (var dr in Drivers)
        {
            var i = dr.Idx;
            var prog = Math.Max(_progress[i], 0);
            var pos = Array.FindIndex(order, o => o.Idx == i) + 1;
            var classPos = order.Where(o => o.ClassId == dr.ClassId).ToList().FindIndex(o => o.Idx == i) + 1;
            f.Set("CarIdxLap", (int)prog + 1, i);
            f.Set("CarIdxLapCompleted", (int)prog, i);
            f.Set("CarIdxLapDistPct", prog % 1, i);
            f.Set("CarIdxPosition", pos, i);
            f.Set("CarIdxClassPosition", classPos, i);
            f.Set("CarIdxF2Time", (_progress[leader.Idx] - _progress[i]) * dr.LapTime, i);
            f.Set("CarIdxEstTime", prog % 1 * dr.LapTime, i);
            f.Set("CarIdxLastLapTime", _last[i] > 0 ? _last[i] : -1, i);
            f.Set("CarIdxBestLapTime", _best[i] > 0 ? _best[i] : -1, i);
            var pit = PitPhase(i);
            f.Set("CarIdxOnPitRoad", pit > 0 ? 1 : 0, i);
            // Situações para o Standings: #55 sai da pista no meio de cada volta, #88 recebe azul,
            // #48 tem meatball a partir da 3ª volta, #71 leva bandeira preta nas voltas 4–5, #27 está de pneu de chuva.
            var frac = prog % 1;
            var offTrack = i == 10 && frac is > 0.50 and < 0.53;
            f.Set("CarIdxTrackSurface", offTrack ? 0 : pit switch { 2 => 1, 1 or 3 => 2, _ => 3 }, i);
            var flags = 0;
            if (i == 12 && frac is > 0.30 and < 0.45) flags |= 0x20;
            if (i == 9 && prog >= 3) flags |= 0x100000;
            if (i == 11 && prog is >= 4 and < 6) flags |= 0x10000;
            f.Set("CarIdxSessionFlags", flags, i);
            f.Set("CarIdxTireCompound", i == 5 ? 1 : 0, i);
        }
    }

    private static void SetDelta(SimulatedSdkMemory.Frame f, string name, bool started, double current, double reference,
        double pct)
    {
        var ok = started && reference > 0;
        f.Set(name, ok ? current - reference * PlayerElapsed(pct) : 0);
        f.Set(name + "_OK", ok ? 1 : 0);
    }

    public string SessionInfoYaml()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("---");
        sb.AppendLine("WeekendInfo:");
        // Pista fictícia: o traçado gerado aqui (data/track-maps) nunca se mistura com o de uma pista real.
        sb.AppendLine(" TrackName: pitwall sim");
        sb.AppendLine(" TrackDisplayName: PitWall Sim Raceway");
        sb.AppendLine(" TrackConfigName: Teste");
        sb.AppendLine(string.Create(c, $" TrackLength: {TrackKm:0.00} km"));
        sb.AppendLine(" SubSessionID: 0");
        sb.AppendLine($" TeamRacing: {(_team ? 1 : 0)}");
        sb.AppendLine(" WeekendOptions:");
        sb.AppendLine("  IncidentLimit: 17");
        sb.AppendLine("SessionInfo:");
        sb.AppendLine(" Sessions:");
        sb.AppendLine(" - SessionNum: 0");
        sb.AppendLine("   SessionLaps: unlimited");
        sb.AppendLine("   SessionTime: 2700.0000 sec");
        sb.AppendLine($"   SessionType: {_session.Type}");
        sb.AppendLine($"   SessionName: {_session.Name}");
        if (_gameLikeYaml)
            AppendGameResults(sb);
        // Quatro setores de tamanhos diferentes (como no jogo), para o overlay Setores e as marcas do mapa.
        sb.AppendLine("SplitTimeInfo:");
        sb.AppendLine(" Sectors:");
        foreach (var (num, start) in new[] { (0, 0.0), (1, 0.27), (2, 0.55), (3, 0.81) })
        {
            sb.AppendLine($" - SectorNum: {num}");
            sb.AppendLine($"   SectorStartPct: {start.ToString("0.000000", CultureInfo.InvariantCulture)}");
        }
        sb.AppendLine("DriverInfo:");
        sb.AppendLine($" DriverCarIdx: {PlayerIdx}");
        sb.AppendLine(" DriverCarFuelKgPerLtr: 0.750");
        sb.AppendLine(" DriverCarFuelMaxLtr: 100.000");
        sb.AppendLine(" DriverCarMaxFuelPct: 1.000");
        sb.AppendLine(" DriverCarEstLapTime: 136.8000");
        // Luzes de troca da Mercedes-AMG GT3 da corrida de conferência (2026-11-14), para a barra de RPM do Inputs:
        // o RPM do simulador sobe de 4500 a 8000 e passa pelos quatro estados.
        sb.AppendLine(" DriverCarIdleRPM: 1447.000");
        sb.AppendLine(" DriverCarRedLine: 7900.000");
        sb.AppendLine(" DriverCarSLFirstRPM: 6600.000");
        sb.AppendLine(" DriverCarSLShiftRPM: 7200.000");
        sb.AppendLine(" DriverCarSLLastRPM: 7320.000");
        sb.AppendLine(" DriverCarSLBlinkRPM: 7777.000");
        sb.AppendLine(" Drivers:");
        sb.AppendLine(" - CarIdx: 0");
        sb.AppendLine("   UserName: Pace Car");
        sb.AppendLine("   CarIsPaceCar: 1");
        foreach (var dr in Drivers)
        {
            var gtp = dr.ClassId == 4029;
            var parts = dr.Name.Split(' ');
            sb.AppendLine($" - CarIdx: {dr.Idx}");
            // Na equipe, o nome do carro é o de quem está ao volante.
            sb.AppendLine($"   UserName: {(dr.Idx == PlayerIdx && _swapped ? "Bruna Teixeira" : dr.Name)}");
            if (_team)
                sb.AppendLine($"   TeamName: {Teams[Array.IndexOf(Drivers, dr) % Teams.Length]}");
            sb.AppendLine($"   AbbrevName: {parts[^1]}, {parts[0][0]}");
            sb.AppendLine($"   Initials: {parts[0][0]}{parts[^1][0]}");
            sb.AppendLine($"   UserID: {1000 + dr.Idx}");
            sb.AppendLine($"   CarNumber: \"{dr.Number}\"");
            sb.AppendLine($"   CarScreenName: {(gtp ? "Porsche 963 GTP" : "Ferrari 296 GT3")}");
            sb.AppendLine($"   CarScreenNameShort: {(gtp ? "963 GTP" : "296 GT3")}");
            sb.AppendLine($"   CarClassID: {dr.ClassId}");
            sb.AppendLine($"   CarClassShortName: {(gtp ? "GTP" : "GT3")}");
            sb.AppendLine($"   CarClassRelSpeed: {(gtp ? 90 : 60)}");
            sb.AppendLine($"   CarClassColor: {(gtp ? "0xffda59" : "0xff5c8a")}");
            sb.AppendLine("   CarIsPaceCar: 0");
            sb.AppendLine("   IsSpectator: 0");
            sb.AppendLine($"   IRating: {dr.IRating}");
            sb.AppendLine($"   LicString: {dr.Lic}");
            if (_gameLikeYaml)
                AppendGameDriverFields(sb, dr.Idx);
        }
        if (_gameLikeYaml)
            AppendGameSections(sb);
        sb.AppendLine("...");
        return sb.ToString();
    }

    // --yaml-every: o que o jogo manda e o app não lê (visto na corrida em Oulton Park, 2026-11-14), com valores que
    // mudam a cada reenvio. Com 32 carros o YAML fica perto dos 80 KB do jogo.
    private void AppendGameResults(StringBuilder sb)
    {
        var c = CultureInfo.InvariantCulture;
        sb.AppendLine("   SessionTrackRubberState: moderately low usage");
        sb.AppendLine("   ResultsPositions:");
        for (var pos = 0; pos < Drivers.Length; pos++)
        {
            var dr = Drivers[(pos + Resends) % Drivers.Length];
            sb.AppendLine($"   - Position: {pos + 1}");
            sb.AppendLine($"     ClassPosition: {pos}");
            sb.AppendLine($"     CarIdx: {dr.Idx}");
            sb.AppendLine($"     Lap: {Resends / 20}");
            sb.AppendLine(string.Create(c, $"     Time: {dr.LapTime + Resends * 0.0137:0.0000}"));
            sb.AppendLine($"     FastestLap: {Resends / 20}");
            sb.AppendLine(string.Create(c, $"     FastestTime: {dr.LapTime:0.0000}"));
            sb.AppendLine(string.Create(c, $"     LastTime: {dr.LapTime + Resends % 7 * 0.11:0.0000}"));
            sb.AppendLine("     LapsLed: 0");
            sb.AppendLine($"     LapsComplete: {Resends / 20}");
            sb.AppendLine("     JokerLapsComplete: 0");
            sb.AppendLine(string.Create(c, $"     LapsDriven: {Resends * 0.05 + pos * 0.001:0.000}"));
            sb.AppendLine($"     Incidents: {(Resends + pos) % 5}");
            sb.AppendLine("     ReasonOutId: 0");
            sb.AppendLine("     ReasonOutStr: Running");
        }
    }

    private void AppendGameDriverFields(StringBuilder sb, int carIdx)
    {
        sb.AppendLine("   CarNumberRaw: 0");
        sb.AppendLine("   CarID: 173");
        sb.AppendLine("   CarIsAI: 0");
        sb.AppendLine("   CarIsElectric: 0");
        sb.AppendLine("   CarCfg: -1");
        sb.AppendLine("   CarCfgName: ");
        sb.AppendLine("   CarCfgCustomPaintExt: ");
        sb.AppendLine("   CarClassLicenseLevel: 0");
        sb.AppendLine("   CarClassMaxFuelPct: 1.000 %");
        sb.AppendLine("   CarClassWeightPenalty: 0.000 kg");
        sb.AppendLine("   CarClassPowerAdjust: 0.000 %");
        sb.AppendLine("   CarClassDryTireSetLimit: 0 %");
        sb.AppendLine("   CarClassEstLapTime: 89.1225");
        sb.AppendLine("   LicLevel: 1");
        sb.AppendLine("   LicSubLevel: 0");
        sb.AppendLine("   LicColor: 0x8800A0");
        sb.AppendLine("   CarDesignStr: 17,0a0a0a,d81010,ffffff");
        sb.AppendLine("   HelmetDesignStr: 60,0a0a0a,d81010,ffffff");
        sb.AppendLine("   SuitDesignStr: 28,0a0a0a,d81010,ffffff");
        sb.AppendLine("   BodyType: 0");
        sb.AppendLine("   FaceType: 0");
        sb.AppendLine("   HelmetType: 0");
        sb.AppendLine("   CarNumberDesignStr: 0,0,ffffff,0a0a0a,0a0a0a");
        sb.AppendLine("   CarSponsor_1: 0");
        sb.AppendLine("   CarSponsor_2: 0");
        sb.AppendLine($"   CurDriverIncidentCount: {(Resends + carIdx) % 9}");
        sb.AppendLine($"   TeamIncidentCount: {(Resends + carIdx) % 9}");
    }

    private void AppendGameSections(StringBuilder sb)
    {
        sb.AppendLine("CameraInfo:");
        sb.AppendLine(" Groups:");
        for (var g = 1; g <= 40; g++)
        {
            sb.AppendLine($" - GroupNum: {g}");
            sb.AppendLine($"   GroupName: Grupo {g}");
            sb.AppendLine("   Cameras:");
            for (var cam = 1; cam <= 8; cam++)
            {
                sb.AppendLine($"   - CameraNum: {cam}");
                sb.AppendLine($"     CameraName: CamNose{cam}");
            }
        }
        sb.AppendLine("RadioInfo:");
        sb.AppendLine(" SelectedRadioNum: 0");
        sb.AppendLine(" Radios:");
        sb.AppendLine(" - RadioNum: 0");
        sb.AppendLine($"   TunedToFrequencyNum: {Resends % 3}");
        sb.AppendLine("   Frequencies:");
        foreach (var dr in Drivers)
        {
            sb.AppendLine($"   - FrequencyNum: {dr.Idx}");
            sb.AppendLine($"     FrequencyName: \"@{dr.Number}\"");
            sb.AppendLine("     Priority: 12");
            sb.AppendLine($"     CarIdx: {dr.Idx}");
            sb.AppendLine("     EntryIdx: -1");
            sb.AppendLine("     ClubID: 0");
            sb.AppendLine("     CanScan: 1");
            sb.AppendLine("     CanSquawk: 1");
            sb.AppendLine("     Muted: 0");
            sb.AppendLine("     IsMutable: 1");
            sb.AppendLine("     IsDeletable: 0");
        }
        sb.AppendLine("CarSetup:");
        sb.AppendLine($" UpdateCount: {Resends}");
        sb.AppendLine(" Tires:");
        foreach (var corner in new[] { "LeftFront", "LeftRear", "RightFront", "RightRear" })
        {
            sb.AppendLine($"  {corner}:");
            sb.AppendLine($"   ColdPressure: {165 + Resends % 3} kPa");
            sb.AppendLine($"   LastHotPressure: {180 + Resends % 11} kPa");
            sb.AppendLine($"   LastTempsOMI: {80 + Resends % 13}C, {82 + Resends % 13}C, {84 + Resends % 13}C");
            sb.AppendLine("   TreadRemaining: 100%, 100%, 100%");
        }
    }
}

/// <summary>Memória compartilhada no layout do SDK (SdkLayout), com 3 buffers em rodízio como o jogo.</summary>
internal sealed class SimulatedSdkMemory : IDisposable
{
    private const int NumBuf = 3;
    // O jogo reserva um bloco fixo; com --yaml-every e 60 carros o YAML passa de 128 KB.
    private const int SessionInfoCapacity = 256 * 1024;

    private readonly Dictionary<string, (SdkVarType Type, int Offset, int Count)> _vars = new();
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly EventWaitHandle _dataValid;
    private readonly int _bufLen;
    private readonly int _bufStart;

    public SimulatedSdkMemory((string Name, SdkVarType Type, int Count)[] vars, string yaml)
    {
        var offset = 0;
        foreach (var (name, type, count) in vars)
        {
            _vars[name] = (type, offset, count);
            offset += count * new SdkVar(name, type, 0, count).ElementSize;
        }
        _bufLen = (offset + 15) / 16 * 16;
        var sessionInfoOffset = SdkLayout.HeaderSize + vars.Length * SdkLayout.VarHeaderSize;
        _bufStart = sessionInfoOffset + SessionInfoCapacity;
        var size = _bufStart + NumBuf * _bufLen;

        _file = MemoryMappedFile.CreateNew(SdkLayout.MemoryMapName, size);
        _view = _file.CreateViewAccessor();
        _dataValid = new EventWaitHandle(false, EventResetMode.ManualReset, SdkLayout.DataValidEventName);

        _view.Write(SdkLayout.OffVer, 2);
        _view.Write(SdkLayout.OffStatus, SdkLayout.StatusConnected);
        _view.Write(SdkLayout.OffTickRate, 60);
        _view.Write(SdkLayout.OffNumVars, vars.Length);
        _view.Write(SdkLayout.OffVarHeaderOffset, SdkLayout.HeaderSize);
        _view.Write(SdkLayout.OffNumBuf, NumBuf);
        _view.Write(SdkLayout.OffBufLen, _bufLen);
        for (var i = 0; i < NumBuf; i++)
        {
            _view.Write(SdkLayout.OffVarBufs + i * SdkLayout.VarBufSize, 0);
            _view.Write(SdkLayout.OffVarBufs + i * SdkLayout.VarBufSize + 4, _bufStart + i * _bufLen);
        }

        for (var i = 0; i < vars.Length; i++)
        {
            var (name, type, count) = vars[i];
            var at = SdkLayout.HeaderSize + i * SdkLayout.VarHeaderSize;
            _view.Write(at + SdkLayout.VarOffType, (int)type);
            _view.Write(at + SdkLayout.VarOffOffset, _vars[name].Offset);
            _view.Write(at + SdkLayout.VarOffCount, count);
            var nameBytes = Encoding.Latin1.GetBytes(name);
            _view.WriteArray(at + SdkLayout.VarOffName, nameBytes, 0, nameBytes.Length);
        }

        var yamlBytes = YamlBytes(yaml);
        _view.WriteArray(sessionInfoOffset, yamlBytes, 0, yamlBytes.Length);
        _view.Write(SdkLayout.OffSessionInfoOffset, sessionInfoOffset);
        _view.Write(SdkLayout.OffSessionInfoLen, yamlBytes.Length);
        _view.Write(SdkLayout.OffSessionInfoUpdate, 1);
    }

    /// <summary>O jogo reescreve o SessionInfo (troca de piloto, resultados) e soma 1 no contador.</summary>
    public void UpdateSessionInfo(string yaml)
    {
        var yamlBytes = YamlBytes(yaml);
        var offset = _view.ReadInt32(SdkLayout.OffSessionInfoOffset);
        _view.WriteArray(offset, yamlBytes, 0, yamlBytes.Length);
        _view.Write(SdkLayout.OffSessionInfoLen, yamlBytes.Length);
        _view.Write(SdkLayout.OffSessionInfoUpdate, _view.ReadInt32(SdkLayout.OffSessionInfoUpdate) + 1);
    }

    private static byte[] YamlBytes(string yaml)
    {
        var bytes = Encoding.Latin1.GetBytes(yaml + "\0");
        // Passar disso escreveria por cima dos buffers de telemetria.
        if (bytes.Length > SessionInfoCapacity)
            throw new InvalidOperationException($"SessionInfo de {bytes.Length / 1024} KB não cabe nos {SessionInfoCapacity / 1024} KB reservados");
        return bytes;
    }

    public void Publish(int tick, RaceSim sim)
    {
        var buf = tick % NumBuf;
        sim.Write(new Frame(this, _bufStart + buf * _bufLen));
        _view.Write(SdkLayout.OffVarBufs + buf * SdkLayout.VarBufSize, tick);
        _dataValid.Set();
        _dataValid.Reset();
    }

    public void Dispose()
    {
        _view.Write(SdkLayout.OffStatus, 0);
        _view.Dispose();
        _file.Dispose();
        _dataValid.Dispose();
    }

    internal readonly struct Frame(SimulatedSdkMemory memory, int bufOffset)
    {
        public void Set(string name, double value, int index = 0)
        {
            var (type, offset, _) = memory._vars[name];
            var at = bufOffset + offset + index * new SdkVar(name, type, 0, 1).ElementSize;
            switch (type)
            {
                case SdkVarType.Char or SdkVarType.Bool: memory._view.Write(at, (byte)value); break;
                case SdkVarType.Int or SdkVarType.BitField: memory._view.Write(at, (int)value); break;
                case SdkVarType.Float: memory._view.Write(at, (float)value); break;
                case SdkVarType.Double: memory._view.Write(at, value); break;
            }
        }
    }
}
