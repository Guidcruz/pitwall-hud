using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Standings;
using PitWall.Settings;

namespace PitWall.Overlays.Map;

/// <summary>
/// Desenho do Mapa da pista (mockup TrackMap.dc.html, caixa 300×200 com 3:2): traçado com contorno, pit lane
/// tracejado, linha de chegada, setores e os pontos dos carros. Na pista inteira, o traçado fica em cache e só é
/// refeito quando o mapa, o tamanho ou as opções mudam; a cada quadro só os pontos são desenhados. Em próximas curvas,
/// o trecho gira com o carro e é refeito a cada atualização (<see cref="RenderNextTurns"/>).
/// </summary>
public sealed class TrackMapCanvas : FrameworkElement
{
    private static readonly Brush Outline = StandingsCells.Brush(0x5A6170);
    private static readonly Brush Asphalt = StandingsCells.Brush(0x262B35);
    private static readonly Brush PitLine = StandingsCells.Brush(0xC9CED6, 0x73);
    private static readonly Brush FinishLine = StandingsCells.Brush(0xFFFFFF);
    private static readonly Brush SectorDot = StandingsCells.Brush(0x7FBDFF);
    private static readonly Brush ArrowEdge = StandingsCells.Brush(0x14161A);

    // Próximas curvas (ajuste de 2026-11-15, docs/04 §8): ali o que importa é a forma da curva, então a pista é clara
    // (text-2) e mais grossa, com contorno escuro (bg). Sobre a pista clara, os pontos dos carros, as marcas de setor,
    // o pit lane e a linha de chegada ganham o mesmo contorno escuro, para não sumir (o neutro dos carros é o próprio
    // text-2, o amarelo e o verde das classes ficam quase da cor da pista). A pista inteira não muda.
    private static readonly Brush NearOutline = StandingsCells.Brush(0x0D0F13);
    private static readonly Brush NearAsphalt = StandingsCells.Brush(0xC9CED6);
    private static readonly Brush NearPit = StandingsCells.Brush(0x9AA1AD);

    private readonly MapNumberCache<FormattedText> _numbers = new(MapNumberCache<FormattedText>.DefaultCapacity);
    private readonly List<Point> _points = new(TrackMap.Points + 2);
    private (double W, double H, double Dot, bool Round) _ntKey;
    private Pen? _ntOutline;
    private Pen? _ntAsphalt;
    private Pen? _ntPit;
    private Pen? _ntPitOutline;
    private Pen? _ntFinish;
    private Pen? _ntFinishOutline;
    private Pen? _ntDotEdge;
    private Pen? _arrowPen;
    private Pen? _edgeOne;
    private Pen? _edgeBoth;
    private Pen? _edgeOutline;
    private Geometry? _clip;
    private Geometry? _roundClip;
    private Geometry? _arrow;
    private Geometry? _rectLeft;
    private Geometry? _rectRight;
    private Geometry? _roundLeft;
    private Geometry? _roundRight;

    /// <summary>A margem em volta do mapa (o Padding da caixa em TrackMapView.xaml), onde a borda acende.</summary>
    public const double PanelMargin = 10.4;
    private TrackMapViewModel? _viewModel;
    private Drawing? _track;
    private (TrackMap? Map, double W, double H, int Rotation, MapItems? Items, double Dot, IReadOnlyList<double>? Sectors) _trackKey;
    private Transform2D _transform;
    private Typeface? _numberFace;
    private Brush? _ringFill;
    private Pen? _ringPen;

    public void Attach(TrackMapViewModel viewModel)
    {
        _viewModel = viewModel;
        viewModel.Changed += InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var vm = _viewModel;
        var map = vm?.Map;
        var w = ActualWidth;
        var h = ActualHeight;
        if (vm is null || w <= 0 || h <= 0)
            return;

        var s = vm.Settings;
        var k = w / 300; // unidades do mockup → pixels
        var dot = (s.Dots switch { MapDotSize.Small => 1.1, MapDotSize.Large => 2.0, _ => 1.5 }) * 13;
        if (map is null)
        {
            // Sem traçado ainda, em próximas curvas e na pista (L.16): só a moldura na forma escolhida (o disco do fundo
            // na redonda) e o lado aceso com carro ao lado, em volta da frase de espera.
            if (vm.Round || vm.Alert != RadarAlert.None)
            {
                PrepareNextTurns(w, h, k, dot, vm.Round);
                if (vm.Round)
                    DrawDisk(dc, vm, w, h);
                DrawSideBorder(dc, vm, s, vm.Round);
            }
            return;
        }
        if (vm.NextTurns)
        {
            RenderNextTurns(dc, vm, map, s, w, h, k, dot);
            return;
        }
        var rotation = s.RotationFor(map.Key);
        var key = (map, w, h, rotation, s.Items, dot, vm.SectorStarts);
        if (_track is null || key != _trackKey)
        {
            _trackKey = key;
            _transform = Transform2D.Fit(map, w, h, rotation, margin: Math.Max(6 * k, dot * 0.7));
            _track = BuildTrack(map, s.Items, k, vm.SectorStarts);
        }
        dc.DrawDrawing(_track);

        foreach (var car in vm.Cars)
            DrawCar(dc, car, _transform.Apply(car.X, car.Y), car.IsMe && s.Items.HighlightMe, dot, s.Items.Numbers, null);
    }

    /// <param name="edge">Contorno do ponto (próximas curvas, sobre a pista clara); nulo na pista inteira.</param>
    private void DrawCar(DrawingContext dc, in MapCar car, Point p, bool big, double dot, bool numbers, Pen? edge)
    {
        var size = big ? dot * 1.35 : dot;
        if (car.InPit)
            dc.PushOpacity(0.55);
        if (big)
            dc.DrawEllipse(null, RingPen(car.Fill), p, size / 2 + 0.1 * 13, size / 2 + 0.1 * 13);
        dc.DrawEllipse(car.Fill, edge, p, size / 2, size / 2);
        if (numbers && car.Number.Length > 0)
        {
            var text = Number(car.Number, 0.42 * size, car.Text);
            dc.DrawText(text, new Point(p.X - text.Width / 2, p.Y - text.Height / 2));
        }
        if (car.InPit)
            dc.Pop();
    }

    /// <summary>
    /// Próximas curvas (docs/04 §8): o trecho em volta de você, girado para a pista apontar para cima, com a seta fixa a
    /// 1/5 da altura (1/3 na redonda). A escala vem do alcance; o trecho vai até a borda da caixa ou do círculo
    /// (<see cref="TrackMapViewModel.Visible"/>) e o recorte corta o resto. O trecho gira a cada atualização, então só a
    /// sua geometria é refeita (congelada, a partir de um buffer de pontos reaproveitado); canetas, seta, lados da borda
    /// e recortes ficam em cache até o tamanho ou a forma mudar.
    /// </summary>
    private void RenderNextTurns(DrawingContext dc, TrackMapViewModel vm, TrackMap map, TrackMapSettings s, double w,
        double h, double k, double dot)
    {
        var cars = vm.Cars;
        if (cars.Length == 0 || !cars[^1].IsMe)
            return;
        ref readonly var me = ref cars[^1];
        var round = vm.Round;
        PrepareNextTurns(w, h, k, dot, round);

        var meters = vm.TrackMeters;
        var drawn = vm.Visible;
        var scale = NextTurnsMap.PixelsPerUnit(h, vm.Stretch, meters, vm.Perimeter, round);
        var t = new NextTurnsTransform(new MapPoint(me.X, me.Y), vm.Heading, scale, w, h, round);
        var myPct = vm.MyPct;

        // Redonda: o círculo com o diâmetro da altura da caixa, centrado, e o fundo num disco que vai até a margem (o
        // fundo da caixa retangular fica transparente). A seta fica a 1/3 da altura e a escala é menor que a da
        // retangular (NextTurnsMap.RoundReachShare).
        if (round)
            DrawDisk(dc, vm, w, h);
        dc.PushClip(round ? _roundClip! : _clip!);

        // O trecho da pista: do ponto "atrás" ao ponto "à frente", passando pelos pontos do traçado entre eles. Ele
        // nunca passa de uma volta, então cabe em n + 1 pontos; o buffer só cresce se um traçado tiver mais pontos.
        var start = myPct - drawn.BehindMeters / meters;
        var end = myPct + drawn.AheadMeters / meters;
        var n = map.Line.Count;
        _points.Clear();
        _points.EnsureCapacity(n + 2);
        for (var i = (int)Math.Floor(start * n) + 1; i < end * n; i++)
            _points.Add(Screen(t, map.Line[(i % n + n) % n]));
        _points.Add(Screen(t, map.At(end)));
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(Screen(t, map.At(start)), false, false);
            ctx.PolyLineTo(_points, true, true);
        }
        line.Freeze();
        dc.DrawGeometry(null, _ntOutline, line);
        dc.DrawGeometry(null, _ntAsphalt, line);

        if (s.Items.PitLane && map.PitLane.Count > 1)
            DrawPitStretch(dc, map, t, myPct, meters, drawn);

        if (s.Items.FinishLine && NextTurnsMap.TryOffset(0, myPct, meters, drawn, out _))
        {
            var a = Screen(t, map.At(1 - 0.005));
            var b = Screen(t, map.At(0.005));
            var c = Screen(t, map.At(0));
            var dir = b - a;
            if (dir.Length > 0)
            {
                dir.Normalize();
                var normal = new Vector(-dir.Y, dir.X) * 10 * k;
                dc.DrawLine(_ntFinishOutline, c - normal, c + normal);
                dc.DrawLine(_ntFinish, c - normal, c + normal);
            }
        }

        if (s.Items.Sectors)
        {
            var starts = vm.SectorStarts;
            for (var i = 1; i < starts.Count; i++)
            {
                if (NextTurnsMap.TryOffset(starts[i], myPct, meters, drawn, out _))
                    dc.DrawEllipse(SectorDot, _ntDotEdge, Screen(t, map.At(starts[i])), 3.5 * k, 3.5 * k);
            }
        }

        for (var i = 0; i < cars.Length - 1; i++)
            DrawCar(dc, cars[i], Screen(t, new MapPoint(cars[i].X, cars[i].Y)), false, dot, s.Items.Numbers, _ntDotEdge);

        // A seta por último, por cima de tudo, sempre na cor de destaque.
        dc.DrawGeometry(me.Fill, _arrowPen, _arrow);
        dc.Pop();

        DrawSideBorder(dc, vm, s, round);
    }

    /// <summary>O fundo da forma redonda: um disco que vai até a margem (nada com "Fundo: Sem").</summary>
    private static void DrawDisk(DrawingContext dc, TrackMapViewModel vm, double w, double h)
    {
        if (vm.Background is SolidColorBrush { Color.A: > 0 } disk)
            dc.DrawEllipse(disk, null, new Point(w / 2, h / 2), h / 2 + PanelMargin, h / 2 + PanelMargin);
    }

    /// <summary>
    /// Carro ao lado: o lado da borda acende, com a informação e as cores do Radar (§5.16). Sem fundo não há moldura:
    /// aparece só o lado aceso, com o contorno do trecho para ler sobre o jogo.
    /// </summary>
    private void DrawSideBorder(DrawingContext dc, TrackMapViewModel vm, TrackMapSettings s, bool round)
    {
        if (s.SideBorder && RadarColors.For(vm.Alert) is { } zone)
        {
            var pen = zone == RadarColors.BothSides ? _edgeBoth! : _edgeOne!;
            var left = round ? _roundLeft! : _rectLeft!;
            var right = round ? _roundRight! : _rectRight!;
            if (vm.Sides.Left > 0)
                DrawEdge(dc, pen, left, vm.HasBackground);
            if (vm.Sides.Right > 0)
                DrawEdge(dc, pen, right, vm.HasBackground);
        }
    }

    private void DrawEdge(DrawingContext dc, Pen pen, Geometry edge, bool hasBackground)
    {
        if (!hasBackground)
            dc.DrawGeometry(null, _edgeOutline!, edge);
        dc.DrawGeometry(null, pen, edge);
    }

    /// <summary>O pedaço do pit lane que cai no trecho desenhado (um pedaço por trecho contínuo de pontos gravados).</summary>
    private void DrawPitStretch(DrawingContext dc, TrackMap map, NextTurnsTransform t, double myPct, double meters,
        MapStretch stretch)
    {
        var pitLane = map.PitLane;
        var any = false;
        for (var i = 0; i < pitLane.Count && !any; i++)
            any = NextTurnsMap.TryOffset(pitLane[i].Pct, myPct, meters, stretch, out _);
        if (!any)
            return;
        var pit = new StreamGeometry();
        using (var ctx = pit.Open())
        {
            var open = false;
            for (var i = 0; i < pitLane.Count; i++)
            {
                var p = pitLane[i];
                if (!NextTurnsMap.TryOffset(p.Pct, myPct, meters, stretch, out _))
                {
                    open = false;
                    continue;
                }
                var point = Screen(t, new MapPoint(p.X, p.Y));
                if (open)
                {
                    ctx.LineTo(point, true, true);
                }
                else
                {
                    ctx.BeginFigure(point, false, false);
                    open = true;
                }
            }
        }
        pit.Freeze();
        dc.DrawGeometry(null, _ntPitOutline!, pit);
        dc.DrawGeometry(null, _ntPit!, pit);
    }

    /// <summary>
    /// Canetas, recortes, seta e lados da borda de próximas curvas: refeitos só quando o tamanho, os pontos ou a forma
    /// mudam (a seta fica mais alta na redonda).
    /// </summary>
    private void PrepareNextTurns(double w, double h, double k, double dot, bool round)
    {
        var key = (w, h, dot, round);
        if (_ntOutline is not null && key == _ntKey)
            return;
        _ntKey = key;

        // Pista de 10 (era 7, escura) com 2,5 de contorno de cada lado, em unidades do mockup (k).
        _ntOutline = Frozen(RoundPen(NearOutline, 15 * k));
        _ntAsphalt = Frozen(RoundPen(NearAsphalt, 10 * k));
        // Pit lane: tracejado cinza sobre uma faixa escura, que aparece sobre a pista clara e some no fundo escuro.
        var pit = RoundPen(NearPit, 3 * k);
        pit.DashStyle = new DashStyle([4.0 / 3, 1.0], 0);
        pit.DashCap = PenLineCap.Flat;
        _ntPit = Frozen(pit);
        _ntPitOutline = Frozen(RoundPen(NearOutline, 6 * k));
        _ntFinish = Frozen(new Pen(FinishLine, 3 * k));
        _ntFinishOutline = Frozen(new Pen(NearOutline, 5 * k));
        _ntDotEdge = Frozen(new Pen(NearOutline, 0.12 * 13));
        _arrowPen = Frozen(new Pen(ArrowEdge, 2 * k) { LineJoin = PenLineJoin.Round });
        // A borda acesa ocupa a faixa da margem (metade dela), com o contorno do trecho por baixo quando não há fundo.
        var edge = PanelMargin / 2;
        _edgeOne = Frozen(RoundPen(RadarColors.OneSide, edge));
        _edgeBoth = Frozen(RoundPen(RadarColors.BothSides, edge));
        _edgeOutline = Frozen(RoundPen(NearOutline, edge + 3));

        var clip = new RectangleGeometry(new Rect(0, 0, w, h));
        clip.Freeze();
        _clip = clip;
        var roundClip = new EllipseGeometry(new Point(w / 2, h / 2), h / 2, h / 2);
        roundClip.Freeze();
        _roundClip = roundClip;

        // Lados da borda: barras no meio da margem da caixa retangular; arcos de ±45° no meio da margem do círculo.
        _rectLeft = FrozenFigure(false, new Point(-edge, 0), new Point(-edge, h));
        _rectRight = FrozenFigure(false, new Point(w + edge, 0), new Point(w + edge, h));
        var r = h / 2 + edge;
        var dx = r * Math.Cos(45 * Math.PI / 180);
        var dy = r * Math.Sin(45 * Math.PI / 180);
        _roundLeft = FrozenArc(new Point(w / 2 - dx, h / 2 - dy), new Point(w / 2 - dx, h / 2 + dy), r, SweepDirection.Counterclockwise);
        _roundRight = FrozenArc(new Point(w / 2 + dx, h / 2 - dy), new Point(w / 2 + dx, h / 2 + dy), r, SweepDirection.Clockwise);

        // Seta para cima, com um entalhe embaixo; a ponta fica à frente do seu ponto.
        var cx = w / 2;
        var cy = h * (1 - NextTurnsMap.ArrowFromBottomFor(round));
        var a = dot * 0.8;
        _arrow = FrozenFigure(true,
            new Point(cx, cy - a), new Point(cx + 0.72 * a, cy + 0.8 * a), new Point(cx, cy + 0.4 * a),
            new Point(cx - 0.72 * a, cy + 0.8 * a));
    }

    private static Point Screen(NextTurnsTransform t, MapPoint p)
    {
        var (x, y) = t.Apply(p.X, p.Y);
        return new Point(x, y);
    }

    private static Pen Frozen(Pen pen)
    {
        pen.Freeze();
        return pen;
    }

    private static StreamGeometry FrozenFigure(bool closed, params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], true, closed);
            for (var i = 1; i < points.Length; i++)
                ctx.LineTo(points[i], true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private static StreamGeometry FrozenArc(Point from, Point to, double radius, SweepDirection sweep)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(from, false, false);
            ctx.ArcTo(to, new Size(radius, radius), 0, false, sweep, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private Drawing BuildTrack(TrackMap map, MapItems items, double k, IReadOnlyList<double> sectorStarts)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var line = Polyline(map.Line.Select(p => _transform.Apply(p.X, p.Y)), closed: true);
            dc.DrawGeometry(null, RoundPen(Outline, 12 * k), line);
            dc.DrawGeometry(null, RoundPen(Asphalt, 7 * k), line);

            if (items.PitLane && map.PitLane.Count > 1)
            {
                var pit = Polyline(map.PitLane.Select(p => _transform.Apply(p.X, p.Y)), closed: false);
                var pen = RoundPen(PitLine, 3 * k);
                pen.DashStyle = new DashStyle([4.0 / 3, 1.0], 0);
                pen.DashCap = PenLineCap.Flat;
                dc.DrawGeometry(null, pen, pit);
            }

            if (items.FinishLine)
            {
                // Perpendicular ao traçado na linha de chegada, um pouco mais larga que a pista.
                var a = _transform.Apply(map.At(1 - 0.005).X, map.At(1 - 0.005).Y);
                var b = _transform.Apply(map.At(0.005).X, map.At(0.005).Y);
                var c = _transform.Apply(map.At(0).X, map.At(0).Y);
                var dir = b - a;
                if (dir.Length > 0)
                {
                    dir.Normalize();
                    var normal = new Vector(-dir.Y, dir.X) * 10 * k;
                    dc.DrawLine(new Pen(FinishLine, 3 * k), c - normal, c + normal);
                }
            }

            if (items.Sectors)
            {
                // Começo de cada setor depois do primeiro (o primeiro é a linha de chegada).
                foreach (var pct in sectorStarts.Skip(1))
                {
                    var p = map.At(pct);
                    dc.DrawEllipse(SectorDot, null, _transform.Apply(p.X, p.Y), 3.5 * k, 3.5 * k);
                }
            }
        }
        group.Freeze();
        return group;
    }

    private FormattedText Number(string number, double size, Brush brush) =>
        _numbers.Get(number, Math.Round(size, 1), brush, VisualTreeHelper.GetDpi(this).PixelsPerDip, this,
            static (canvas, n, s, b) => canvas.CreateNumber(n, s, (Brush)b));

    private FormattedText CreateNumber(string number, double size, Brush brush)
    {
        _numberFace ??= new Typeface(TryFindResource("FontMono") as FontFamily ?? new FontFamily("Consolas"),
            FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        return new FormattedText(number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _numberFace, size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    /// <summary>Contorno do seu ponto: a mesma cor, transparente (refeito só se a cor de destaque mudar).</summary>
    private Pen RingPen(Brush fill)
    {
        if (_ringPen is null || !ReferenceEquals(fill, _ringFill))
        {
            var color = fill is SolidColorBrush b ? b.Color : Colors.Orange;
            var ring = new SolidColorBrush(Color.FromArgb(0x73, color.R, color.G, color.B));
            _ringPen = new Pen(ring, 0.2 * 13);
            _ringPen.Freeze();
            _ringFill = fill;
        }
        return _ringPen;
    }

    private static Pen RoundPen(Brush brush, double thickness) => new(brush, thickness)
    {
        LineJoin = PenLineJoin.Round,
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
    };

    private static StreamGeometry Polyline(IEnumerable<Point> points, bool closed)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            var first = true;
            foreach (var p in points)
            {
                if (first)
                    ctx.BeginFigure(p, false, closed);
                else
                    ctx.LineTo(p, true, true);
                first = false;
            }
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Do traçado normalizado (x leste, y norte) para a tela: gira e encaixa centralizado, sem distorcer.</summary>
    private readonly record struct Transform2D(double Cos, double Sin, double Scale, double OffsetX, double OffsetY)
    {
        public static Transform2D Fit(TrackMap map, double w, double h, int rotation, double margin)
        {
            var rad = rotation * Math.PI / 180;
            var t = new Transform2D(Math.Cos(rad), Math.Sin(rad), 1, 0, 0);
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in map.Line.Select(p => (p.X, p.Y)).Concat(map.PitLane.Select(p => (p.X, p.Y))))
            {
                var r = t.Rotate(p.X, p.Y);
                minX = Math.Min(minX, r.X);
                maxX = Math.Max(maxX, r.X);
                minY = Math.Min(minY, r.Y);
                maxY = Math.Max(maxY, r.Y);
            }
            var scale = Math.Min((w - 2 * margin) / Math.Max(maxX - minX, 1e-6), (h - 2 * margin) / Math.Max(maxY - minY, 1e-6));
            var offX = (w - (maxX - minX) * scale) / 2 - minX * scale;
            var offY = (h - (maxY - minY) * scale) / 2 - minY * scale;
            return t with { Scale = scale, OffsetX = offX, OffsetY = offY };
        }

        public Point Apply(double x, double y)
        {
            var r = Rotate(x, y);
            return new Point(OffsetX + r.X * Scale, OffsetY + r.Y * Scale);
        }

        /// <summary>Norte para cima (y da tela cresce para baixo), girado no sentido horário.</summary>
        private Point Rotate(double x, double y)
        {
            var sy = 1 - y;
            return new Point(x * Cos - sy * Sin, x * Sin + sy * Cos);
        }
    }
}
