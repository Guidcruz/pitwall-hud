using PitWall.Core.Formatting;
using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>Ponto do traçado normalizado (0–1 no maior lado; x para o leste, y para o norte).</summary>
public readonly record struct MapPoint(double X, double Y);

/// <summary>Ponto do pit lane com a posição na volta em que foi gravado (para desenhar quem está no pit).</summary>
public readonly record struct PitPoint(double X, double Y, double Pct);

/// <summary>
/// Traçado de uma pista (docs/05 §5.15): <see cref="Points"/> pontos igualmente espaçados em LapDistPct (o primeiro
/// é a linha de chegada), já fechado e suavizado; pit lane opcional.
/// </summary>
/// <param name="Key">Pista + configuração, para o arquivo em data/track-maps.</param>
/// <param name="UnitsPerMeter">Escala da normalização (0 = desconhecida); confere o encaixe do pit lane.</param>
/// <param name="Official">Desenho oficial embutido no app: vale até a primeira volta limpa gravada.</param>
/// <param name="Aligned">Gravado na pista e encaixado na orientação do oficial (<see cref="TrackMapAlign"/>).</param>
public sealed record TrackMap(string Key, IReadOnlyList<MapPoint> Line, IReadOnlyList<PitPoint> PitLane, double UnitsPerMeter,
    bool Official = false, bool Aligned = false)
{
    public const int Points = 200;

    /// <summary>Posição na pista para um LapDistPct, interpolando entre os pontos de 0,5%.</summary>
    public MapPoint At(double pct)
    {
        var count = Line.Count;
        var x = (pct - Math.Floor(pct)) * count;
        var i = (int)x % count;
        var j = (i + 1) % count;
        var f = x - Math.Floor(x);
        return new MapPoint(Line[i].X + (Line[j].X - Line[i].X) * f, Line[i].Y + (Line[j].Y - Line[i].Y) * f);
    }

    /// <summary>Posição no pit lane para um LapDistPct (o ponto gravado mais próximo); nulo sem pit lane.</summary>
    public MapPoint? PitAt(double pct)
    {
        if (PitLane.Count == 0)
            return null;
        var best = PitLane[0];
        var bestDist = double.MaxValue;
        foreach (var p in PitLane)
        {
            var d = Math.Abs(p.Pct - pct);
            d = Math.Min(d, 1 - d);
            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        return new MapPoint(best.X, best.Y);
    }

    /// <summary>
    /// Onde um carro aparece: no pit lane gravado quando está no pit, senão na linha da pista no seu ponto da volta
    /// (também fora da pista: o mapa não mostra o quanto o carro saiu). Em próximas curvas, é onde a seta fica.
    /// </summary>
    public MapPoint CarAt(double pct, bool onPitRoad) => onPitRoad && PitAt(pct) is { } pit ? pit : At(pct);

    /// <summary>Nome do arquivo a partir da pista e da configuração (só letras, números e hífens).</summary>
    public static string KeyFor(SessionInfo session)
    {
        var chars = TrackNames.Full(session).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var key = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return key.Length == 0 ? "track" : key;
    }
}

/// <summary>
/// Gera o traçado na primeira volta válida do jogador numa pista e o pit lane na primeira passagem pelo pit
/// (docs/05 §5.15): integra velocidade e direção (YawNorth) a cada quadro, amostra a cada 0,5% da volta, fecha o
/// laço distribuindo o erro e suaviza. Com o mapa oficial da pista carregado, ele aparece desde o começo e o traçado
/// gravado o substitui (encaixado na mesma orientação), porque mostra a pista como ela está no jogo. Roda na thread
/// da telemetria; só aloca ao terminar um traçado ou pit lane.
/// </summary>
public sealed class TrackMapTracker
{
    /// <summary>Quadros mais espaçados que isso (pausa, travada) interrompem a gravação.</summary>
    private const double MaxFrameGapSec = 0.5;

    /// <summary>Andou mais que isso da volta num quadro: pulo (reset, reboque).</summary>
    private const double MaxStepPct = 0.02;

    private const int MaxPitSamples = 2000;
    private const double PitSampleMeters = 4;

    private readonly double[] _lapX = new double[TrackMap.Points + 1];
    private readonly double[] _lapY = new double[TrackMap.Points + 1];
    private readonly double[] _pitX = new double[MaxPitSamples];
    private readonly double[] _pitY = new double[MaxPitSamples];
    private readonly double[] _pitPct = new double[MaxPitSamples];
    private string? _key;
    private string? _keyTrack;
    private string? _keyConfig;
    private double _x, _y, _lastTime, _lastPct = -1;
    private int _next = -1;
    private int _pitCount = -1;
    private double _pitTravel, _pitOriginX, _pitOriginY;
    private bool _wasOnPitRoad = true;
    private volatile TrackMap? _current;
    private volatile TrackMap? _official;

    /// <summary>Traçado da pista atual (gerado agora ou entregue por <see cref="Load"/>).</summary>
    public TrackMap? Current => _current;

    /// <summary>Pista atual (muda com o SessionInfo); nula antes do primeiro snapshot.</summary>
    public string? Key => _key;

    /// <summary>Um traçado novo ficou pronto (ou ganhou o pit lane). Disparado na thread da telemetria.</summary>
    public event Action<TrackMap>? MapReady;

    /// <summary>Como a última volta gravada se encaixou no oficial desta pista; nulo sem oficial ou sem volta.</summary>
    public TrackMapAlign.Alignment? LastAlignment { get; private set; }

    /// <summary>
    /// Entrega o traçado desta pista lido fora da thread da telemetria: o salvo ou, sem ele, o oficial.
    /// <paramref name="official"/> é o oficial da pista (para encaixar o traçado que for gravado depois).
    /// </summary>
    public void Load(TrackMap map, TrackMap? official = null)
    {
        if (map.Key != _key || map.Line.Count != TrackMap.Points)
            return;
        if (official is { } o && o.Key == _key && o.Line.Count == TrackMap.Points)
            _official = o;
        _current = map;
    }

    public void Update(RaceSnapshot s)
    {
        // A chave só é montada de novo quando a pista muda: montar a cada quadro alocava ~600 B (L.29, regra 6).
        var session = s.Session;
        if (_key is null || !string.Equals(session.TrackName, _keyTrack, StringComparison.Ordinal)
            || !string.Equals(session.TrackConfig, _keyConfig, StringComparison.Ordinal))
        {
            _keyTrack = session.TrackName;
            _keyConfig = session.TrackConfig;
            var key = TrackMap.KeyFor(session);
            if (key != _key)
            {
                _key = key;
                _current = null;
                _official = null;
                LastAlignment = null;
                Abort();
            }
        }

        var p = s.Player;
        var me = s.PlayerCar;
        if (me is null || !p.IsOnTrack || p.InGarage || p.YawNorthRad is not { } yaw || p.LapDistPct is < 0 or > 1)
        {
            Abort();
            return;
        }

        var time = s.SessionTime;
        var pct = p.LapDistPct;
        if (_lastPct < 0)
        {
            Begin(time, pct);
            return;
        }
        var dt = time - _lastTime;
        if (dt <= 0)
            return;
        var step = pct - _lastPct;
        var forward = step < -0.5 ? step + 1 : step;
        if (dt > MaxFrameGapSec || forward > MaxStepPct || forward < -0.001)
        {
            Begin(time, pct); // pausa, pulo ou ré: recomeça
            return;
        }

        // Direção: 0 = norte, crescendo no sentido horário (leste = 90°).
        var distance = Math.Max(0, p.SpeedMs) * dt;
        var x0 = _x;
        var y0 = _y;
        _x += distance * Math.Sin(yaw);
        _y += distance * Math.Cos(yaw);

        // Sem traçado gravado (nenhum, ou só o oficial): grava a volta. O pit lane vale sobre qualquer um dos dois.
        if (_current is not { Official: false })
            RecordLap(me, x0, y0, step, pct);
        if (_current is { PitLane.Count: 0 })
            RecordPit(me, pct, distance);

        _wasOnPitRoad = me.OnPitRoad;
        _lastTime = time;
        _lastPct = pct;
    }

    private void RecordLap(CarState me, double x0, double y0, double step, double pct)
    {
        if (me.OnPitRoad || me.Surface == TrackSurface.OffTrack)
            _next = -1; // volta não serve para o traçado: espera a próxima
        var from = _lastPct;
        var to = step < -0.5 ? pct + 1 : pct;
        if (step < -0.5)
        {
            // Linha de chegada: fecha a volta (ponto 200 = linha) e começa a próxima.
            Sample(from, to, x0, y0, TrackMap.Points);
            if (_next == TrackMap.Points + 1)
                Finish();
            var f = (1 - from) / (to - from);
            _lapX[0] = x0 + (_x - x0) * f;
            _lapY[0] = y0 + (_y - y0) * f;
            _next = me.OnPitRoad || me.Surface == TrackSurface.OffTrack ? -1 : 1;
            Sample(1, to, _lapX[0], _lapY[0], TrackMap.Points, offset: 1);
        }
        else
        {
            Sample(from, to, x0, y0, TrackMap.Points);
        }
    }

    /// <summary>Grava os pontos k/200 entre (from, x0, y0) e (to, _x, _y). <paramref name="offset"/> = 1 na volta nova.</summary>
    private void Sample(double from, double to, double x0, double y0, int last, double offset = 0)
    {
        if (_next < 1)
            return;
        var span = to - from;
        while (_next <= last && offset + _next / (double)TrackMap.Points <= to + 1e-12)
        {
            var at = offset + _next / (double)TrackMap.Points;
            var f = span > 0 ? (at - from) / span : 1;
            _lapX[_next] = x0 + (_x - x0) * f;
            _lapY[_next] = y0 + (_y - y0) * f;
            _next++;
        }
    }

    private void Finish()
    {
        const int n = TrackMap.Points;
        // Fecha o laço: o erro entre o fim e o começo é distribuído ao longo da volta.
        var ex = _lapX[n] - _lapX[0];
        var ey = _lapY[n] - _lapY[0];
        var xs = new double[n];
        var ys = new double[n];
        for (var k = 0; k < n; k++)
        {
            xs[k] = _lapX[k] - ex * k / n;
            ys[k] = _lapY[k] - ey * k / n;
        }
        Smooth(xs);
        Smooth(ys);

        double minX = xs.Min(), maxX = xs.Max(), minY = ys.Min(), maxY = ys.Max();
        var size = Math.Max(maxX - minX, maxY - minY);
        if (size < 50) // menos de 50 m: não é uma volta de verdade
            return;
        var scale = 1 / size;
        var line = new MapPoint[n];
        for (var k = 0; k < n; k++)
            line[k] = new MapPoint((xs[k] - minX) * scale, (ys[k] - minY) * scale);
        var map = new TrackMap(_key!, line, [], scale);
        if (_official is { } official)
        {
            // Encaixa na orientação do oficial e fica com o pit lane já gravado sobre ele (mesmo sistema). Se não
            // encaixar (outra configuração, volta ruim), o oficial continua na tela: o desenho nunca gira. O gravado
            // é publicado mesmo assim, para ficar salvo e o log dizer o erro.
            if (TrackMapAlign.ToOfficial(map, official, out var fit) is { } aligned)
                _current = map = aligned with { PitLane = _current?.PitLane ?? [] };
            LastAlignment = fit;
        }
        else
        {
            _current = map;
        }
        MapReady?.Invoke(map);
    }

    private void RecordPit(CarState me, double pct, double distance)
    {
        if (me.OnPitRoad)
        {
            if (_pitCount < 0)
            {
                // Só uma passagem completa: entrando da pista (não saindo da garagem no meio do pit lane).
                if (_wasOnPitRoad)
                    return;
                // Entrada: o caminho começa no ponto do traçado nesta posição da volta.
                _pitCount = 0;
                _pitTravel = PitSampleMeters;
                _pitOriginX = _x;
                _pitOriginY = _y;
            }
            _pitTravel += distance;
            if (_pitTravel >= PitSampleMeters && _pitCount < MaxPitSamples)
            {
                _pitTravel = 0;
                _pitX[_pitCount] = _x - _pitOriginX;
                _pitY[_pitCount] = _y - _pitOriginY;
                _pitPct[_pitCount] = pct;
                _pitCount++;
            }
        }
        else if (_pitCount >= 0)
        {
            FinishPit();
            _pitCount = -1;
        }
    }

    /// <summary>
    /// Encaixa o caminho gravado (em metros, norte para cima) entre o ponto de entrada e o de saída do traçado: o giro
    /// e a escala que levam a reta entrada→saída gravada na do traçado. Vale para o gravado (giro ~0) e para o oficial
    /// (girado como o mapa do jogo).
    /// </summary>
    private void FinishPit()
    {
        var map = _current;
        var n = _pitCount;
        if (map is null || n < 5)
            return;
        var start = map.At(_pitPct[0]);
        var end = map.At(_pitPct[n - 1]);
        var total = 0.0;
        for (var k = 1; k < n; k++)
            total += Math.Sqrt(Sq(_pitX[k] - _pitX[k - 1]) + Sq(_pitY[k] - _pitY[k - 1]));
        // Giro + escala (número complexo z = traçado / gravado) da reta entrada→saída.
        double vx = _pitX[n - 1], vy = _pitY[n - 1], wx = end.X - start.X, wy = end.Y - start.Y;
        var vv = vx * vx + vy * vy;
        if (total < 30 || vv < 20 * 20)
            return; // curto demais, ou entrada e saída no mesmo ponto (não dá para saber o giro)
        var re = (wx * vx + wy * vy) / vv;
        var im = (wy * vx - wx * vy) / vv;
        var scale = Math.Sqrt(re * re + im * im);
        if (total * scale > 1.5 || (map.UnitsPerMeter > 0 && Math.Abs(scale / map.UnitsPerMeter - 1) > 0.35))
            return; // caminho absurdo (drift) ou fora da escala da pista
        var pit = new PitPoint[n];
        for (var k = 0; k < n; k++)
            pit[k] = new PitPoint(start.X + re * _pitX[k] - im * _pitY[k], start.Y + im * _pitX[k] + re * _pitY[k], _pitPct[k]);
        var updated = map with { PitLane = pit };
        _current = updated;
        MapReady?.Invoke(updated);
    }

    private static double Sq(double v) => v * v;

    /// <summary>Média móvel circular de 5 pontos, duas passadas.</summary>
    private static void Smooth(double[] v)
    {
        var n = v.Length;
        var tmp = new double[n];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var k = 0; k < n; k++)
                tmp[k] = (v[(k - 2 + n) % n] + v[(k - 1 + n) % n] + v[k] + v[(k + 1) % n] + v[(k + 2) % n]) / 5;
            Array.Copy(tmp, v, n);
        }
    }

    private void Begin(double time, double pct)
    {
        _lastTime = time;
        _lastPct = pct;
        _next = -1;
        _pitCount = -1;
        _wasOnPitRoad = true;
    }

    private void Abort()
    {
        _lastPct = -1;
        _next = -1;
        _pitCount = -1;
        _wasOnPitRoad = true;
    }
}
