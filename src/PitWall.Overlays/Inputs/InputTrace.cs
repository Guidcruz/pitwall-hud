using System.Windows;
using System.Windows.Media;
using PitWall.Core.Telemetry;
using PitWall.Overlays.Standings;

namespace PitWall.Overlays.Inputs;

/// <summary>
/// Gráfico de histórico dos pedais (mockup Inputs.dc.html: caixa 200×80 com linhas a 25/50/75%). Desenha direto
/// em <see cref="OnRender"/> a partir do <see cref="InputHistory"/>; quem chama pede o redesenho a cada quadro.
/// </summary>
public sealed class InputTrace : FrameworkElement
{
    private static readonly Brush Background = StandingsCells.Brush(0xFFFFFF, 0x0A);
    private static readonly Pen GridPen = Freeze(new Pen(StandingsCells.Brush(0xFFFFFF, 0x14), 1));
    private static readonly SolidColorBrush ThrottleBrush = StandingsCells.Brush(0x3DD68C);
    private static readonly SolidColorBrush BrakeBrush = StandingsCells.Brush(0xFF6B6B);
    private static readonly SolidColorBrush ClutchBrush = StandingsCells.Brush(0x4DA3FF);

    private InputHistory? _history;
    private double _seconds = 5;
    private double _thickness = 2.2;
    private bool _throttle = true;
    private bool _brake = true;
    private bool _clutch;
    private Pen _throttlePen = null!;
    private Pen _brakePen = null!;
    private Pen _clutchPen = null!;

    public InputTrace()
    {
        BuildPens();
    }

    public void Configure(InputHistory history, double seconds, double thickness, bool throttle, bool brake, bool clutch)
    {
        _history = history;
        _seconds = seconds;
        _throttle = throttle;
        _brake = brake;
        _clutch = clutch;
        if (Math.Abs(thickness - _thickness) > 1e-9)
        {
            _thickness = thickness;
            BuildPens();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0)
            return;
        dc.DrawRoundedRectangle(Background, null, new Rect(0, 0, w, h), 3.9, 3.9);
        for (var k = 1; k <= 3; k++)
        {
            var y = Math.Round(h * k / 4) + 0.5;
            dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
        }

        if (_history is not { Count: > 1 } history || history.Last is not { } last)
            return;
        var from = last.Time - _seconds;
        var first = Math.Max(0, history.FirstAtOrAfter(from) - 1);
        dc.PushClip(TraceClip(w, h));
        if (_clutch)
            DrawLine(dc, history, first, from, w, h, _clutchPen, Pedal.Clutch);
        if (_throttle)
            DrawLine(dc, history, first, from, w, h, _throttlePen, Pedal.Throttle);
        if (_brake)
            DrawLine(dc, history, first, from, w, h, _brakePen, Pedal.Brake);
        dc.Pop();
    }

    private enum Pedal { Throttle, Brake, Clutch }

    private void DrawLine(DrawingContext dc, InputHistory history, int first, double from, double w, double h, Pen pen,
        Pedal pedal)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            var lastX = double.NegativeInfinity;
            var last = history.Count - 1;
            for (var i = first; i <= last; i++)
            {
                var s = history[i];
                var x = (s.Time - from) / _seconds * w;
                // No máximo um ponto por pixel: a 60 Hz, 5 s são 300 amostras para ~200 px de largura.
                if (i != first && i != last && x - lastX < 1)
                    continue;
                lastX = x;
                var v = pedal switch { Pedal.Throttle => s.Throttle, Pedal.Brake => s.Brake, _ => s.Clutch };
                // Mesma margem do mockup: 78 − v × 74 numa altura de 80.
                var point = new Point(x, h * (78 - v * 74) / 80);
                if (i == first)
                    ctx.BeginFigure(point, false, false);
                else
                    ctx.LineTo(point, true, true);
            }
        }
        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private RectangleGeometry? _clip;

    /// <summary>O recorte só muda com o tamanho; não precisa ser criado a cada quadro.</summary>
    private RectangleGeometry TraceClip(double w, double h)
    {
        if (_clip is null || _clip.Rect.Width != w || _clip.Rect.Height != h)
        {
            _clip = new RectangleGeometry(new Rect(0, 0, w, h));
            _clip.Freeze();
        }
        return _clip;
    }

    private void BuildPens()
    {
        _throttlePen = LinePen(ThrottleBrush, _thickness);
        _brakePen = LinePen(BrakeBrush, _thickness);
        _clutchPen = LinePen(ClutchBrush, _thickness);
    }

    private static Pen LinePen(Brush brush, double thickness) => Freeze(new Pen(brush, thickness)
    {
        LineJoin = PenLineJoin.Round,
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
    });

    private static Pen Freeze(Pen pen)
    {
        pen.Freeze();
        return pen;
    }
}
