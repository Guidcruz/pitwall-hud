using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>Mapa em próximas curvas (docs/04 §8, docs/05 §5.15): os exemplos numéricos do §5.15.</summary>
public class NextTurnsMapTests
{
    // Interlagos, como na corrida de exemplo: 4,31 km.
    private const double Interlagos = 4310;

    [Theory]
    [InlineData(200, 200, 50)]
    [InlineData(400, 400, 100)]
    [InlineData(800, 800, 200)]
    public void Behind_is_a_quarter_of_the_reach(double reach, double ahead, double behind) =>
        NextTurnsMap.Stretch(reach, Interlagos).Should().Be(new MapStretch(ahead, behind));

    [Fact]
    public void Track_shorter_than_the_stretch_shows_the_whole_lap_four_to_one()
    {
        // 0,9 km com 800 m: 800 + 200 = 1000 m passaria da volta; fica a volta inteira, 720 à frente e 180 atrás.
        var stretch = NextTurnsMap.Stretch(800, 900);
        stretch.AheadMeters.Should().BeApproximately(720, 1e-9);
        stretch.BehindMeters.Should().BeApproximately(180, 1e-9);
        // Na conta exata (500 m com 400 + 100) o trecho é a volta, sem mudar.
        NextTurnsMap.Stretch(400, 500).Should().Be(new MapStretch(400, 100));
    }

    [Fact]
    public void Signed_distance_turns_at_the_finish_line()
    {
        // Você em 0,98: o carro em 0,05 está 0,07 da volta à frente (301,7 m); o de 0,95, 0,03 atrás (−129,3 m).
        NextTurnsMap.SignedMeters(0.05, 0.98, Interlagos).Should().BeApproximately(301.7, 1e-6);
        NextTurnsMap.SignedMeters(0.95, 0.98, Interlagos).Should().BeApproximately(-129.3, 1e-6);
        MapProximity.SignedDistance(0.02, 0.97).Should().BeApproximately(0.05, 1e-9);
        MapProximity.SignedDistance(0.97, 0.02).Should().BeApproximately(-0.05, 1e-9);
        // Meia volta exata conta à frente.
        MapProximity.SignedDistance(0.0, 0.5).Should().BeApproximately(0.5, 1e-9);
    }

    [Theory]
    [InlineData(0.05, true, 301.7)]   // à frente, pela linha de chegada
    [InlineData(0.08, false, 0)]      // 431 m: passa dos 400
    [InlineData(0.96, true, -86.2)]   // atrás, dentro dos 100 m
    [InlineData(0.95, false, 0)]      // 129,3 m atrás: fora
    [InlineData(0.98, true, 0)]       // você
    public void Cars_in_the_stretch_of_400_m(double pct, bool inside, double meters)
    {
        var stretch = NextTurnsMap.Stretch(400, Interlagos);
        NextTurnsMap.TryOffset(pct, 0.98, Interlagos, stretch, out var offset).Should().Be(inside);
        offset.Should().BeApproximately(meters, 1e-6);
    }

    [Theory]
    [InlineData(0.20, 630)]   // pelo lado curto seriam 270 m atrás; na volta inteira, à frente
    [InlineData(0.29, 711)]   // perto da borda da frente (720 m)
    [InlineData(0.31, -171)]  // passou da frente: atrás
    [InlineData(0.48, -18)]
    public void Whole_lap_puts_every_car_in_the_stretch(double pct, double meters)
    {
        var stretch = NextTurnsMap.Stretch(800, 900);
        NextTurnsMap.TryOffset(pct, 0.5, 900, stretch, out var offset).Should().BeTrue();
        offset.Should().BeApproximately(meters, 1e-6);
    }

    [Fact]
    public void Invalid_position_is_not_in_the_stretch() =>
        NextTurnsMap.TryOffset(double.NaN, 0.5, Interlagos, NextTurnsMap.Stretch(400, Interlagos), out _).Should().BeFalse();

    [Fact]
    public void Fixed_scale_puts_the_reach_in_four_fifths_of_the_box()
    {
        // Caixa M: 286 × 190,7. 400 m nos 4/5 de cima: 0,3813 px por metro.
        var medium = 286.0 * 2 / 3;
        NextTurnsMap.PixelsPerMeter(medium, NextTurnsMap.Stretch(400, Interlagos)).Should().BeApproximately(0.381333, 1e-6);
        // Caixa P (208 × 138,7) com 200 m: 0,5547; caixa G (364 × 242,7) com 800 m: 0,2427.
        NextTurnsMap.PixelsPerMeter(208.0 * 2 / 3, NextTurnsMap.Stretch(200, Interlagos)).Should().BeApproximately(0.554667, 1e-6);
        NextTurnsMap.PixelsPerMeter(364.0 * 2 / 3, NextTurnsMap.Stretch(800, Interlagos)).Should().BeApproximately(0.242667, 1e-6);
        // Os 100 m atrás ocupam o 1/5 de baixo.
        (100 * NextTurnsMap.PixelsPerMeter(medium, NextTurnsMap.Stretch(400, Interlagos))).Should().BeApproximately(medium / 5, 1e-9);
        // Volta inteira (0,9 km com 800 m): a volta cabe na altura.
        NextTurnsMap.PixelsPerMeter(200, NextTurnsMap.Stretch(800, 900)).Should().BeApproximately(200.0 / 900, 1e-9);
    }

    [Fact]
    public void Map_units_turn_into_pixels_through_the_perimeter()
    {
        // Um quadrado de lado 1 tem perímetro 4; numa pista de 4 km, cada unidade vale 1000 m. Caixa de 200 px com
        // 400 m: 0,4 px/m, ou 400 px por unidade.
        var square = Square();
        NextTurnsMap.Perimeter(square.Line).Should().BeApproximately(4, 1e-9);
        NextTurnsMap.PixelsPerUnit(200, NextTurnsMap.Stretch(400, 4000), 4000, 4).Should().BeApproximately(400, 1e-9);
        NextTurnsMap.PixelsPerUnit(200, NextTurnsMap.Stretch(400, 4000), 4000, 0).Should().Be(0);
    }

    [Theory]
    [InlineData(0.0, 90)]    // no leste do círculo, indo para o norte
    [InlineData(0.25, 180)]  // no norte, indo para o oeste
    [InlineData(0.5, -90)]   // no oeste, indo para o sul
    public void Heading_follows_the_track(double pct, double degrees)
    {
        var heading = NextTurnsMap.Heading(Circle(), pct, 4000) * 180 / Math.PI;
        if (degrees == 180 && heading < 0)
            heading += 360;
        heading.Should().BeApproximately(degrees, 1e-6);
    }

    [Fact]
    public void Heading_is_smoothed_through_a_corner()
    {
        // Quadrado de 4 km: no meio de um lado, a direção do lado; no canto, a meio caminho entre os dois (45°).
        var square = Square();
        (NextTurnsMap.Heading(square, 0.125, 4000) * 180 / Math.PI).Should().BeApproximately(0, 1e-6);
        (NextTurnsMap.Heading(square, 0.25, 4000) * 180 / Math.PI).Should().BeApproximately(45, 1e-6);
        // 10 m depois do canto ainda está virando (a tangente usa 25 m para cada lado).
        var after = NextTurnsMap.Heading(square, 0.25 + 10.0 / 4000, 4000) * 180 / Math.PI;
        after.Should().BeGreaterThan(45).And.BeLessThan(90);
    }

    [Fact]
    public void A_position_jump_goes_straight_to_the_new_heading()
    {
        // Sem memória do quadro anterior: depois de um reboque de 0,1 para 0,6, a direção é a do ponto novo.
        var circle = Circle();
        _ = NextTurnsMap.Heading(circle, 0.1, 4000);
        NextTurnsMap.Heading(circle, 0.6, 4000).Should().Be(NextTurnsMap.Heading(Circle(), 0.6, 4000));
    }

    [Fact]
    public void Round_shape_puts_the_arrow_at_a_third_and_the_reach_at_the_top()
    {
        // Caixa M (286 × 190,7), 400 m em Interlagos: o círculo tem o diâmetro da altura, centrado (raio 95,33). A seta
        // fica a 1/3 da altura, a partir de baixo: y = 127,11, 1/3 do raio abaixo do centro. Uma reta de 400 m cobre os
        // 127,11 px até o topo (0,3178 px/m) e chega a y = 0; os 100 m atrás, a y = 158,89.
        var h = 286.0 * 2 / 3;
        var stretch = NextTurnsMap.Stretch(400, Interlagos);
        NextTurnsMap.RoundReachShare.Should().Be(1.0);
        NextTurnsMap.PixelsPerMeter(h, stretch, round: true).Should().BeApproximately(0.317778, 1e-6);
        var perimeter = 4.0; // unidades do mapa
        var scale = NextTurnsMap.PixelsPerUnit(h, stretch, Interlagos, perimeter, round: true);
        var t = new NextTurnsTransform(new MapPoint(0.5, 0.5), Math.PI / 2, scale, 286, h, round: true);
        t.ScreenX.Should().Be(143);
        t.ScreenY.Should().BeApproximately(127.111, 1e-3);
        (t.ScreenY - h / 2).Should().BeApproximately(h / 2 / 3, 1e-9);
        var unitsPerMeter = perimeter / Interlagos;
        Close(t.Apply(0.5, 0.5 + 400 * unitsPerMeter), 143, 0);
        Close(t.Apply(0.5, 0.5 - 100 * unitsPerMeter), 143, h * 2 / 3 + 100 * (h * 2 / 3) / 400);
        // Caixa P (208 × 138,7) com 200 m: 0,4622; caixa G (364 × 242,7) com 800 m: 0,2022.
        NextTurnsMap.PixelsPerMeter(208.0 * 2 / 3, NextTurnsMap.Stretch(200, Interlagos), round: true).Should().BeApproximately(0.462222, 1e-6);
        NextTurnsMap.PixelsPerMeter(364.0 * 2 / 3, NextTurnsMap.Stretch(800, Interlagos), round: true).Should().BeApproximately(0.202222, 1e-6);
        // A mesma curva fica com 83 % do tamanho da retangular (2/3 contra 0,8 da altura) e 1,54 vez o que tinha com 65 %.
        (NextTurnsMap.PixelsPerMeter(h, stretch, round: true) / NextTurnsMap.PixelsPerMeter(h, stretch)).Should().BeApproximately(5.0 / 6, 1e-9);
        // A retangular não muda: seta a 1/5 e 0,3813 px/m.
        NextTurnsMap.ArrowFromBottomFor(round: false).Should().Be(0.2);
        NextTurnsMap.PixelsPerMeter(h, stretch, round: false).Should().BeApproximately(0.381333, 1e-6);
    }

    [Theory]
    [InlineData(208, 200)]
    [InlineData(286, 400)]
    [InlineData(364, 800)]
    public void Round_shape_a_90_degree_turn_right_at_the_arrow_leaves_through_the_side(double width, double reach)
    {
        // O pior caso das curvas de até 90°: a pista vira logo na seta e o alcance inteiro vai para o lado. Com 100 %, o
        // alcance vale 4/3 do raio e o fim fica a √((4/3)² + (1/3)²) = 1,374 do raio do centro: fora do círculo, e o
        // trecho desenhado para na borda lateral (Visible). A borda, na altura da seta, fica a √(8/9) do raio para o
        // lado: alcance / √2 (141 m com 200, 283 m com 400, 566 m com 800). Os 25 % atrás, de lado, ficam a
        // √2/3 do raio do centro (1/3 abaixo e 1/3 para o lado): dentro.
        var h = width * 2 / 3;
        var radius = h / 2;
        var stretch = NextTurnsMap.Stretch(reach, Interlagos);
        var perimeter = 4.0;
        var unitsPerMeter = perimeter / Interlagos;
        var t = new NextTurnsTransform(new MapPoint(0.5, 0.5), Math.PI / 2, NextTurnsMap.PixelsPerUnit(h, stretch, Interlagos, perimeter, round: true),
            width, h, round: true);
        double FromCenter((double X, double Y) p) =>
            Math.Sqrt((p.X - width / 2) * (p.X - width / 2) + (p.Y - h / 2) * (p.Y - h / 2));
        (FromCenter(t.Apply(0.5 + reach * unitsPerMeter, 0.5)) / radius).Should().BeApproximately(1.374369, 1e-6);
        (FromCenter(t.Apply(0.5 + reach / Math.Sqrt(2) * unitsPerMeter, 0.5)) / radius).Should().BeApproximately(1, 1e-9);
        (FromCenter(t.Apply(0.5 - stretch.BehindMeters * unitsPerMeter, 0.5)) / radius).Should().BeApproximately(Math.Sqrt(2) / 3, 1e-9);
    }

    [Fact]
    public void Round_shape_draws_a_90_degree_turn_up_to_the_side()
    {
        // Quadrado de 4 km (um ponto a cada 20 m), redonda, caixa M, 400 m: você 25 m antes de uma curva de 90° à
        // esquerda, indo para o leste. Depois da curva a pista vai para a esquerda da tela, 7,9 px acima da seta, e sai
        // do círculo (com a folga) a 309 m da curva: o primeiro ponto fora é o de 320 m, 345 m à frente de você. Atrás,
        // a reta chega ao fundo a 200 m (mais 18 m de folga): o primeiro ponto fora é o de 235 m. Medido a cada metro,
        // todo ponto até o último ponto dentro cabe no círculo, com o contorno; o recorte corta o pedaço até o fim.
        const double meters = 4000;
        var square = Square();
        var myPct = 0.25 - 25 / meters;
        NextTurnsMap.Heading(square, myPct, meters).Should().BeApproximately(0, 1e-9);
        var (t, frame) = View(square, myPct, meters, 400, round: true);
        var visible = NextTurnsMap.Visible(square, myPct, meters, t, frame);
        visible.AheadMeters.Should().BeApproximately(345, 1e-6);
        visible.BehindMeters.Should().BeApproximately(235, 1e-6);
        Inside(square, t, frame, myPct + 345 / meters).Should().BeFalse();
        Inside(square, t, frame, myPct - 235 / meters).Should().BeFalse();
        for (var m = -215; m <= 325; m++)
            Inside(square, t, frame, myPct + m / meters).Should().BeTrue("o ponto a {0} m está antes do fim do trecho", m);
    }

    [Theory]
    [InlineData(false, 440, 120)]
    [InlineData(true, 440, 240)]
    public void On_a_straight_the_drawn_stretch_goes_to_the_edge(bool round, double ahead, double behind)
    {
        // Quadrado de 8 km (lados de 2000 m, um ponto do traçado a cada 40 m), caixa M, 400 m: você no meio de um lado,
        // indo para o leste, com 1000 m de reta para cada lado. Retangular: a borda de cima fica a 400 m e a de baixo a
        // 100 m (o alcance e o trecho atrás); com a metade do contorno (5,72 px, 15 m) de folga, o primeiro ponto fora
        // é o de 440 m à frente e o de 120 m atrás. Redonda: o topo do círculo fica a 400 m e o fundo a 200 m (com a
        // folga, 418 e 218 m); o primeiro ponto fora é o de 440 m e o de 240 m. Antes o trecho parava em 400 e 100 m.
        const double meters = 8000;
        var square = Square();
        var (t, frame) = View(square, 0.125, meters, 400, round);
        var visible = NextTurnsMap.Visible(square, 0.125, meters, t, frame);
        visible.AheadMeters.Should().BeApproximately(ahead, 1e-6);
        visible.BehindMeters.Should().BeApproximately(behind, 1e-6);
        // O ponto do fim está fora (com a folga) e o anterior, a 40 m, dentro: o recorte corta o meio.
        Inside(square, t, frame, 0.125 + ahead / meters).Should().BeFalse();
        Inside(square, t, frame, 0.125 + (ahead - 40) / meters).Should().BeTrue();
        Inside(square, t, frame, 0.125 - behind / meters).Should().BeFalse();
        Inside(square, t, frame, 0.125 - (behind - 40) / meters).Should().BeTrue();
        // A escala não muda: o alcance continua sendo o zoom.
        NextTurnsMap.PixelsPerMeter(286.0 * 2 / 3, NextTurnsMap.Stretch(400, meters), round)
            .Should().BeApproximately(round ? 0.317778 : 0.381333, 1e-6);
    }

    [Fact]
    public void Cars_show_while_they_are_inside_the_box()
    {
        // A mesma reta, na retangular (440 à frente, 120 atrás): um carro a 430 m à frente entra (com o trecho de 400 m
        // ficava fora); um a 450 m fica fora; atrás, 110 m entra e 130 m não.
        const double meters = 8000;
        var square = Square();
        var (t, frame) = View(square, 0.125, meters, 400, round: false);
        var visible = NextTurnsMap.Visible(square, 0.125, meters, t, frame);
        NextTurnsMap.TryOffset(0.125 + 430 / meters, 0.125, meters, visible, out var at).Should().BeTrue();
        at.Should().BeApproximately(430, 1e-6);
        NextTurnsMap.TryOffset(0.125 + 430 / meters, 0.125, meters, NextTurnsMap.Stretch(400, meters), out _).Should().BeFalse();
        NextTurnsMap.TryOffset(0.125 + 450 / meters, 0.125, meters, visible, out _).Should().BeFalse();
        NextTurnsMap.TryOffset(0.125 - 110 / meters, 0.125, meters, visible, out _).Should().BeTrue();
        NextTurnsMap.TryOffset(0.125 - 130 / meters, 0.125, meters, visible, out _).Should().BeFalse();
    }

    [Fact]
    public void Whole_lap_inside_the_box_is_the_lap_four_to_one()
    {
        // Um círculo de 0,9 km com 800 m cabe inteiro na caixa: nenhum ponto sai, então o trecho é a volta inteira,
        // 720 à frente e 180 atrás, como no trecho do alcance. Nunca passa de uma volta.
        const double meters = 900;
        var circle = Circle();
        foreach (var round in new[] { false, true })
        {
            var (t, frame) = View(circle, 0.3, meters, 800, round);
            var visible = NextTurnsMap.Visible(circle, 0.3, meters, t, frame);
            visible.Should().Be(NextTurnsMap.Stretch(800, meters));
            (visible.AheadMeters + visible.BehindMeters).Should().BeApproximately(meters, 1e-9);
        }
    }

    [Fact]
    public void Frame_contains_the_box_or_the_circle_with_the_outline()
    {
        // Caixa M: 286 × 190,7, folga de 5,72 px (a metade do contorno).
        var rect = NextTurnsMap.Frame(286, 286.0 * 2 / 3, round: false);
        rect.Margin.Should().BeApproximately(5.72, 1e-9);
        rect.Contains(-5.7, 0).Should().BeTrue();
        rect.Contains(-5.8, 0).Should().BeFalse();
        rect.Contains(286, 190).Should().BeTrue();
        // Redonda: raio 95,33 em volta de (143; 95,33), mais a folga. O canto da caixa fica fora.
        var circle = NextTurnsMap.Frame(286, 286.0 * 2 / 3, round: true);
        circle.Contains(143, -5.7).Should().BeTrue();
        circle.Contains(143, -5.8).Should().BeFalse();
        circle.Contains(0, 0).Should().BeFalse();
        circle.Contains(143 - 101, 286.0 / 3).Should().BeTrue();
    }

    [Fact]
    public void Transform_puts_you_low_in_the_middle_with_the_track_pointing_up()
    {
        // Caixa 300 × 200: você em (150, 160). Indo para o leste, o leste fica para cima e o norte, à esquerda.
        var east = new NextTurnsTransform(new MapPoint(0.5, 0.5), 0, 100, 300, 200);
        (east.ScreenX, east.ScreenY).Should().Be((150.0, 160.0));
        Close(east.Apply(0.5, 0.5), 150, 160);
        Close(east.Apply(0.6, 0.5), 150, 150);
        Close(east.Apply(0.5, 0.6), 140, 160);
        // Indo para o norte, o leste fica à direita.
        var north = new NextTurnsTransform(new MapPoint(0.5, 0.5), Math.PI / 2, 100, 300, 200);
        Close(north.Apply(0.5, 0.6), 150, 150);
        Close(north.Apply(0.6, 0.5), 160, 160);
    }

    [Fact]
    public void Shows_next_turns_only_with_your_car_on_track_and_the_track_length()
    {
        var race = Snap();
        NextTurnsMap.Shows(true, race).Should().BeTrue();
        NextTurnsMap.Shows(false, race).Should().BeFalse("a visão escolhida é a pista inteira");
        NextTurnsMap.Shows(true, null).Should().BeFalse();
        // Garagem, fora do carro ou assistindo outro carro: pista inteira até voltar.
        NextTurnsMap.Shows(true, race with { Player = race.Player with { InGarage = true } }).Should().BeFalse();
        NextTurnsMap.Shows(true, race with { Player = race.Player with { IsOnTrack = false } }).Should().BeFalse();
        NextTurnsMap.Shows(true, race with { PlayerCarIdx = -1 }).Should().BeFalse();
        NextTurnsMap.Shows(true, Snap(Car(0, pct: -1))).Should().BeFalse();
        NextTurnsMap.Shows(true, Snap(Car(0, pct: 0.4, surface: TrackSurface.NotInWorld))).Should().BeFalse();
        // Sem o comprimento da pista não dá para converter metros: pista inteira.
        NextTurnsMap.Shows(true, race with { Session = race.Session with { TrackLengthKm = 0 } }).Should().BeFalse();
        // Fora da pista e no pit lane o trecho continua.
        NextTurnsMap.Shows(true, Snap(Car(0, pct: 0.4, surface: TrackSurface.OffTrack))).Should().BeTrue();
        NextTurnsMap.Shows(true, Snap(Car(0, pct: 0.4, onPitRoad: true, surface: TrackSurface.InPitStall))).Should().BeTrue();
        // Voltando à pista, volta sozinho.
        NextTurnsMap.Shows(true, race).Should().BeTrue();
    }

    [Fact]
    public void In_the_pits_you_are_on_the_recorded_pit_lane_otherwise_on_the_line()
    {
        var withPit = Circle() with { PitLane = [new PitPoint(0.9, 0.5, 0.0), new PitPoint(0.85, 0.7, 0.1)] };
        withPit.CarAt(0.09, onPitRoad: true).Should().Be(new MapPoint(0.85, 0.7));
        withPit.CarAt(0.09, onPitRoad: false).Should().Be(withPit.At(0.09));
        // Sem pit lane gravado, a linha da pista.
        Circle().CarAt(0.09, onPitRoad: true).Should().Be(Circle().At(0.09));
    }

    [Theory]
    [InlineData(NearbyCars.Off, RadarAlert.None)]
    [InlineData(NearbyCars.Clear, RadarAlert.None)]
    [InlineData(NearbyCars.Left, RadarAlert.OneSide)]
    [InlineData(NearbyCars.Right, RadarAlert.OneSide)]
    [InlineData(NearbyCars.LeftAndRight, RadarAlert.BothSides)]
    [InlineData(NearbyCars.TwoLeft, RadarAlert.BothSides)]
    [InlineData(NearbyCars.TwoRight, RadarAlert.BothSides)]
    public void Side_border_uses_the_radar_alert(NearbyCars nearby, RadarAlert alert) => Radar.Alert(nearby).Should().Be(alert);

    private static RaceSnapshot Snap(CarState? me = null) =>
        Snapshot(100, Session() with { TrackLengthKm = 4.31 }, SessionPhase.Racing, me ?? Car(0, pct: 0.4), Car(1, pct: 0.45));

    /// <summary>A seta, a escala e a forma de uma caixa M (286 × 190,7), como o overlay monta.</summary>
    private static (NextTurnsTransform T, MapFrame Frame) View(TrackMap map, double myPct, double meters, double reach, bool round)
    {
        var w = 286.0;
        var h = w * 2 / 3;
        var scale = NextTurnsMap.PixelsPerUnit(h, NextTurnsMap.Stretch(reach, meters), meters, NextTurnsMap.Perimeter(map.Line), round);
        var t = new NextTurnsTransform(map.At(myPct), NextTurnsMap.Heading(map, myPct, meters), scale, w, h, round);
        return (t, NextTurnsMap.Frame(w, h, round));
    }

    private static bool Inside(TrackMap map, NextTurnsTransform t, MapFrame frame, double pct)
    {
        var p = map.At(pct);
        var (x, y) = t.Apply(p.X, p.Y);
        return frame.Contains(x, y);
    }

    private static void Close((double X, double Y) p, double x, double y)
    {
        p.X.Should().BeApproximately(x, 1e-9);
        p.Y.Should().BeApproximately(y, 1e-9);
    }

    /// <summary>Círculo de raio 0,5 no sentido anti-horário, começando no leste.</summary>
    private static TrackMap Circle()
    {
        var line = new MapPoint[TrackMap.Points];
        for (var i = 0; i < line.Length; i++)
        {
            var a = 2 * Math.PI * i / line.Length;
            line[i] = new MapPoint(0.5 + 0.5 * Math.Cos(a), 0.5 + 0.5 * Math.Sin(a));
        }
        return new TrackMap("circle", line, [], 0);
    }

    /// <summary>Quadrado de lado 1, anti-horário a partir de (0, 0): 50 pontos por lado, canto em 0,25.</summary>
    private static TrackMap Square()
    {
        var line = new MapPoint[TrackMap.Points];
        for (var i = 0; i < line.Length; i++)
        {
            var side = i / 50;
            var f = i % 50 / 50.0;
            line[i] = side switch
            {
                0 => new MapPoint(f, 0),
                1 => new MapPoint(1, f),
                2 => new MapPoint(1 - f, 1),
                _ => new MapPoint(0, 1 - f),
            };
        }
        return new TrackMap("square", line, [], 0);
    }
}
