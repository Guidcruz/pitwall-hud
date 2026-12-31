using System.Windows;
using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Overlays.Common;
using PitWall.Overlays.Standings;

namespace PitWall.Overlays.Radar;

/// <summary>
/// Desenho do Radar "redondo esfumado" (docs/04 §7): círculo sem borda com fundo radial em <c>bg</c> que some na
/// borda; você no centro, só o contorno, na cor de acento; o carro ao lado preenchido em <c>text-2</c> e o que chega
/// em <c>text-muted</c> a 60 %, todos com a mesma forma de carro; o lado ocupado acende numa luz que nasce na borda
/// e some para dentro. Desenha numa caixa de 132 unidades (<see cref="RadarLayout"/>) escalada para o diâmetro.
/// Pincéis, canetas, formas e transformações ficam em cache: a cada quadro só as posições dos carros mudam.
/// </summary>
public sealed class RadarCanvas : FrameworkElement
{
    /// <summary>A cor de acento, pelo recurso "Acc" (muda quando o usuário troca a cor).</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(nameof(Accent), typeof(Brush),
        typeof(RadarCanvas), new FrameworkPropertyMetadata(Brushes.OrangeRed, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Color BgColor = Color.FromRgb(0x0D, 0x0F, 0x13);
    private static readonly Pen CarEdge = FrozenPen(StandingsCells.Brush(0x0D0F13, 0xB3), 1);
    private static readonly Brush ArrowFill = StandingsCells.Brush(0xE8C547);
    private static readonly Geometry CarShape = Frozen(CarFigure(0, 0));
    private static readonly Geometry YouShape = Frozen(CarFigure(RadarLayout.Center, RadarLayout.Center));
    private static readonly Geometry Circle = Frozen(new EllipseGeometry(
        new Point(RadarLayout.Center, RadarLayout.Center), RadarLayout.Radius, RadarLayout.Radius));
    private static readonly Geometry Arrow = Frozen(Geometry.Parse("M66 98l8 10h-5v12h-6v-12h-5z"));

    // A luz do lado ocupado (prévia aprovada): gradiente com o centro na borda daquele lado, raio de 0,6 da caixa do
    // círculo (RadiusX/RadiusY relativos à caixa) e opacidade 0,95 no centro, 0,4 em 0,35 e 0 na ponta. A cor é a da borda
    // do Mapa (RadarColors), sem a transparência dela: a luz tem a própria.
    private static readonly Brush GlowLeftOne = Glow(RadarColors.OneSide, 0);
    private static readonly Brush GlowRightOne = Glow(RadarColors.OneSide, 1);
    private static readonly Brush GlowLeftBoth = Glow(RadarColors.BothSides, 0);
    private static readonly Brush GlowRightBoth = Glow(RadarColors.BothSides, 1);

    private readonly TranslateTransform[] _slots =
        [new TranslateTransform(), new TranslateTransform(), new TranslateTransform(), new TranslateTransform()];
    private RadarViewModel? _viewModel;
    private ScaleTransform? _scale;
    private Brush? _background;
    private byte _backgroundAlpha;
    private Pen? _youPen;
    private Brush? _youAccent;

    public RadarCanvas() => SetResourceReference(AccentProperty, "Acc");

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public void Attach(RadarViewModel viewModel)
    {
        _viewModel = viewModel;
        viewModel.Changed += InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var vm = _viewModel;
        var size = ActualWidth;
        if (vm is null || size <= 0)
            return;

        if (_scale is null || _scale.ScaleX != size / RadarLayout.Box)
            _scale = Frozen(new ScaleTransform(size / RadarLayout.Box, size / RadarLayout.Box));
        dc.PushTransform(_scale);

        // O fundo: opacidade cheia (a do overlay) no centro, 78 % dela a 55 % do raio e nada na borda.
        if (BackgroundFor(vm.Background) is { } background)
            dc.DrawGeometry(background, null, Circle);

        dc.PushClip(Circle);
        if (vm.Alert != RadarAlert.None)
        {
            var both = vm.Alert == RadarAlert.BothSides;
            if (vm.GlowLeft)
                dc.DrawGeometry(both ? GlowLeftBoth : GlowLeftOne, null, Circle);
            if (vm.GlowRight)
                dc.DrawGeometry(both ? GlowRightBoth : GlowRightOne, null, Circle);
        }
        if (vm.FasterBehind)
            dc.DrawGeometry(ArrowFill, null, Arrow);

        var dots = vm.Dots;
        for (var i = 0; i < dots.Length && i < _slots.Length; i++)
        {
            ref readonly var dot = ref dots[i];
            var slot = _slots[i];
            slot.X = RadarLayout.LaneX(dot.Side);
            slot.Y = RadarLayout.CarY(dot.OffsetMeters, dot.Side);
            // Quem chega fica na sua coluna, mais apagado: o jogo ainda não diz de que lado ele vai passar.
            var approaching = dot.Side == RadarSide.None;
            if (approaching)
                dc.PushOpacity(0.6);
            dc.PushTransform(slot);
            dc.DrawGeometry(dot.Fill, CarEdge, CarShape);
            dc.Pop();
            if (approaching)
                dc.Pop();
        }
        dc.Pop();

        // Você por cima de tudo, fixo no centro: só o contorno, na cor de acento.
        dc.DrawGeometry(null, YouPen(), YouShape);
        dc.Pop();
    }

    /// <summary>O seu contorno na cor de acento (refeito só quando a cor muda; o pincel do tema não é congelado aqui).</summary>
    private Pen YouPen()
    {
        var accent = Accent;
        if (_youPen is null || !ReferenceEquals(_youAccent, accent))
        {
            var brush = accent.IsFrozen ? accent : (Brush)accent.GetCurrentValueAsFrozen();
            _youPen = FrozenPen(brush, 2.2);
            _youAccent = accent;
        }
        return _youPen;
    }

    /// <summary>O fundo radial com a opacidade do overlay (refeito só quando ela muda); nulo sem fundo.</summary>
    private Brush? BackgroundFor(Brush overlay)
    {
        var alpha = overlay is SolidColorBrush b ? b.Color.A : (byte)0;
        if (alpha == 0)
            return null;
        if (_background is null || alpha != _backgroundAlpha)
        {
            var brush = new RadialGradientBrush();
            brush.GradientStops.Add(new GradientStop(WithAlpha(BgColor, alpha), 0));
            brush.GradientStops.Add(new GradientStop(WithAlpha(BgColor, (byte)Math.Round(alpha * 0.78)), 0.55));
            brush.GradientStops.Add(new GradientStop(WithAlpha(BgColor, 0), 1));
            _background = Frozen(brush);
            _backgroundAlpha = alpha;
        }
        return _background;
    }

    private static Brush Glow(Brush side, double centerX)
    {
        var color = WithAlpha(((SolidColorBrush)side).Color, 0xFF);
        var brush = new RadialGradientBrush
        {
            Center = new Point(centerX, 0.5),
            GradientOrigin = new Point(centerX, 0.5),
            RadiusX = 0.6,
            RadiusY = 0.6,
        };
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, 242), 0));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, 102), 0.35));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, 0), 1));
        return Frozen(brush);
    }

    /// <summary>
    /// A forma de carro da prévia, com o centro em (<paramref name="cx"/>, <paramref name="cy"/>): 10 de largura, 19 de
    /// comprimento, cantos de trás arredondados e a frente levemente afilada (1 unidade além do comprimento).
    /// </summary>
    private static StreamGeometry CarFigure(double cx, double cy)
    {
        const double w = RadarLayout.CarWidth / 2;
        const double h = RadarLayout.CarLength / 2;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(cx - w, cy + h - 3), true, true);
            ctx.LineTo(new Point(cx - w, cy - h + 5), true, true);
            ctx.QuadraticBezierTo(new Point(cx - w, cy - h), new Point(cx, cy - h - 1), true, true);
            ctx.QuadraticBezierTo(new Point(cx + w, cy - h), new Point(cx + w, cy - h + 5), true, true);
            ctx.LineTo(new Point(cx + w, cy + h - 3), true, true);
            ctx.QuadraticBezierTo(new Point(cx + w, cy + h), new Point(cx + w - 3, cy + h), true, true);
            ctx.LineTo(new Point(cx - w + 3, cy + h), true, true);
            ctx.QuadraticBezierTo(new Point(cx - w, cy + h), new Point(cx - w, cy + h - 3), true, true);
        }
        return geometry;
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Pen FrozenPen(Brush brush, double thickness) =>
        Frozen(new Pen(brush, thickness) { LineJoin = PenLineJoin.Round });

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
