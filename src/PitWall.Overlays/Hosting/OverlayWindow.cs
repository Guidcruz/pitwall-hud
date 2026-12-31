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

/// <summary>Conteúdo de um overlay: liga e desliga a própria atualização conforme está visível.</summary>
public interface IOverlayContent
{
    void SetActive(bool active);
}

/// <summary>
/// Conteúdo que desenha o próprio fundo (Radar: caixa e etiqueta separadas, barras nos cantos). A janela fica sem
/// fundo e entrega o pincel com a opacidade do overlay.
/// </summary>
public interface IOverlayOwnBackground
{
    void SetBackground(Brush background);
}

/// <summary>
/// Janela de um overlay (docs/01 §Janelas): sem borda, transparente, sempre por cima, fora da barra de tarefas,
/// sem roubar foco e, fora do modo edição, sem capturar cliques (WS_EX_TRANSPARENT). No modo edição mostra
/// contorno, alças, etiqueta "x · y · largura×altura · %" e permite arrastar (encaixe nos outros overlays, na tela e
/// numa grade de 8 px, <see cref="SnapProvider"/>; Alt solta) e mudar a escala.
/// Posições sempre em pixels físicos do "corpo" (o overlay em si, sem a margem do modo edição).
/// </summary>
public sealed class OverlayWindow : Window
{
    private static readonly Thickness EditPadding = new(14, 34, 14, 14);
    private const double MinScale = 0.5;
    private const double MaxScale = 2.5;

    private readonly Size _ghostSizeDip;
    private readonly Grid _frame = new();
    // O corpo (overlay ou fantasma), o contorno e as alças ficam numa caixa própria, encostada no canto: a etiqueta
    // do modo edição pode ser mais larga que o overlay sem esticá-lo (clicar num overlay estreito, como o Delta ou o
    // Radar, o alargava até a largura da etiqueta).
    private readonly Grid _box = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Border _body = new() { CornerRadius = new CornerRadius(8), ClipToBounds = true };
    private readonly ContentPresenter _presenter = new();
    private readonly TextBlock _failed = new()
    {
        Text = "—",
        FontSize = 28,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed,
    };
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly Grid _ghost = new();
    private readonly TextBlock _ghostHint = new() { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Border _outline = new() { IsHitTestVisible = false, CornerRadius = new CornerRadius(11) };
    private readonly Rectangle[] _handles = new Rectangle[4];
    private readonly StackPanel _label = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _coords = new() { FontSize = 12 };
    private readonly StackPanel _scalePills = new() { Orientation = Orientation.Horizontal };
    private Border? _defaultPill;
    private int _pillsScreenPercent;
    private nint _hwnd;
    private bool _editMode;
    private bool _selected;
    private bool _showGhost = true;
    private bool _canEnable = true;
    private DragState? _drag;
    // O Windows trocou a escala no meio do arrasto, e a troca ficou para o soltar (L.40).
    private bool _scaleDeferred;
    private Brush _background = Brushes.Transparent;

    public OverlayWindow(string overlayId, Size ghostSizeDip)
    {
        OverlayId = overlayId;
        _ghostSizeDip = ghostSizeDip;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        UseLayoutRounding = true;
        SetResourceReference(FontFamilyProperty, "FontUi");
        Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xEE));
        Title = overlayId;

        _presenter.LayoutTransform = _scale;
        _body.Child = new Grid { Children = { _presenter, _failed } };
        OverlayGuard.FailingChanged += OnFailingChanged;
        // A pílula "Tela · N%" tem o texto montado (não é binding): com outro idioma, as pílulas são refeitas, na thread
        // desta janela (o idioma pode trocar em outra), e a janela fechada sai do aviso.
        Loc.Instance.PropertyChanged += OnLanguageChanged;
        // Os dois avisos são estáticos: a janela fechada sai deles, senão ficaria presa na memória (auditoria de 27/11, C7).
        Closed += (_, _) =>
        {
            Loc.Instance.PropertyChanged -= OnLanguageChanged;
            OverlayGuard.FailingChanged -= OnFailingChanged;
        };
        BuildGhost();
        BuildEditChrome();

        _box.Children.Add(_body);
        _box.Children.Add(_ghost);
        _box.Children.Add(_outline);
        foreach (var handle in _handles)
            _box.Children.Add(handle);
        _frame.Children.Add(_box);
        _frame.Children.Add(_label);
        Content = _frame;

        _frame.MouseLeftButtonDown += OnBodyMouseDown;
        _frame.MouseMove += OnMouseMoveDrag;
        _frame.MouseLeftButtonUp += OnMouseUpDrag;
        _frame.LostMouseCapture += OnLostCaptureDrag;
        KeyDown += OnKeyDown;
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            ApplyExtendedStyle();
            OverlayRendering.UseSoftware(this);
            if (HwndSource.FromHwnd(_hwnd) is { } source)
                source.DpiChanged += OnHwndDpiChanged;
        };
        // O conteúdo cresce depois de posicionado (ex.: as linhas chegam): nunca deixar passar da tela.
        SizeChanged += (_, _) =>
        {
            if (_drag is null && IsVisible)
                KeepInsideWorkArea();
        };
        BackgroundOpacity = 0.85;
        ApplyVisualState();
    }

    public string OverlayId { get; }

    /// <summary>Selecionado no modo edição (pede para ser o único).</summary>
    public event Action<OverlayWindow>? SelectRequested;

    /// <summary>Clique duplo no fantasma de um overlay desligado.</summary>
    public event Action<OverlayWindow>? EnableRequested;

    /// <summary>Vai começar a arrastar, mudar a escala ou deslocar: a posição atual ainda vale (para desfazer).</summary>
    public event Action<OverlayWindow>? PlacementChanging;

    /// <summary>Terminou de arrastar ou mudar a escala.</summary>
    public event Action<OverlayWindow>? PlacementChanged;

    /// <summary>"Padrão" na etiqueta: posição e escala iniciais.</summary>
    public event Action<OverlayWindow>? DefaultRequested;

    /// <summary>Setas com o overlay em foco: deslocamento em pixels lógicos (1, ou 8 com Shift).</summary>
    public event Action<int, int>? NudgeRequested;

    public event Action? UndoRequested;

    public event Action? ExitRequested;

    /// <summary>
    /// Encaixe durante o arrasto: recebe o corpo onde o mouse o levou e devolve onde ele fica (outros overlays, tela,
    /// grade). Sem ele, só a grade fina do monitor.
    /// </summary>
    public Func<OverlayWindow, PixelRect, SnapResult>? SnapProvider { get; set; }

    /// <summary>Corpo em pixels físicos.</summary>
    public PixelRect BodyRect
    {
        get
        {
            var (x, y) = BodyOrigin;
            var (w, h) = BodySize;
            return new PixelRect(x, y, w, h);
        }
    }

    /// <summary>Setas do teclado: desloca sem encaixe (pixels físicos).</summary>
    public void Nudge(int dx, int dy)
    {
        var (x, y) = BodyOrigin;
        MoveBodyTo(x + dx, y + dy);
        PlacementChanged?.Invoke(this);
    }

    public bool HasOverlayContent => _presenter.Content is not null;

    public double OverlayScale { get; private set; } = 1;

    /// <summary>Opacidade do fundo (0–1); o conteúdo continua opaco.</summary>
    public double BackgroundOpacity
    {
        set
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Clamp(value, 0, 1) * 255), 13, 15, 19));
            brush.Freeze();
            _background = brush;
            ApplyBackground();
        }
    }

    private void ApplyBackground()
    {
        if (_presenter.Content is IOverlayOwnBackground own)
        {
            _body.Background = Brushes.Transparent;
            own.SetBackground(_background);
        }
        else
        {
            _body.Background = _background;
        }
    }

    public void SetContent(FrameworkElement? content)
    {
        (_presenter.Content as IOverlayContent)?.SetActive(false);
        _presenter.Content = content;
        ShowFailed(false);
        ApplyBackground();
        ApplyVisualState();
    }

    public void SetContentActive(bool active) => (_presenter.Content as IOverlayContent)?.SetActive(active);

    /// <summary>O conteúdo deste overlay deu erro ao atualizar (<see cref="OverlayGuard"/>): "—" no lugar, mesmo tamanho.</summary>
    private void OnFailingChanged(object owner, bool failing)
    {
        if (_presenter.Content is FrameworkElement content
            && (ReferenceEquals(owner, content) || ReferenceEquals(owner, content.DataContext)))
            ShowFailed(failing);
    }

    private void ShowFailed(bool failing)
    {
        _presenter.Visibility = failing ? Visibility.Hidden : Visibility.Visible;
        _failed.Visibility = failing ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetScale(double scale)
    {
        OverlayScale = Math.Round(Math.Clamp(Math.Round(scale / 0.05) * 0.05, MinScale, MaxScale), 2);
        _scale.ScaleX = _scale.ScaleY = OverlayScale;
        _body.CornerRadius = new CornerRadius(0.6 * 13 * OverlayScale);
        _ghost.Width = _ghostSizeDip.Width * OverlayScale;
        _ghost.Height = _ghostSizeDip.Height * OverlayScale;
        UpdateCoords();
    }

    /// <param name="enabled">Ligado no perfil.</param>
    /// <param name="canEnable">Já existe (os que ainda não foram feitos aparecem como "Em breve").</param>
    public void SetMode(bool editMode, bool enabled, bool canEnable)
    {
        // Saiu do modo edição com o botão ainda apertado: o arrasto acaba aqui, com a escala que ficou para o soltar (L.40).
        if (!editMode && _drag is not null && _hwnd != 0)
        {
            var (bx, by) = BodyOrigin;
            var (bw, bh) = BodySize;
            EndDrag(bx + bw / 2, by + bh / 2);
        }
        var bodyBefore = _hwnd != 0 ? BodyOrigin : ((int, int)?)null;
        _editMode = editMode;
        _showGhost = !enabled || !HasOverlayContent;
        _canEnable = canEnable;
        if (!editMode)
            _selected = false;
        ApplyVisualState();
        ApplyExtendedStyle();

        // A margem do modo edição cresce para cima/esquerda: mantém o corpo no mesmo lugar.
        if (bodyBefore is { } origin && IsVisible)
        {
            UpdateLayout();
            MoveBodyTo(origin.Item1, origin.Item2);
        }
    }

    /// <summary>Selecionado no modo edição (contorno e alças).</summary>
    public bool IsSelected => _selected;

    public void SetSelected(bool selected)
    {
        _selected = selected && _editMode;
        ApplyVisualState();
        UpdateCoords();
    }

    /// <summary>Canto superior esquerdo do corpo, em pixels físicos.</summary>
    public (int X, int Y) BodyOrigin
    {
        get
        {
            GetWindowRect(_hwnd, out var r);
            var dpi = DpiScale;
            var pad = _frame.Margin;
            return (r.Left + (int)Math.Round(pad.Left * dpi), r.Top + (int)Math.Round(pad.Top * dpi));
        }
    }

    /// <summary>Tamanho do corpo em pixels físicos (só o overlay ou o fantasma; a etiqueta não conta).</summary>
    public (int Width, int Height) BodySize
    {
        get
        {
            var dpi = DpiScale;
            return ((int)Math.Round(_box.ActualWidth * dpi), (int)Math.Round(_box.ActualHeight * dpi));
        }
    }

    public void MoveBodyTo(int x, int y)
    {
        if (_hwnd == 0)
            return;
        var dpi = DpiScale;
        PlaceWindow(x, y, dpi);
        // Levado para uma tela com outra escala (L.34): o WM_DPICHANGED chega dentro do SetWindowPos, o WPF troca a
        // escala da janela e aplica o retângulo sugerido pelo Windows. A margem do modo edição (14 e 34 lógicos) foi
        // contada na escala de antes, e o canto pode ter ido para onde o Windows sugeriu: põe o corpo no ponto de novo,
        // já na escala nova. Só na troca de tela; no resto, um SetWindowPos só. No arrasto do modo edição a escala não
        // troca aqui: fica para o soltar (OnHwndDpiChanged, L.40).
        var now = DpiScale;
        if (now != dpi)
            PlaceWindow(x, y, now);
        UpdateCoords();
    }

    /// <summary>A janela com o corpo em (x, y), pixels físicos, com a margem do modo edição na escala dada.</summary>
    private void PlaceWindow(int x, int y, double dpi)
    {
        var pad = _frame.Margin;
        SetWindowPos(_hwnd, 0, x - (int)Math.Round(pad.Left * dpi), y - (int)Math.Round(pad.Top * dpi), 0, 0,
            SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>A tela do overlay: a que tem a maior parte do corpo (<see cref="PlacementMath.MonitorOfBody"/>).</summary>
    public MonitorInfo CurrentMonitor() => MonitorOf(BodyRect);

    /// <summary>A tela de um corpo (pixels físicos): a com a maior parte dele; fora de todas, a mais perto do centro.</summary>
    public static MonitorInfo MonitorOf(PixelRect body) =>
        PlacementMath.MonitorOfBody(body, Monitors.All())
        ?? Monitors.FromPoint(body.X + body.Width / 2, body.Y + body.Height / 2);

    /// <summary>Se o corpo passou da área útil do monitor (cresceu para fora), desloca até caber (docs/11).</summary>
    public void KeepInsideWorkArea()
    {
        if (_hwnd == 0)
            return;
        var (x, y) = BodyOrigin;
        var (w, h) = BodySize;
        var work = MonitorOf(new PixelRect(x, y, w, h)).WorkArea;
        var nx = Math.Max(work.X, Math.Min(x, work.Right - w));
        var ny = Math.Max(work.Y, Math.Min(y, work.Bottom - h));
        if (nx != x || ny != y)
            MoveBodyTo(nx, ny);
    }

    /// <summary>Reafirma "sempre por cima" (alguns jogos tomam o topo ao ganhar foco).</summary>
    public void BringToTop()
    {
        if (_hwnd != 0)
            SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    /// <summary>Escala do Windows em que a janela está (as medidas de <see cref="BodySize"/> usam esta).</summary>
    internal double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>Mostra o conteúdo do overlay, não o fantasma (o tamanho é o de verdade).</summary>
    public bool ShowsContent => !_showGhost && HasOverlayContent;

    private void ApplyExtendedStyle()
    {
        if (_hwnd == 0)
            return;
        var style = (long)GetWindowLongPtr(_hwnd, GWL_EXSTYLE);
        style |= WS_EX_LAYERED | WS_EX_TOOLWINDOW;
        // No modo edição a janela aceita clique e foco: clicar num overlay traz o teclado para ele (setas, Ctrl+Z,
        // Esc), que fora dele estaria no jogo. Na pista, nunca rouba o foco nem o clique.
        style = _editMode
            ? style & ~(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE)
            : style | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, (nint)style);
    }

    private void ApplyVisualState()
    {
        _frame.Margin = _editMode ? EditPadding : new Thickness(0);
        _body.Visibility = _showGhost ? Visibility.Collapsed : Visibility.Visible;
        _ghost.Visibility = _showGhost ? Visibility.Visible : Visibility.Collapsed;
        _ghostHint.Text = _canEnable ? Loc.Instance["Overlay.GhostDisabled"] : Loc.Instance["Badge.Soon"];

        _outline.Visibility = _editMode && !_showGhost ? Visibility.Visible : Visibility.Collapsed;
        if (_selected)
        {
            _outline.SetResourceReference(Border.BorderBrushProperty, "Acc");
            _outline.BorderThickness = new Thickness(2);
        }
        else
        {
            _outline.BorderBrush = new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF));
            _outline.BorderThickness = new Thickness(1);
        }

        var handlesVisible = _editMode && _selected && !_showGhost ? Visibility.Visible : Visibility.Collapsed;
        foreach (var handle in _handles)
            handle.Visibility = handlesVisible;
        _label.Visibility = _editMode && _selected ? Visibility.Visible : Visibility.Collapsed;
        _scalePills.Visibility = _selected && !_showGhost ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCoords()
    {
        if (_hwnd == 0 || !_editMode)
            return;
        var (x, y) = BodyOrigin;
        var (w, h) = BodySize;
        var monitor = MonitorOf(new PixelRect(x, y, w, h));
        var screenPercent = (int)Math.Round(Core.Calc.InitialOverlayScale.For(monitor.Bounds.Height, monitor.DpiScale) * 100);
        if (screenPercent != _pillsScreenPercent)
            BuildScalePills(screenPercent);
        var dipX = (int)Math.Round((x - monitor.WorkArea.X) / monitor.DpiScale);
        var dipY = (int)Math.Round((y - monitor.WorkArea.Y) / monitor.DpiScale);
        // O tamanho lógico é o da escala em que a janela desenha, e não o da tela: no arrasto a janela fica na escala de
        // onde saiu até soltar (L.40), e medido pela tela o tamanho mudaria no meio e voltaria ao soltar.
        var dpi = DpiScale;
        _coords.Text = Loc.Instance.Format("Edit.Coords", dipX, dipY, (int)Math.Round(w / dpi),
            (int)Math.Round(h / dpi), (int)Math.Round(OverlayScale * 100));
    }

    // ---- Montagem visual ----

    private void BuildGhost()
    {
        var border = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF)),
            StrokeThickness = 2,
            StrokeDashArray = [4, 3],
            RadiusX = 8,
            RadiusY = 8,
            Fill = new SolidColorBrush(Color.FromArgb(0x59, 13, 15, 19)),
        };
        var title = new TextBlock
        {
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding($"[Overlay.{OverlayId}]")
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        _ghostHint.Foreground = new SolidColorBrush(Color.FromRgb(0xD5, 0xD9, 0xDF));
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(title);
        texts.Children.Add(_ghostHint);
        _ghost.Children.Add(border);
        _ghost.Children.Add(texts);
        _ghost.Width = _ghostSizeDip.Width;
        _ghost.Height = _ghostSizeDip.Height;
        _ghost.Background = Brushes.Transparent;
    }

    private void BuildEditChrome()
    {
        _outline.Margin = new Thickness(-5);

        var corners = new[]
        {
            (HorizontalAlignment.Left, VerticalAlignment.Top, Cursors.SizeNWSE),
            (HorizontalAlignment.Right, VerticalAlignment.Top, Cursors.SizeNESW),
            (HorizontalAlignment.Left, VerticalAlignment.Bottom, Cursors.SizeNESW),
            (HorizontalAlignment.Right, VerticalAlignment.Bottom, Cursors.SizeNWSE),
        };
        for (var i = 0; i < 4; i++)
        {
            var (h, v, cursor) = corners[i];
            var handle = new Rectangle
            {
                Width = 10,
                Height = 10,
                Fill = Brushes.White,
                StrokeThickness = 2,
                HorizontalAlignment = h,
                VerticalAlignment = v,
                Margin = new Thickness(-7),
                Cursor = cursor,
                Tag = i,
            };
            handle.SetResourceReference(Shape.StrokeProperty, "Acc");
            handle.MouseLeftButtonDown += OnHandleMouseDown;
            _handles[i] = handle;
        }

        _label.VerticalAlignment = VerticalAlignment.Top;
        _label.HorizontalAlignment = HorizontalAlignment.Left;
        _label.Margin = new Thickness(0, -28, 0, 0);
        var name = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold };
        name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding($"[Overlay.{OverlayId}]")
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        name.SetResourceReference(TextBlock.ForegroundProperty, "AccOn");
        var nameChip = Chip(name);
        nameChip.SetResourceReference(Border.BackgroundProperty, "Acc");
        _coords.SetResourceReference(TextBlock.FontFamilyProperty, "FontMono");
        _coords.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
        var coordsChip = Chip(_coords);
        coordsChip.Background = new SolidColorBrush(Color.FromArgb(0xD9, 13, 15, 19));

        var defaultText = new TextBlock { FontSize = 12, Foreground = _coords.Foreground };
        defaultText.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("[Edit.Default]")
        { Source = Loc.Instance, Mode = System.Windows.Data.BindingMode.OneWay });
        _defaultPill = Chip(defaultText);
        _defaultPill.Background = new SolidColorBrush(Color.FromArgb(0xD9, 13, 15, 19));
        _defaultPill.Cursor = Cursors.Hand;
        _defaultPill.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            DefaultRequested?.Invoke(this);
        };
        BuildScalePills(100);

        _label.Children.Add(nameChip);
        _label.Children.Add(coordsChip);
        _label.Children.Add(_scalePills);
    }

    /// <summary>
    /// As pílulas de escala da etiqueta (D3 da L.34, decisão do Guilherme de 2026-11-27): "Tela · 70%", a escala da tela
    /// onde o overlay está, e depois 85, 100 e 115 % sem repetir a da tela (<see cref="Core.Calc.InitialOverlayScale.Pills"/>),
    /// e o "Padrão" no fim. Refeitas só quando a escala da tela muda (o overlay foi para outra tela), não a cada movimento.
    /// </summary>
    private void BuildScalePills(int screenPercent)
    {
        _pillsScreenPercent = screenPercent;
        _scalePills.Children.Clear();
        var pills = Core.Calc.InitialOverlayScale.Pills(screenPercent);
        for (var i = 0; i < pills.Count; i++)
        {
            var pct = pills[i];
            var text = new TextBlock { FontSize = 12, Foreground = _coords.Foreground };
            if (i == 0)
                text.Text = Loc.Instance.Format("Scale.ScreenPill", pct);
            else
                text.Text = pct + "%";
            var pill = Chip(text);
            pill.Background = new SolidColorBrush(Color.FromArgb(0xD9, 13, 15, 19));
            pill.Cursor = Cursors.Hand;
            pill.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                PlacementChanging?.Invoke(this);
                SetScale(pct / 100.0);
                UpdateLayout();
                PlacementChanged?.Invoke(this);
            };
            _scalePills.Children.Add(pill);
        }
        _scalePills.Children.Add(_defaultPill!);
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // O Loc avisa duas vezes por troca ("Item[]" e "Culture"): os textos, uma vez.
        if (e.PropertyName != "Item[]")
            return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnLanguageChanged(sender, e));
            return;
        }
        if (_pillsScreenPercent != 0)
            BuildScalePills(_pillsScreenPercent);
    }

    private static Border Chip(UIElement child) => new()
    {
        Child = child,
        Padding = new Thickness(8, 2, 8, 2),
        Margin = new Thickness(0, 0, 6, 0),
        CornerRadius = new CornerRadius(4),
    };

    /// <summary>As mesmas teclas do fundo do modo edição (<see cref="EditModeWindow"/>), quando o overlay tem o foco.</summary>
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (!_editMode)
            return;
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

    // ---- Arrastar e redimensionar (só no modo edição) ----

    private sealed record DragState(bool IsResize, int Handle, NativeMethods.POINT StartCursor, int StartX, int StartY,
        int AnchorX, int AnchorY, int StartWidth, double StartScale);

    private void OnBodyMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_editMode || e.Handled)
            return;
        SelectRequested?.Invoke(this);
        if (_showGhost && e.ClickCount == 2)
        {
            if (_canEnable)
                EnableRequested?.Invoke(this);
            e.Handled = true;
            return;
        }
        var cursor = ScreenPoint(e);
        var (x, y) = BodyOrigin;
        PlacementChanging?.Invoke(this);
        _drag = new DragState(false, -1, cursor, x, y, 0, 0, 0, OverlayScale);
        _frame.CaptureMouse();
        e.Handled = true;
    }

    private void OnHandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_editMode || sender is not Rectangle { Tag: int handle })
            return;
        var cursor = ScreenPoint(e);
        var (x, y) = BodyOrigin;
        var (w, h) = BodySize;
        var anchorX = handle is 0 or 2 ? x + w : x; // canto oposto fica parado
        var anchorY = handle is 0 or 1 ? y + h : y;
        PlacementChanging?.Invoke(this);
        _drag = new DragState(true, handle, cursor, x, y, anchorX, anchorY, Math.Max(w, 1), OverlayScale);
        _frame.CaptureMouse();
        e.Handled = true;
    }

    /// <summary>Onde o clique aconteceu, em pixels físicos (o cursor já pode ter andado quando o evento chega).</summary>
    private NativeMethods.POINT ScreenPoint(MouseEventArgs e)
    {
        var p = _frame.PointToScreen(e.GetPosition(_frame));
        return new NativeMethods.POINT { X = (int)Math.Round(p.X), Y = (int)Math.Round(p.Y) };
    }

    private void OnMouseMoveDrag(object sender, MouseEventArgs e)
    {
        if (_drag is not { } d || !_frame.IsMouseCaptured)
            return;
        GetCursorPos(out var cursor);

        if (!d.IsResize)
        {
            var x = d.StartX + cursor.X - d.StartCursor.X;
            var y = d.StartY + cursor.Y - d.StartCursor.Y;
            if ((GetAsyncKeyState(VK_MENU) & 0x8000) == 0)
            {
                var (bw, bh) = BodySize;
                if (SnapProvider is { } snap)
                {
                    var result = snap(this, new PixelRect(x, y, bw, bh));
                    x = result.X;
                    y = result.Y;
                }
                else
                {
                    var monitor = Monitors.FromPoint(cursor.X, cursor.Y);
                    x = PlacementMath.Snap(x, monitor.WorkArea.X, monitor.DpiScale, SnapMath.GridDip);
                    y = PlacementMath.Snap(y, monitor.WorkArea.Y, monitor.DpiScale, SnapMath.GridDip);
                }
            }
            MoveBodyTo(x, y);
            return;
        }

        var newWidth = Math.Max(Math.Abs(cursor.X - d.AnchorX), 40);
        var scale = d.StartScale * newWidth / d.StartWidth;
        if (Math.Abs(Math.Round(scale / 0.05) * 0.05 - OverlayScale) < 0.001)
            return;
        SetScale(scale);
        UpdateLayout();
        var (w, h) = BodySize;
        var bodyX = d.Handle is 0 or 2 ? d.AnchorX - w : d.AnchorX;
        var bodyY = d.Handle is 0 or 1 ? d.AnchorY - h : d.AnchorY;
        MoveBodyTo(bodyX, bodyY);
    }

    private void OnMouseUpDrag(object sender, MouseButtonEventArgs e)
    {
        if (_drag is null)
            return;
        OnMouseMoveDrag(sender, e); // o último movimento pode chegar depois do soltar: aplica a posição final
        if (_drag is { } d)
        {
            var (ax, ay) = DragAnchor(d);
            EndDrag(ax, ay);
        }
    }

    /// <summary>O ponto que fica parado se a escala trocar ao soltar: o cursor; nas alças, o canto oposto.</summary>
    private static (int X, int Y) DragAnchor(DragState d)
    {
        if (d.IsResize)
            return (d.AnchorX, d.AnchorY);
        GetCursorPos(out var cursor);
        return (cursor.X, cursor.Y);
    }

    /// <summary>
    /// O mouse foi tomado no meio do arrasto (outra janela pegou o clique, Alt+Tab): o arrasto acaba onde está, sem
    /// deixar a escala presa na de onde ele saiu.
    /// </summary>
    private void OnLostCaptureDrag(object sender, MouseEventArgs e)
    {
        if (_drag is not { } d || _hwnd == 0)
            return;
        var (ax, ay) = DragAnchor(d);
        EndDrag(ax, ay);
    }

    /// <param name="anchorX">O ponto que fica parado se a escala trocar ao soltar (o cursor; nas alças, o canto oposto).</param>
    /// <param name="anchorY">O mesmo, na vertical.</param>
    private void EndDrag(int anchorX, int anchorY)
    {
        _drag = null;
        if (_frame.IsMouseCaptured)
            _frame.ReleaseMouseCapture();
        ApplyDeferredScale(anchorX, anchorY);
        PlacementChanged?.Invoke(this);
    }

    /// <summary>
    /// No arrasto do modo edição (mover ou as alças), a troca de escala do Windows fica para o soltar (L.40; decisão 5 da
    /// auditoria de 2026-11-27). Com a tela escalada à esquerda ou acima de uma a 100 %, trocar no meio piscava: a janela
    /// crescia (ou encolhia) a partir do canto de cima à esquerda, em direção à divisa, a maior parte dela voltava para a
    /// outra tela, e o Windows trocava a escala de novo no movimento seguinte. Marcar o aviso como tratado deixa o WPF na
    /// escala de antes (HwndSource.OnDpiChanged), com o tamanho e a margem coerentes com <see cref="DpiScale"/>, e o
    /// <see cref="ApplyDeferredScale"/> põe a escala certa ao soltar. Fora do arrasto, o WPF trata como sempre.
    /// </summary>
    private void OnHwndDpiChanged(object sender, HwndDpiChangedEventArgs e)
    {
        // Um aviso com a escala que a janela já tem não muda nada (o WPF nem costuma passá-lo adiante: só quando a dele
        // é outra); tratado aqui, ele não marca troca pendente.
        if (Math.Abs(e.NewDpi.DpiScaleX - DpiScale) < 0.001)
        {
            e.Handled = true;
            return;
        }
        if (_drag is null)
            return;
        e.Handled = true;
        _scaleDeferred = true;
    }

    /// <summary>
    /// Ao soltar, se o Windows trocou a escala no meio do arrasto ou vê a janela noutra escala que a do WPF
    /// (<see cref="PlacementMath.ScaleAfterDrag"/>): se a tela do corpo (a maior parte dele) tem outra escala que a da
    /// janela, aplica a escala dela, uma vez. Um clique só para selecionar não mexe na escala. Com a janela escondida, a
    /// troca pendente fica para o soltar seguinte (a segunda condição também a pega, porque o Windows e o WPF continuam
    /// discordando). O corpo muda de tamanho em volta do ponto parado, dentro da área útil, num lugar em que o Windows não troca a escala
    /// de volta (<see cref="PlacementMath.AfterScaleChange"/>). O WPF só refaz a escala no WM_DPICHANGED, e o Windows já o
    /// mandou no meio do arrasto: a janela manda o aviso a si mesma, com o dpi da tela e o retângulo da conta, e o WPF faz
    /// o mesmo que faria com o do Windows. Uma lista de telas por soltar; nada por quadro.
    /// </summary>
    private void ApplyDeferredScale(int anchorX, int anchorY)
    {
        if (_hwnd == 0 || !IsVisible)
            return;
        var body = BodyRect;
        var now = DpiScale;
        IReadOnlyList<MonitorInfo> monitors = [];
        MonitorInfo? target = null;
        var scale = PlacementMath.ScaleAfterDrag(_scaleDeferred, GetDpiForWindow(_hwnd), now, () =>
        {
            monitors = Monitors.All();
            target = PlacementMath.MonitorOfBody(body, monitors);
            return target?.DpiScale;
        });
        _scaleDeferred = false;
        if (scale is null || target is null)
            return;
        GetWindowRect(_hwnd, out var r);
        var window = new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        var (newBody, newWindow) = PlacementMath.AfterScaleChange(body, window, anchorX, anchorY, scale.Value / now,
            target, monitors);
        var dpi = (int)Math.Round(scale.Value * 96);
        var suggested = new RECT { Left = newWindow.X, Top = newWindow.Y, Right = newWindow.Right, Bottom = newWindow.Bottom };
        // O retorno não serve para nada: o WPF devolve 0 quando trata a mensagem (HwndTarget, "Handled"), o mesmo que
        // devolveria se não tratasse; quem diz se a escala trocou é o DpiScale depois.
        SendMessage(_hwnd, WM_DPICHANGED, (dpi << 16) | dpi, ref suggested);
        UpdateLayout();
        MoveBodyTo(newBody.X, newBody.Y);
    }
}
