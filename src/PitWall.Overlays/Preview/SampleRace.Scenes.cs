using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Overlays.Preview;

/// <summary>Cenas das prévias de Inputs, Sessão e clima, Delta, Radar e Mapa (mockups de cada overlay).</summary>
public static partial class SampleRace
{
    // ---------------------------------------------------------------- Inputs

    public static readonly string[] InputsScenarios = ["brake", "exit", "straight"];

    public static readonly string[] SectorsScenarios = ["lap", "many"];

    /// <summary>
    /// Setores (docs/04 §9): "lap", no meio da volta numa pista de 3 setores do jogo (o S1 já fechou mais lento que o seu
    /// melhor, o S2 corre, a última volta teve o roxo da classe no S2 e o seu melhor no S3); "many", uma pista longa
    /// com 7 setores. O setor em curso anda (repete a cada 10 s).
    /// </summary>
    public static PreviewScene Sectors(string scenario)
    {
        var race = Race();
        var start = race.Snapshot.SessionTime;
        var times = scenario == "many"
            ? new SectorTimes([0, 0.12, 0.27, 0.41, 0.55, 0.70, 0.86], true,
                [41.212, 52.904, 38.66, null, null, null, null], 3, start - 9.4,
                [41.390, 53.118, 38.412, 47.905, 55.230, 49.017, 42.660],
                [41.188, 52.870, 38.412, 47.611, 55.230, 48.902, 42.598],
                [40.950, 52.870, 38.120, 47.400, 55.010, 48.700, 42.300],
                [39.800, 51.300, 37.200, 46.100, 53.900, 47.500, 41.200])
            : new SectorTimes([0, 0.3, 0.65], true, [28.912, null, null], 1, start - 12.5,
                [29.105, 30.412, 28.071], [28.874, 30.412, 28.071], [28.640, 30.412, 27.985], [27.100, 28.900, 26.600]);
        var last = SectorTimes.Sum(times.Last);
        return race with
        {
            SectorTimes = times,
            Snapshot = race.Snapshot with
            {
                Session = race.Snapshot.Session with { SectorStarts = times.Starts },
                Player = race.Snapshot.Player with { LastLapSec = last, BestLapSec = SectorTimes.Sum(times.Best) + 0.233 },
            },
            Animate = (t, snap) => snap with { SessionTime = start + t % 10 },
        };
    }

    /// <summary>Segundos de cada ciclo dos pedais (a cena se repete, sem saltos nos pedais).</summary>
    private const double PedalCycle = 6;

    private readonly record struct PedalFrame(double Throttle, double Brake, double Clutch, double SteerDeg, int Gear,
        double SpeedKmh, bool Abs);

    /// <summary>
    /// Inputs (mockup Inputs.dc.html): os pedais seguem um ciclo de 6 s que se repete, para o gráfico de histórico
    /// andar. "brake": reta, freada forte com ABS e alívio até o ápice; "exit": saída de curva lenta, acelerando aos
    /// poucos com o volante voltando; "straight": reta de pé embaixo com uma troca de marcha. O carro tem as luzes de
    /// troca da Mercedes-AMG GT3 da corrida de conferência (docs/05 §5.22), e o RPM sai da velocidade e da marcha, para
    /// a barra de RPM mudar de cor.
    /// </summary>
    public static PreviewScene Inputs(string scenario)
    {
        var race = Race();
        var start = race.Snapshot.SessionTime;
        race = race with
        {
            Snapshot = race.Snapshot with
            {
                Session = race.Snapshot.Session with
                {
                    PlayerCar = race.Snapshot.Session.PlayerCar with { ShiftLights = SampleShiftLights },
                },
            },
        };
        Func<double, PedalFrame> frame = scenario switch
        {
            "exit" => CornerExit,
            "straight" => Straight,
            _ => Braking,
        };
        return race with
        {
            Animate = (t, snap) =>
            {
                var f = frame(t % PedalCycle / PedalCycle);
                return snap with
                {
                    SessionTime = start + t,
                    Player = snap.Player with
                    {
                        Throttle = f.Throttle,
                        Brake = f.Brake,
                        Clutch = f.Clutch,
                        SteeringRad = f.SteerDeg * Math.PI / 180,
                        Gear = f.Gear,
                        SpeedMs = f.SpeedKmh / 3.6,
                        Rpm = RpmFor(f.SpeedKmh, f.Gear),
                        AbsActive = f.Abs,
                    },
                };
            },
        };
    }

    /// <summary>Interpola <paramref name="from"/>→<paramref name="to"/> entre u0 e u1 (suave nas pontas).</summary>
    private static double Ramp(double u, double u0, double u1, double from, double to)
    {
        var x = Math.Clamp((u - u0) / (u1 - u0), 0, 1);
        return from + (to - from) * x * x * (3 - 2 * x);
    }

    private static PedalFrame Braking(double u)
    {
        var throttle = u < 0.42 ? Ramp(u, 0.40, 0.42, 1, 0) : Ramp(u, 0.75, 0.9, 0, 1);
        var brake = u < 0.45 ? Ramp(u, 0.41, 0.45, 0, 0.95)
            : u < 0.55 ? Ramp(u, 0.45, 0.55, 0.95, 0.86)
            : Ramp(u, 0.55, 0.75, 0.86, 0);
        var steer = u < 0.8 ? Ramp(u, 0.5, 0.65, 0, 18) : Ramp(u, 0.8, 0.95, 18, 0);
        var speed = u < 0.4 ? Ramp(u, 0, 0.4, 235, 268)
            : u < 0.55 ? Ramp(u, 0.4, 0.55, 268, 190)
            : u < 0.75 ? Ramp(u, 0.55, 0.75, 190, 142)
            : Ramp(u, 0.75, 1, 142, 235);
        return new PedalFrame(throttle, brake, 0, steer, GearFor(speed), speed, brake > 0.88);
    }

    private static PedalFrame CornerExit(double u)
    {
        var throttle = u < 0.3 ? Ramp(u, 0.15, 0.3, 0, 0.4)
            : u < 0.8 ? Ramp(u, 0.3, 0.6, 0.4, 1)
            : Ramp(u, 0.8, 0.85, 1, 0);
        var brake = u < 0.15 ? Ramp(u, 0, 0.15, 0.35, 0)
            : u < 0.9 ? Ramp(u, 0.85, 0.9, 0, 0.7)
            : Ramp(u, 0.9, 1, 0.7, 0.35);
        var steer = u < 0.6 ? Ramp(u, 0.3, 0.6, 34, 5)
            : u < 0.9 ? Ramp(u, 0.6, 0.8, 5, 0)
            : Ramp(u, 0.9, 1, 0, 34);
        var speed = u < 0.3 ? Ramp(u, 0, 0.3, 105, 95)
            : u < 0.85 ? Ramp(u, 0.3, 0.85, 95, 185)
            : Ramp(u, 0.85, 1, 185, 105);
        return new PedalFrame(throttle, brake, 0, steer, GearFor(speed), speed, false);
    }

    private static PedalFrame Straight(double u)
    {
        var clutch = u is > 0.48 and < 0.52 ? 1 : 0;
        var speed = 262 + 6 * Math.Sin(2 * Math.PI * u);
        return new PedalFrame(1, 0, clutch, 0, 6, speed, false);
    }

    private static int GearFor(double kmh) => kmh switch { > 250 => 6, > 215 => 5, > 180 => 4, > 120 => 3, _ => 2 };

    /// <summary>Luzes de troca da Mercedes-AMG GT3 em Oulton Park (2026-11-14): 1447, 6600, 7200, 7777 e 7900 RPM.</summary>
    public static readonly ShiftLightRpm SampleShiftLights = Core.Calc.ShiftLight.Create(1447, 6600, 7200, 7777, 7900)!;

    /// <summary>
    /// RPM de exemplo: 7500 na velocidade em que o <see cref="GearFor"/> passa para a marcha seguinte (a 6ª vai até
    /// 285 km/h), proporcional à velocidade dentro da marcha.
    /// </summary>
    private static double RpmFor(double kmh, int gear)
    {
        var top = gear switch { 2 => 120, 3 => 180, 4 => 215, 5 => 250, _ => 285 };
        return 7500 * kmh / top;
    }

    // ---------------------------------------------------------------- Sessão e clima

    public static readonly string[] SessionScenarios = ["dry", "rain"];

    /// <summary>
    /// Sessão e clima (mockup Session.dc.html): "dry" é a corrida de exemplo, pista 38 °C subindo 3° em 20 min;
    /// "rain" começa a chover: pista úmida a 29 °C caindo 4°, 88% de umidade, 17:05.
    /// </summary>
    public static PreviewScene Session(string scenario)
    {
        var race = Race();
        if (scenario != "rain")
            return race; // a corrida de exemplo já traz a pista subindo 3° em 20 min
        var snap = race.Snapshot;
        return race with
        {
            Snapshot = snap with
            {
                Weather = snap.Weather with
                {
                    TrackTempC = 29,
                    AirTempC = 21,
                    HumidityPct = 88,
                    PrecipitationPct = 35,
                    Wetness = TrackWetness.LightlyWet,
                    Skies = 2,
                },
                State = snap.State with { TimeOfDaySec = 17 * 3600 + 5 * 60 },
            },
            TrackTempTrend = new TempTrend(-4, 20),
        };
    }

    // ---------------------------------------------------------------- Delta

    public static readonly string[] DeltaScenarios = ["gain", "lose"];

    /// <summary>
    /// Delta (mockup Delta.dc.html): "gain" −0,342 s com setores −0,12 · −0,25 · +0,03; "lose" +0,215 s com
    /// +0,08 · +0,19 · −0,05, contra a melhor na sessão (o padrão). As outras referências ficam coerentes (a melhor no
    /// evento é mais rápida, a última volta limpa mais lenta).
    /// </summary>
    public static PreviewScene Delta(string scenario)
    {
        var race = Race();
        var snap = race.Snapshot;
        var p = snap.Player;
        var gain = scenario != "lose";
        var d = gain ? -0.342 : 0.215;
        double[] sectors = gain ? [-0.12, -0.25, 0.03] : [0.08, 0.19, -0.05];
        var best = p.BestLapSec ?? 87.59;

        // Melhor no evento, na sessão e última volta limpa (ordem de DeltaReference): tempo de cada uma = melhor − shift.
        double[] shift = [0.18, 0, -0.253];
        var values = new double?[DeltaSectors.Count * shift.Length];
        var times = new double?[shift.Length];
        for (var r = 0; r < shift.Length; r++)
        {
            times[r] = best - shift[r];
            for (var s = 0; s < DeltaSectors.Count; s++)
                values[r * DeltaSectors.Count + s] = sectors[s] + shift[r] / DeltaSectors.Count;
        }

        var pct = p.LapDistPct;
        var player = p with
        {
            DeltaToBest = d + shift[0],
            DeltaToSessionBest = d + shift[1],
            DeltaToLast = d + shift[2],
            CurrentLapSec = pct * best + d,
        };
        return race with
        {
            Snapshot = snap with { Player = player },
            DeltaReferenceTimes = new DeltaReferenceTimes(times),
            DeltaSectors = new DeltaSectors([p.Lap, p.Lap, p.Lap], values),
        };
    }

    // ---------------------------------------------------------------- Radar

    public static readonly string[] RadarScenarios = ["free", "coming", "left", "both"];

    /// <summary>
    /// Radar (docs/04 §7), sobre a cena do Relative (o GTP #01 chega por trás): "free" ninguém por perto; "coming" o #01
    /// 11 m atrás, na sua coluna; "left" o #55 à esquerda, 3 m atrás; "both" o #55 e o #3 (2 m à frente), um de cada
    /// lado, com o #01 chegando 11 m atrás (o desenho inteiro, para o modo edição).
    /// </summary>
    public static PreviewScene Radar(string scenario)
    {
        var scene = Relative();
        var snap = scene.Snapshot;
        var me = snap.PlayerCar!;
        var trackMeters = snap.Session.TrackLengthKm * 1000;
        var (nearby, beside) = scenario switch
        {
            "coming" => (NearbyCars.Clear, new Dictionary<string, double> { ["01"] = -11 }),
            "left" => (NearbyCars.Left, new Dictionary<string, double> { ["55"] = -3 }),
            "both" => (NearbyCars.LeftAndRight, new Dictionary<string, double> { ["55"] = -3, ["3"] = 2, ["01"] = -11 }),
            _ => (NearbyCars.Clear, new Dictionary<string, double>()),
        };
        var cars = snap.Cars.Select(c =>
        {
            if (!beside.TryGetValue(c.Driver.Number, out var meters))
                return c;
            var progress = me.LapCompleted + me.LapDistPct + meters / trackMeters;
            var completed = (int)Math.Floor(progress);
            return c with { LapCompleted = completed, Lap = completed + 1, LapDistPct = progress - completed };
        }).ToArray();
        return scene with
        {
            Snapshot = snap with { Cars = cars, Player = snap.Player with { NearbyCars = nearby } },
        };
    }

    // ---------------------------------------------------------------- Mapa da pista

    public static readonly string[] MapScenarios = ["race", "other", "side"];

    /// <summary>
    /// Mapa da pista (mockup TrackMap.dc.html): um traçado inventado com pit lane, os 15 carros da corrida de exemplo
    /// e, em "other", todos 37% de volta adiante (outro momento da mesma corrida). Em "side", a cena "left" do Radar
    /// (o #55 à esquerda, 3 m atrás), para a borda acesa de próximas curvas (docs/04 §8).
    /// </summary>
    public static PreviewScene Map(string scenario)
    {
        if (scenario == "side")
            return Radar("left") with { TrackMap = SampleTrack.Value };
        var race = Race();
        var snap = race.Snapshot;
        if (scenario == "other")
        {
            var cars = snap.Cars.Select(c =>
            {
                var pct = (c.LapDistPct + 0.37) % 1;
                return c.OnPitRoad ? c : c with { LapDistPct = pct };
            }).ToArray();
            snap = snap with { Cars = cars, Player = snap.Player with { LapDistPct = (snap.Player.LapDistPct + 0.37) % 1 } };
        }
        return race with { Snapshot = snap, TrackMap = SampleTrack.Value };
    }

    private static readonly Lazy<TrackMap> SampleTrack = new(BuildSampleTrack);

    /// <summary>Traçado de exemplo: uma curva fechada com retas e curvas de raios diferentes; pit lane ao lado da reta.</summary>
    private static TrackMap BuildSampleTrack()
    {
        var line = new MapPoint[TrackMap.Points];
        for (var i = 0; i < line.Length; i++)
        {
            var a = 2 * Math.PI * i / line.Length;
            var r = 1 + 0.28 * Math.Cos(2 * a) + 0.12 * Math.Sin(3 * a) + 0.06 * Math.Cos(5 * a);
            line[i] = new MapPoint(0.5 + 0.42 * r * Math.Cos(a), 0.5 + 0.3 * r * Math.Sin(a));
        }

        // Pit lane: um pouco por dentro da pista, de 94% da volta até 6% da seguinte.
        var pit = new List<PitPoint>();
        for (var k = -12; k <= 12; k++)
        {
            var pct = (k / 200.0 + 1) % 1;
            var p = line[(int)Math.Round(pct * line.Length) % line.Length];
            var inward = 0.035;
            pit.Add(new PitPoint(p.X + (0.5 - p.X) * inward * 2, p.Y + (0.5 - p.Y) * inward * 2, pct));
        }
        return new TrackMap("preview", line, pit, 1);
    }
}
