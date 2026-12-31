using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>
/// De que lado um carro está no radar: esquerda ou direita (ao lado, pelo <c>CarLeftRight</c> do jogo) ou nenhum (na
/// sua coluna, chegando por trás ou à frente: o jogo só diz o lado de quem está ao lado, e o app não inventa).
/// </summary>
public enum RadarSide
{
    None,
    Left,
    Right,
}

/// <summary>Um carro desenhado no radar: de que lado e quantos metros à frente (+) ou atrás (−) de você.</summary>
public readonly record struct RadarCar(int CarIdx, RadarSide Side, double OffsetMeters)
{
    public bool Left => Side == RadarSide.Left;
}

/// <summary>Nível do aviso de carro ao lado: nenhum, um lado (laranja) ou dos dois lados (vermelho).</summary>
public enum RadarAlert
{
    None,
    OneSide,
    BothSides,
}

/// <summary>
/// Radar (docs/05 §5.16). O jogo informa só os lados ocupados (<see cref="NearbyCars"/>); para desenhar os carros na
/// vista de cima, pega os mais próximos pela distância na pista e distribui pelos lados informados.
/// </summary>
public static class Radar
{
    /// <summary>Até quantos metros à frente ou atrás um carro ainda conta como "ao lado".</summary>
    public const double AlongsideMeters = 8;

    public static (int Left, int Right) Sides(NearbyCars nearby) => nearby switch
    {
        NearbyCars.Left => (1, 0),
        NearbyCars.Right => (0, 1),
        NearbyCars.LeftAndRight => (1, 1),
        NearbyCars.TwoLeft => (2, 0),
        NearbyCars.TwoRight => (0, 2),
        _ => (0, 0),
    };

    /// <summary>
    /// Cor do aviso: laranja com carro de um lado só, vermelho com carros dos dois lados ou dois do mesmo lado. Vale
    /// para as zonas e barras do Radar e para a borda do Mapa em próximas curvas (docs/04 §8).
    /// </summary>
    public static RadarAlert Alert(NearbyCars nearby)
    {
        var (left, right) = Sides(nearby);
        if (left + right == 0)
            return RadarAlert.None;
        return left > 0 && right > 0 || left > 1 || right > 1 ? RadarAlert.BothSides : RadarAlert.OneSide;
    }

    /// <summary>
    /// Preenche <paramref name="output"/> com os carros ao lado (no máximo 2, ou o que couber) e devolve quantos.
    /// Com um carro de cada lado, o de menor CarIdx fica à esquerda (o jogo não diz qual é qual; assim não troca de
    /// lado a cada quadro). Não aloca.
    /// </summary>
    public static int Alongside(RaceSnapshot snap, Span<RadarCar> output)
    {
        var (left, right) = Sides(snap.Player.NearbyCars);
        var wanted = Math.Min(left + right, output.Length);
        var me = snap.PlayerCar;
        var trackMeters = snap.Session.TrackLengthKm * 1000;
        if (wanted == 0 || me is null || trackMeters <= 0)
            return 0;

        // Os mais próximos de você em distância pela pista (inserção ordenada por |distância|).
        Span<int> idx = stackalloc int[2];
        Span<double> off = stackalloc double[2];
        var found = 0;
        var cars = snap.Cars;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car.CarIdx == me.CarIdx || car.OnPitRoad || car.Surface == TrackSurface.NotInWorld || car.LapDistPct < 0)
                continue;
            var meters = MapProximity.SignedDistance(car.LapDistPct, me.LapDistPct) * trackMeters;
            if (Math.Abs(meters) > AlongsideMeters)
                continue;
            var pos = found;
            while (pos > 0 && Math.Abs(off[pos - 1]) > Math.Abs(meters))
                pos--;
            if (pos >= wanted)
                continue;
            for (var k = Math.Min(found, wanted - 1); k > pos; k--)
            {
                idx[k] = idx[k - 1];
                off[k] = off[k - 1];
            }
            idx[pos] = car.CarIdx;
            off[pos] = meters;
            found = Math.Min(found + 1, wanted);
        }

        if (left == 1 && right == 1 && found == 2 && idx[1] < idx[0])
        {
            (idx[0], idx[1]) = (idx[1], idx[0]);
            (off[0], off[1]) = (off[1], off[0]);
        }
        for (var k = 0; k < found; k++)
            output[k] = new RadarCar(idx[k], k < left ? RadarSide.Left : RadarSide.Right, off[k]);
        return found;
    }

    /// <summary>
    /// "Com carro chegando" (docs/05 §5.16): quantos metros vale cada carro da opção "Distância" (2, 3 ou 5 carros:
    /// 10, 15 e 25 m).
    /// </summary>
    public const double CarLengthMeters = 5;

    /// <summary>A folga para sair: o radar entra a até a distância e só sai acima dela mais estes metros (15 → 20).</summary>
    public const double ApproachExitMarginMeters = 5;

    /// <summary>Do centro do radar à borda: cerca de 14 m. Quem está além fica preso na borda.</summary>
    public const double ViewMeters = 14;

    /// <summary>A distância de entrada do "com carro chegando", em metros: 2 carros dão 10 m, 3 dão 15 e 5 dão 25.</summary>
    public static double ApproachMeters(int cars) => cars * CarLengthMeters;

    /// <summary>A distância de saída, com a folga: 3 carros dão 20 m.</summary>
    public static double ApproachExitMeters(int cars) => ApproachMeters(cars) + ApproachExitMarginMeters;

    /// <summary>
    /// Se dá para medir quem está chegando: o seu carro com posição na volta, fora do pit lane, e o comprimento da pista
    /// informado. Senão, o "com carro chegando" vale como "com carro ao lado".
    /// </summary>
    public static bool CanMeasureApproach(RaceSnapshot snap) =>
        snap.PlayerCar is { } me && !me.OnPitRoad && me.Surface != TrackSurface.NotInWorld
        && me.LapDistPct is >= 0 and <= 1 && snap.Session.TrackLengthKm > 0;

    /// <summary>
    /// A distância pela pista, em metros, do carro mais perto de você (à frente ou atrás, contando a virada da linha
    /// de chegada, §5.15); infinito se ninguém conta ou se não dá para medir (<see cref="CanMeasureApproach"/>). Ficam
    /// de fora os carros no pit lane, fora do mundo ou sem posição. Não aloca.
    /// </summary>
    public static double NearestMeters(RaceSnapshot snap)
    {
        if (!CanMeasureApproach(snap))
            return double.PositiveInfinity;
        var me = snap.PlayerCar!;
        var trackMeters = snap.Session.TrackLengthKm * 1000;
        var nearest = double.PositiveInfinity;
        var cars = snap.Cars;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (!Counts(car, me))
                continue;
            var meters = Math.Abs(MapProximity.SignedDistance(car.LapDistPct, me.LapDistPct) * trackMeters);
            if (meters < nearest)
                nearest = meters;
        }
        return nearest;
    }

    /// <summary>
    /// Os carros em volta de você para o desenho do radar, até <paramref name="rangeMeters"/> pela pista: primeiro os ao
    /// lado (<see cref="Alongside"/>, com o lado que o jogo informa), depois o mais próximo atrás e o mais próximo à
    /// frente, na sua coluna (<see cref="RadarSide.None"/>); no máximo 4, ou o que couber em <paramref name="output"/>.
    /// Com você no pit lane ou sem o comprimento da pista, só os ao lado. Não aloca.
    /// </summary>
    public static int Around(RaceSnapshot snap, double rangeMeters, Span<RadarCar> output)
    {
        Span<RadarCar> beside = stackalloc RadarCar[2];
        var besideCount = Alongside(snap, beside);
        var count = 0;
        for (var k = 0; k < besideCount && count < output.Length; k++)
            output[count++] = beside[k];
        if (count >= output.Length || !CanMeasureApproach(snap))
            return count;

        var me = snap.PlayerCar!;
        var trackMeters = snap.Session.TrackLengthKm * 1000;
        int behindIdx = -1, aheadIdx = -1;
        double behind = double.NegativeInfinity, ahead = double.PositiveInfinity;
        var cars = snap.Cars;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (!Counts(car, me) || IsIn(beside[..besideCount], car.CarIdx))
                continue;
            var meters = MapProximity.SignedDistance(car.LapDistPct, me.LapDistPct) * trackMeters;
            if (Math.Abs(meters) > rangeMeters)
                continue;
            if (meters >= 0 && meters < ahead)
                (ahead, aheadIdx) = (meters, car.CarIdx);
            else if (meters < 0 && meters > behind)
                (behind, behindIdx) = (meters, car.CarIdx);
        }
        if (behindIdx >= 0 && count < output.Length)
            output[count++] = new RadarCar(behindIdx, RadarSide.None, behind);
        if (aheadIdx >= 0 && count < output.Length)
            output[count++] = new RadarCar(aheadIdx, RadarSide.None, ahead);
        return count;
    }

    /// <summary>Um outro carro que conta para o radar: fora do pit lane, no mundo e com posição na volta.</summary>
    private static bool Counts(CarState car, CarState me) =>
        car.CarIdx != me.CarIdx && !car.OnPitRoad && car.Surface != TrackSurface.NotInWorld
        && car.LapDistPct is >= 0 and <= 1;

    private static bool IsIn(ReadOnlySpan<RadarCar> cars, int carIdx)
    {
        foreach (var car in cars)
        {
            if (car.CarIdx == carIdx)
                return true;
        }
        return false;
    }
}
