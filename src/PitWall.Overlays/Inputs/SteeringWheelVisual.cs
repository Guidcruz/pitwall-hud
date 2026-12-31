using System.Windows;
using System.Windows.Media;
using PitWall.Core.Calc;

namespace PitWall.Overlays.Inputs;

/// <summary>
/// Volante do Inputs nos três formatos (docs/04 §4): redondo, fórmula e protótipo, desenhados num quadro de 40×40 e
/// escalados para o tamanho do elemento. O ângulo só gira uma transformação já desenhada (sem redesenhar a 60 Hz); o
/// formato, o tamanho e o batente redesenham. A marca do topo fica na cor de destaque, vermelha no batente.
/// </summary>
public sealed class SteeringWheelVisual : FrameworkElement
{
    public static readonly DependencyProperty AngleProperty = DependencyProperty.Register(nameof(Angle), typeof(double),
        typeof(SteeringWheelVisual), new PropertyMetadata(0.0, (d, e) => ((SteeringWheelVisual)d)._rotation.Angle = (double)e.NewValue));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(WheelKind),
        typeof(SteeringWheelVisual), new FrameworkPropertyMetadata(WheelKind.Round, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AtLockProperty = DependencyProperty.Register(nameof(AtLock), typeof(bool),
        typeof(SteeringWheelVisual), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Rim = Freeze(new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)));
    private static readonly Brush Body = Freeze(new SolidColorBrush(Color.FromRgb(0x2C, 0x32, 0x3D)));
    private static readonly Brush Screen = Freeze(new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1B)));
    private static readonly Brush LockRed = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x5A)));

    private readonly RotateTransform _rotation = new();

    /// <summary>Graus na tela (positivo = horário, para a direita).</summary>
    public double Angle
    {
        get => (double)GetValue(AngleProperty);
        set => SetValue(AngleProperty, value);
    }

    public WheelKind Kind
    {
        get => (WheelKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public bool AtLock
    {
        get => (bool)GetValue(AtLockProperty);
        set => SetValue(AtLockProperty, value);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        _rotation.CenterX = sizeInfo.NewSize.Width / 2;
        _rotation.CenterY = sizeInfo.NewSize.Height / 2;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0)
            return;
        var k = size / 40;
        var marker = AtLock ? LockRed : TryFindResource("Acc") as Brush ?? Brushes.Orange;
        dc.PushTransform(_rotation);
        dc.PushTransform(new ScaleTransform(k, k));
        switch (Kind)
        {
            case WheelKind.Formula:
                DrawFormula(dc, marker);
                break;
            case WheelKind.Prototype:
                DrawPrototype(dc, marker);
                break;
            default:
                DrawRound(dc, marker);
                break;
        }
        dc.Pop();
        dc.Pop();
    }

    /// <summary>Aro redondo com três raios (como o ícone de sempre, com o raio de baixo).</summary>
    private static void DrawRound(DrawingContext dc, Brush marker)
    {
        var rim = new Pen(Rim, 3);
        dc.DrawEllipse(null, rim, new Point(20, 20), 16, 16);
        var spoke = new Pen(Rim, 2.5);
        dc.DrawLine(spoke, new Point(6, 22), new Point(34, 22));
        dc.DrawLine(spoke, new Point(20, 22), new Point(20, 34));
        dc.DrawEllipse(Body, new Pen(Rim, 1), new Point(20, 22), 4.5, 4.5);
        dc.DrawLine(Marker(marker, 3.5), new Point(20, 4), new Point(20, 10));
    }

    /// <summary>Fórmula moderno: corpo achatado com tela no meio e duas alças verticais nas pontas.</summary>
    private static void DrawFormula(DrawingContext dc, Brush marker)
    {
        var outline = new Pen(Rim, 1.5);
        dc.DrawRoundedRectangle(Body, outline, new Rect(9, 13, 22, 15), 3, 3);
        dc.DrawRoundedRectangle(Rim, null, new Rect(3, 9, 7, 22), 3.5, 3.5);
        dc.DrawRoundedRectangle(Rim, null, new Rect(30, 9, 7, 22), 3.5, 3.5);
        dc.DrawRoundedRectangle(Screen, null, new Rect(14, 16, 12, 6), 1, 1);
        dc.DrawLine(Marker(marker, 3), new Point(20, 9), new Point(20, 13));
    }

    /// <summary>Protótipo: retângulo largo de topo e base retos, alças dos lados e tela grande.</summary>
    private static void DrawPrototype(DrawingContext dc, Brush marker)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(5, 11), isFilled: true, isClosed: true);
            g.LineTo(new Point(35, 11), true, true);
            g.LineTo(new Point(37, 15), true, true);
            g.LineTo(new Point(37, 27), true, true);
            g.LineTo(new Point(33, 31), true, true);
            g.LineTo(new Point(7, 31), true, true);
            g.LineTo(new Point(3, 27), true, true);
            g.LineTo(new Point(3, 15), true, true);
        }
        geometry.Freeze();
        dc.DrawGeometry(Body, new Pen(Rim, 2.5), geometry);
        dc.DrawRoundedRectangle(Screen, new Pen(Rim, 0.8), new Rect(12, 15, 16, 9), 1, 1);
        dc.DrawLine(Marker(marker, 3), new Point(20, 7), new Point(20, 12));
    }

    private static Pen Marker(Brush brush, double thickness) =>
        new(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
