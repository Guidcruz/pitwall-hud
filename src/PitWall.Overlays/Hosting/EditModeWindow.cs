using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using PitWall.Overlays.Native;
using PitWall.UI.Localization;
using static PitWall.Overlays.Native.NativeMethods;

namespace PitWall.Overlays.Hosting;

/// <summary>
/// Fundo do modo edição num monitor (docs/03 §8): escurece levemente o jogo, desenha a grade de 32 px alinhada à
/// área útil, mostra as guias de encaixe enquanto um overlay é arrastado e, num dos monitores, a faixa "MODO EDIÇÃO".
/// Recebe o teclado: Esc sai, setas movem o overlay selecionado, Ctrl+Z desfaz. Só existe nos monitores com overlays
/// (cada fundo é uma janela do tamanho do monitor).
/// </summary>
public sealed class EditModeWindow : Window
{
    private readonly MonitorInfo _monitor;
    private readonly Canvas _guides = new() { IsHitTestVisible = false };
    private nint _hwnd;

    public EditModeWindow(MonitorInfo monitor, bool showBanner)
    {
        _monitor = monitor;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false; // quem precisa do teclado chama Activate(); os outros não roubam o foco
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        Width = 100;
        Height = 100;
        SetResourceReference(FontFamilyProperty, "FontUi");
        Background = new SolidColorBrush(Color.FromArgb(0x47, 0, 0, 0));

        var root = new Grid();
        root.Children.Add(new Border { Background = GridBrush(monitor) });
        root.Children.Add(_guides);
        if (showBanner)
            root.Children.Add(BuildBanner());
        Content = root;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            OverlayRendering.UseSoftware(this);
            FitMonitor();
        };
        // Uma troca de escala que não veio do FitMonitor (a tela mudou de escala com o modo edição aberto): o WPF aplica
        // o retângulo sugerido pelo Windows, e o fundo volta para a tela logo depois.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(FitMonitor);
        MouseLeftButtonDown += (_, _) => BackgroundClicked?.Invoke();
        KeyDown += OnKeyDown;
    }

    public MonitorInfo Monitor => _monitor;

    /// <summary>
    /// O fundo do tamanho exato da tela (pixels físicos). A janela nasce em −32000, na escala da tela mais perto dali;
    /// levada para uma tela com outra escala, o Windows manda o WM_DPICHANGED com um retângulo sugerido "na escala
    /// nova" (o tamanho de antes vezes a escala nova ÷ antiga), e o WPF o aplica dentro do próprio SetWindowPos
    /// (HwndTarget.OnDpiChanged). Pela leitura do código (L.34), a 1080p a 150 % ficaria com um fundo de 2880×1620,
    /// passando da tela e escurecendo parte do ultrawide; o roteiro tools/qa/edit-mode.ps1 confere o retângulo. Se ele
    /// não é o da tela, de novo, já na escala dela.
    /// </summary>
    private void FitMonitor()
    {
        if (_hwnd == 0)
            return;
        var b = _monitor.Bounds;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (GetWindowRect(_hwnd, out var r) && r.Left == b.X && r.Top == b.Y && r.Right == b.Right && r.Bottom == b.Bottom)
                return;
            SetWindowPos(_hwnd, HWND_TOPMOST, b.X, b.Y, b.Width, b.Height, SWP_NOACTIVATE);
        }
    }

    public event Action? ExitRequested;
    public event Action? BackgroundClicked;

    /// <summary>Setas: deslocamento em pixels lógicos (1, ou 8 com Shift).</summary>
    public event Action<int, int>? NudgeRequested;

    public event Action? UndoRequested;

    /// <summary>Guias de encaixe (pixels físicos) do overlay que está sendo arrastado neste monitor.</summary>
    public void ShowGuides(IReadOnlyList<SnapLine> guides)
    {
        _guides.Children.Clear();
        // A escala em que o fundo desenha (a da tela, depois do FitMonitor), e não a lida da tela quando ele nasceu.
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var b = _monitor.Bounds;
        foreach (var guide in guides)
        {
            var line = new Line { StrokeThickness = 1, SnapsToDevicePixels = true };
            line.SetResourceReference(Shape.StrokeProperty, "Acc");
            if (guide.Vertical)
            {
                line.X1 = line.X2 = (guide.Position - b.X) / dpi;
                line.Y1 = 0;
                line.Y2 = b.Height / dpi;
            }
            else
            {
                line.Y1 = line.Y2 = (guide.Position - b.Y) / dpi;
                line.X1 = 0;
                line.X2 = b.Width / dpi;
            }
            _guides.Children.Add(line);
        }
    }

    public void ClearGuides() => _guides.Children.Clear();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 8 : 1;
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        switch (e.Key)
        {
            case Key.Escape:
                ExitRequested?.Invoke();
                break;
            case Key.Left:
                NudgeRequested?.Invoke(-step, 0);
                break;
            case Key.Right:
                NudgeRequested?.Invoke(step, 0);
                break;
            case Key.Up:
                NudgeRequested?.Invoke(0, -step);
                break;
            case Key.Down:
                NudgeRequested?.Invoke(0, step);
                break;
            case Key.Z when ctrl:
                UndoRequested?.Invoke();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>Linhas a cada 32 px lógicos, começando no canto da área útil (onde a grade de encaixe começa).</summary>
    private static DrawingBrush GridBrush(MonitorInfo m)
    {
        const double cell = PlacementMath.GridDip;
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)), 1);
        var lines = new GeometryGroup();
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(cell, 0)));
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, cell)));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, cell, cell))));
        drawing.Children.Add(new GeometryDrawing(null, pen, lines));
        var offsetX = (m.WorkArea.X - m.Bounds.X) / m.DpiScale % cell;
        var offsetY = (m.WorkArea.Y - m.Bounds.Y) / m.DpiScale % cell;
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(offsetX, offsetY, cell, cell),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, cell, cell),
            ViewboxUnits = BrushMappingMode.Absolute,
        };
        brush.Freeze();
        return brush;
    }

    private UIElement BuildBanner()
    {
        var text = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("[Edit.Banner]")
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        text.SetResourceReference(TextBlock.ForegroundProperty, "AccOn");

        // Numa linha, como sempre; numa tela estreita em pixels lógicos (a 1080p a 150 % tem 1280), a faixa passava da
        // borda (L.34, foto do teste a 150 %): o BannerPanel a quebra, com cada linha centrada. Na tela normal, nada muda.
        var panel = new BannerPanel();
        panel.Children.Add(text);
        panel.Children.Add(HintChip("[Edit.ExitHint]"));
        panel.Children.Add(HintChip("[Edit.SnapHint]"));
        panel.Children.Add(HintChip("[Edit.KeysHint]"));

        var done = new Button { Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(12, 2, 12, 2) };
        done.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding("[Edit.Done]")
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        done.SetResourceReference(StyleProperty, "Button.Secondary");
        done.Click += (_, _) => ExitRequested?.Invoke();
        panel.Children.Add(done);

        var pill = new Border
        {
            Child = panel,
            Padding = new Thickness(16, 6, 8, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            // Os 16 dos lados só contam quando a faixa encosta nas bordas: centrada, ela fica onde sempre esteve.
            Margin = new Thickness(16, 14, 16, 0),
        };
        // Pílula: raio = metade da altura (um raio maior que isso o WPF desenha como elipse).
        pill.SizeChanged += (_, e) => pill.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        pill.SetResourceReference(Border.BackgroundProperty, "Acc");
        pill.MouseLeftButtonDown += (_, e) => e.Handled = true;
        return pill;
    }

    private static Border HintChip(string bindingPath)
    {
        var text = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        text.SetResourceReference(TextBlock.FontFamilyProperty, "FontMono");
        text.SetResourceReference(TextBlock.ForegroundProperty, "AccOn");
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(bindingPath)
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        return new Border
        {
            Child = text,
            Margin = new Thickness(10, 0, 0, 0),
            Padding = new Thickness(6, 2, 6, 2),
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Color.FromArgb(0x26, 0x1A, 0x12, 0x04)),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>
    /// O miolo da faixa: o texto, as dicas e o "Concluir", nessa ordem (o último filho é o botão). Cabendo, numa linha,
    /// como sempre. Numa tela estreita em pixels lógicos (L.34: a 1080p a 125 % tem 1536 e a 150 %, 1280), linhas
    /// centradas, com o "Concluir" sozinho na de baixo: ele cai no meio da tela, entre o Standings e o Relative, que nascem
    /// em y = 64 e ficam por cima do fundo (com a quebra à esquerda de um WrapPanel, o botão ficava atrás do Standings).
    /// Duas linhas (o texto e as dicas; o botão) quando o texto e as dicas cabem juntos; senão três (o texto; as dicas; o
    /// botão), e as dicas, se nem sozinhas couberem, quebram em mais linhas. Nada some (decisão do Guilherme de
    /// 2026-11-27: as dicas continuam na faixa estreita).
    /// </summary>
    internal sealed class BannerPanel : Panel
    {
        private readonly List<List<UIElement>> _rows = new();

        protected override Size MeasureOverride(Size availableSize)
        {
            var all = InternalChildren.Cast<UIElement>().ToList();
            foreach (var child in all)
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _rows.Clear();
            if (all.Count == 0)
                return default;
            var button = all[^1];
            var top = all.Take(all.Count - 1).ToList();
            var width = availableSize.Width;
            if (RowWidth(all) <= width)
            {
                _rows.Add(all);
            }
            else if (top.Count > 0 && RowWidth(top) <= width)
            {
                _rows.Add(top);
                _rows.Add([button]);
            }
            else
            {
                if (top.Count > 0)
                    _rows.Add([top[0]]);
                // As dicas, em quantas linhas precisarem, cada uma com o que couber.
                var row = new List<UIElement>();
                foreach (var hint in top.Skip(1))
                {
                    if (row.Count > 0 && RowWidth([.. row, hint]) > width)
                    {
                        _rows.Add(row);
                        row = new List<UIElement>();
                    }
                    row.Add(hint);
                }
                if (row.Count > 0)
                    _rows.Add(row);
                _rows.Add([button]);
            }
            return new Size(_rows.Max(RowWidth), _rows.Sum(RowHeight));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var y = 0.0;
            foreach (var row in _rows)
                y += Line(row, y, finalSize.Width);
            return finalSize;
        }

        /// <summary>
        /// A largura de uma linha: a soma dos itens, sem a margem da esquerda do primeiro (a que separa uma dica ou o botão
        /// do item de antes, numa linha só).
        /// </summary>
        private static double RowWidth(IReadOnlyList<UIElement> items) =>
            items.Count == 0 ? 0 : items.Sum(c => c.DesiredSize.Width) - LeftMargin(items[0]);

        private static double RowHeight(IReadOnlyList<UIElement> items) =>
            items.Count == 0 ? 0 : items.Max(c => c.DesiredSize.Height);

        private static double LeftMargin(UIElement item) => item is FrameworkElement { Margin.Left: var left } ? left : 0;

        /// <summary>Uma linha centrada a partir de <paramref name="y"/>, cada item no meio da altura dela; devolve a altura.</summary>
        private static double Line(IReadOnlyList<UIElement> items, double y, double width)
        {
            var height = RowHeight(items);
            var x = (width - RowWidth(items)) / 2 - (items.Count == 0 ? 0 : LeftMargin(items[0]));
            foreach (var item in items)
            {
                item.Arrange(new Rect(x, y + (height - item.DesiredSize.Height) / 2, item.DesiredSize.Width, item.DesiredSize.Height));
                x += item.DesiredSize.Width;
            }
            return height;
        }
    }
}
