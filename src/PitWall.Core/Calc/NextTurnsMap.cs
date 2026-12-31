using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Calc;

/// <summary>Um trecho da pista no modo próximas curvas, em metros à frente e atrás de você.</summary>
public readonly record struct MapStretch(double AheadMeters, double BehindMeters);

/// <summary>
/// A área do desenho em próximas curvas, em pixels: a caixa retangular ou o círculo com o diâmetro da altura,
/// centrado. <paramref name="Margin"/> é a folga além da borda (a metade do contorno do traçado), para o trecho não
/// parar enquanto o contorno ainda aparece.
/// </summary>
public readonly record struct MapFrame(double Width, double Height, bool Round, double Margin)
{
    /// <summary>Se o ponto da tela cai na caixa (ou no círculo), com a folga.</summary>
    public bool Contains(double x, double y)
    {
        if (!Round)
            return x >= -Margin && x <= Width + Margin && y >= -Margin && y <= Height + Margin;
        var dx = x - Width / 2;
        var dy = y - Height / 2;
        var r = Height / 2 + Margin;
        return dx * dx + dy * dy <= r * r;
    }
}

/// <summary>
/// Mapa no modo "próximas curvas" (docs/04 §8, docs/05 §5.15): o trecho da pista em volta do carro, girando para que a
/// pista no seu ponto da volta aponte para cima. O alcance à frente define a escala (o zoom); o desenho vai até a borda
/// da caixa ou do círculo (<see cref="Visible"/>). As contas não alocam: o overlay chama a cada atualização.
/// </summary>
public static class NextTurnsMap
{
    /// <summary>O trecho atrás vale 25 % do alcance à frente (50 m com 200, 100 m com 400, 200 m com 800).</summary>
    public const double BehindShare = 0.25;

    /// <summary>Retangular: a seta fica a 1/5 da altura da caixa, a partir de baixo: 4 partes à frente para 1 atrás.</summary>
    public const double ArrowFromBottom = 0.2;

    /// <summary>
    /// Redonda: a seta fica a 1/3 da altura do círculo, a partir de baixo (1/3 do raio abaixo do centro). A 1/5 ela
    /// parecia colada na borda de baixo, que no círculo se fecha (treino em Winton, 2026-11-14).
    /// </summary>
    public const double RoundArrowFromBottom = 1.0 / 3;

    /// <summary>
    /// Redonda: uma reta do tamanho do alcance chega ao topo do círculo (4/3 do raio acima da seta), como na retangular
    /// chega à borda de cima. Foi 0,65 depois do treino em Winton (2026-11-14), para o alcance caber no círculo também
    /// com a pista virando 90° logo na seta; desde a corrida em Oulton Park o trecho vai até a borda
    /// (<see cref="Visible"/>), esse motivo acabou e o Guilherme escolheu 100 % (as curvas ficam 1,54 vez maiores).
    /// </summary>
    public const double RoundReachShare = 1.0;

    /// <summary>A tangente usa a pista de pelo menos estes metros antes e depois de você (suaviza a direção).</summary>
    public const double TangentMeters = 25;

    /// <summary>A metade do contorno do traçado, em pixels: 6 a cada 300 de largura da caixa (o contorno tem 12).</summary>
    public static double OutlineHalfWidth(double width) => 6 * width / 300;

    /// <summary>A área do desenho para o tamanho da caixa e a forma, com a metade do contorno de folga.</summary>
    public static MapFrame Frame(double width, double height, bool round) =>
        new(width, height, round, OutlineHalfWidth(width));

    /// <summary>
    /// Trecho do alcance, que define a escala (o zoom): o alcance à frente e um quarto dele atrás. Numa pista mais curta que o alcance mais o trecho atrás, o trecho
    /// nunca passa de uma volta: mostra a volta inteira, dividida na mesma proporção (4 à frente para 1 atrás).
    /// </summary>
    public static MapStretch Stretch(double aheadMeters, double trackMeters)
    {
        var behind = aheadMeters * BehindShare;
        if (aheadMeters + behind <= trackMeters)
            return new MapStretch(aheadMeters, behind);
        var ahead = trackMeters / (1 + BehindShare);
        return new MapStretch(ahead, trackMeters - ahead);
    }

    /// <summary>
    /// O trecho desenhado, em metros: a partir de você, pelos pontos do traçado, até o primeiro ponto que sai da caixa
    /// ou do círculo (<paramref name="frame"/>, com a folga do contorno), para a frente e para trás. Desenhado até esse
    /// ponto, o recorte da forma corta o pedaço que passa da borda: numa reta a pista chega à borda, e numa curva que
    /// sai pela lateral o trecho para ali (o que volta a entrar mais adiante não aparece). Os carros entram com o mesmo
    /// trecho (<see cref="TryOffset"/>). Nunca passa de uma volta: se a volta inteira cabe na forma, fica a volta
    /// inteira, dividida como no <see cref="Stretch"/> (4 à frente para 1 atrás). Passa no máximo uma vez por cada
    /// ponto do traçado, sem alocar.
    /// </summary>
    /// <param name="transform">O mesmo do desenho: a seta no seu ponto e a escala do alcance.</param>
    public static MapStretch Visible(TrackMap map, double myPct, double trackMeters, in NextTurnsTransform transform,
        MapFrame frame)
    {
        var line = map.Line;
        var n = line.Count;
        if (n == 0 || trackMeters <= 0 || !double.IsFinite(myPct))
            return default;

        // Para a frente: os pontos depois de você, até o primeiro fora da forma (no máximo uma volta).
        var ahead = trackMeters;
        var first = (int)Math.Floor(myPct * n) + 1;
        for (var k = 0; k < n; k++)
        {
            var i = first + k;
            var p = line[(i % n + n) % n];
            var (x, y) = transform.Apply(p.X, p.Y);
            if (!frame.Contains(x, y))
            {
                ahead = Math.Min(trackMeters, ((double)i / n - myPct) * trackMeters);
                break;
            }
        }
        if (ahead >= trackMeters)
            return Stretch(trackMeters, trackMeters);

        // Para trás: os pontos antes de você, até o primeiro fora (no máximo o que falta para a volta).
        var behind = trackMeters - ahead;
        var last = (int)Math.Ceiling(myPct * n) - 1;
        for (var k = 0; k < n; k++)
        {
            var j = last - k;
            var meters = (myPct - (double)j / n) * trackMeters;
            if (meters >= behind)
                break;
            var p = line[(j % n + n) % n];
            var (x, y) = transform.Apply(p.X, p.Y);
            if (!frame.Contains(x, y))
            {
                behind = meters;
                break;
            }
        }
        return new MapStretch(ahead, behind);
    }

    /// <summary>
    /// Distância pela pista com sinal, em metros: positiva à frente, negativa atrás, pelo lado mais curto da virada
    /// da linha de chegada (a mesma de <see cref="MapProximity.SignedDistance"/>, vezes o comprimento da pista).
    /// </summary>
    public static double SignedMeters(double pct, double myPct, double trackMeters) =>
        MapProximity.SignedDistance(pct, myPct) * trackMeters;

    /// <summary>
    /// Se a posição <paramref name="pct"/> cai no trecho e a quantos metros de você (+ à frente, − atrás). Com o trecho
    /// menor que meia volta é a <see cref="SignedMeters"/>; com a volta inteira, quem está a até
    /// <see cref="MapStretch.AheadMeters"/> à frente conta à frente, e o resto atrás. Posição inválida (NaN) fica fora.
    /// </summary>
    public static bool TryOffset(double pct, double myPct, double trackMeters, MapStretch stretch, out double meters)
    {
        var forward = pct - myPct;
        forward -= Math.Floor(forward);
        var ahead = forward * trackMeters;
        if (ahead <= stretch.AheadMeters)
        {
            meters = ahead;
            return true;
        }
        var behind = trackMeters - ahead;
        if (behind <= stretch.BehindMeters)
        {
            meters = -behind;
            return true;
        }
        meters = 0;
        return false;
    }

    /// <summary>A que fração da altura, a partir de baixo, fica a seta: 1/5 na retangular, 1/3 na redonda.</summary>
    public static double ArrowFromBottomFor(bool round) => round ? RoundArrowFromBottom : ArrowFromBottom;

    /// <summary>
    /// Escala fixa, em pixels por metro, a partir do trecho do alcance (<see cref="Stretch"/>). Retangular: o alcance à
    /// frente ocupa os 4/5 de cima da caixa (uma reta do tamanho do alcance chega à borda). Redonda: uma reta do tamanho
    /// do alcance cobre <see cref="RoundReachShare"/> do caminho da seta ao topo. Só muda com a pista, o alcance (o
    /// zoom), a forma e o tamanho do mapa; não há zoom automático.
    /// </summary>
    public static double PixelsPerMeter(double boxHeight, MapStretch stretch, bool round = false) =>
        stretch.AheadMeters > 0
            ? boxHeight * (1 - ArrowFromBottomFor(round)) * (round ? RoundReachShare : 1) / stretch.AheadMeters
            : 0;

    /// <summary>Comprimento do traçado fechado, nas unidades do mapa (para converter metros em unidades).</summary>
    public static double Perimeter(IReadOnlyList<MapPoint> line)
    {
        var total = 0.0;
        for (var i = 0; i < line.Count; i++)
        {
            var a = line[i];
            var b = line[(i + 1) % line.Count];
            total += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        }
        return total;
    }

    /// <summary>Pixels por unidade do mapa: a escala em metros vezes os metros que cada unidade do traçado vale.</summary>
    public static double PixelsPerUnit(double boxHeight, MapStretch stretch, double trackMeters, double perimeter,
        bool round = false) =>
        perimeter > 0 ? PixelsPerMeter(boxHeight, stretch, round) * trackMeters / perimeter : 0;

    /// <summary>
    /// Direção da pista no seu ponto da volta, em radianos no traçado (0 = leste, π/2 = norte): a corda entre o ponto
    /// <see cref="TangentMeters"/> atrás e o mesmo tanto à frente (ou um intervalo do traçado, se for maior). Vem do
    /// traçado, não do carro: não chacoalha numa escorregada, não gira numa rodada e não depende do quadro anterior
    /// (num pulo de posição vai direto para a nova direção).
    /// </summary>
    public static double Heading(TrackMap map, double pct, double trackMeters)
    {
        var half = Math.Max(trackMeters > 0 ? TangentMeters / trackMeters : 0, 1.0 / map.Line.Count);
        var a = map.At(pct - half);
        var b = map.At(pct + half);
        return Math.Atan2(b.Y - a.Y, b.X - a.X);
    }

    /// <summary>
    /// Se o overlay mostra as próximas curvas agora. Sem o seu carro na pista (garagem, fora do carro, assistindo outro
    /// carro), sem posição na volta ou sem o comprimento da pista não há trecho: mostra a pista inteira até o carro
    /// voltar. Fora da pista e no pit lane o trecho continua.
    /// </summary>
    public static bool Shows(bool chosen, RaceSnapshot? snap)
    {
        if (!chosen || snap is null || snap.Session.TrackLengthKm <= 0)
            return false;
        if (!snap.Player.IsOnTrack || snap.Player.InGarage)
            return false;
        return snap.PlayerCar is { } me && me.LapDistPct is >= 0 and <= 1 && me.Surface != TrackSurface.NotInWorld;
    }
}

/// <summary>
/// Do traçado (x leste, y norte, em unidades do mapa) para a tela (y para baixo) no modo próximas curvas: o seu ponto
/// fica no meio da largura, a 1/5 da altura a partir de baixo (1/3 na forma redonda), e a direção da pista ali aponta
/// para cima.
/// </summary>
public readonly struct NextTurnsTransform
{
    private readonly double _cos;
    private readonly double _sin;
    private readonly double _scale;
    private readonly double _anchorX;
    private readonly double _anchorY;

    /// <param name="anchor">O seu ponto no traçado (na pista ou no pit lane).</param>
    /// <param name="heading">A direção da pista (<see cref="NextTurnsMap.Heading"/>).</param>
    /// <param name="pixelsPerUnit">A escala (<see cref="NextTurnsMap.PixelsPerUnit"/>, com a mesma forma).</param>
    /// <param name="round">Forma redonda: a seta a 1/3 da altura em vez de 1/5.</param>
    public NextTurnsTransform(MapPoint anchor, double heading, double pixelsPerUnit, double width, double height,
        bool round = false)
    {
        // Gira de "heading" para o norte (π/2).
        var turn = Math.PI / 2 - heading;
        _cos = Math.Cos(turn);
        _sin = Math.Sin(turn);
        _scale = pixelsPerUnit;
        _anchorX = anchor.X;
        _anchorY = anchor.Y;
        ScreenX = width / 2;
        ScreenY = height * (1 - NextTurnsMap.ArrowFromBottomFor(round));
    }

    /// <summary>Onde a seta fica na tela.</summary>
    public double ScreenX { get; }

    public double ScreenY { get; }

    public (double X, double Y) Apply(double x, double y)
    {
        var dx = x - _anchorX;
        var dy = y - _anchorY;
        var rx = dx * _cos - dy * _sin;
        var ry = dx * _sin + dy * _cos;
        return (ScreenX + rx * _scale, ScreenY - ry * _scale);
    }
}
