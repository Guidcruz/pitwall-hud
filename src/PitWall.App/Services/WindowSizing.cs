using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using PitWall.Overlays.Native;
using PitWall.Settings;
using Forms = System.Windows.Forms;

namespace PitWall.App.Services;

/// <summary>Configurações › Aparência › Tamanho da janela: aplica o tamanho escolhido, cabendo no monitor.</summary>
public static class WindowSizing
{
    public static void Apply(Window window, WindowSizePreset preset)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !window.IsVisible)
        {
            // Antes de aparecer: a janela abre centrada na tela do mouse (CenterWhenCreated), com o tamanho lógico na
            // escala dela (L.34: com a escala da principal, a 1080p a 150 % recebia 1440×810 lógicos, maior que a tela).
            var mouse = Forms.Control.MousePosition;
            var monitor = Monitors.FromPoint(mouse.X, mouse.Y);
            (window.Width, window.Height) = WindowSizes.FitOnScreen(preset, monitor.WorkArea.Width, monitor.WorkArea.Height,
                monitor.DpiScale, window.MinWidth, window.MinHeight);
            if (handle == IntPtr.Zero)
                CenterWhenCreated(window, () => OnScreen(monitor));
            return;
        }

        if (window.WindowState == WindowState.Maximized)
            window.WindowState = WindowState.Normal;
        // Área livre do monitor onde a janela está, em pixels lógicos.
        var work = Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(window);
        var left = work.Left / dpi.DpiScaleX;
        var top = work.Top / dpi.DpiScaleY;
        var areaWidth = work.Width / dpi.DpiScaleX;
        var areaHeight = work.Height / dpi.DpiScaleY;
        var (w, h) = WindowSizes.Fit(preset, areaWidth, areaHeight, window.MinWidth, window.MinHeight);

        // Mantém o centro onde estava, sem passar da área livre.
        var centerX = window.Left + window.ActualWidth / 2;
        var centerY = window.Top + window.ActualHeight / 2;
        window.Width = w;
        window.Height = h;
        window.Left = Math.Max(left, Math.Min(centerX - w / 2, left + areaWidth - w));
        window.Top = Math.Max(top, Math.Min(centerY - h / 2, top + areaHeight - h));
    }

    /// <summary>
    /// Uma janela de tamanho próprio (a introdução, o painel de diagnóstico) antes de aparecer: o tamanho do XAML, que
    /// encolhe para caber na tela em que ela abre, na escala do Windows dela (L.34; a introdução, 1100×720, vira 1026×672
    /// na 1080p a 150 %). Com dono visível, centrada nele e na tela dele; sem dono (a introdução, ou o painel com a janela
    /// principal escondida), centrada na tela do mouse.
    /// </summary>
    public static void FitBeforeShow(Window window)
    {
        MonitorInfo monitor;
        Func<Target?> target;
        var owner = window.Owner is { } o ? new WindowInteropHelper(o).Handle : IntPtr.Zero;
        if (owner != IntPtr.Zero && window.Owner!.IsVisible)
        {
            monitor = Monitors.FromWindow(owner);
            target = () => OnOwner(owner);
        }
        else
        {
            var mouse = Forms.Control.MousePosition;
            var measured = monitor = Monitors.FromPoint(mouse.X, mouse.Y);
            target = () => OnScreen(measured);
        }
        (window.Width, window.Height) = WindowSizes.FitOnScreen(window.Width, window.Height, monitor.WorkArea.Width,
            monitor.WorkArea.Height, monitor.DpiScale, window.MinWidth, window.MinHeight);
        if (new WindowInteropHelper(window).Handle == IntPtr.Zero)
            CenterWhenCreated(window, target);
    }

    /// <summary>Onde centrar: o ponto (pixels físicos) e a área livre em que a janela tem de caber.</summary>
    private readonly record struct Target(int X, int Y, PixelRect Work);

    private static Target? OnScreen(MonitorInfo monitor)
    {
        var w = monitor.WorkArea;
        return new Target(w.X + w.Width / 2, w.Y + w.Height / 2, w);
    }

    private static Target? OnOwner(nint owner)
    {
        if (!GetWindowRect(owner, out var r))
            return null;
        return new Target((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2, Monitors.FromWindow(owner).WorkArea);
    }

    /// <summary>
    /// A posição da janela é do app, não do WPF (L.34, 1ª rodada do teste a 125 %): o CenterScreen e o CenterOwner centram
    /// com o tamanho da escala em que a janela nasceu, e a janela de 1438×810 lógicos abriu em (2803,462) com 1797×1012
    /// pixels, passando da 1080p a 125 % pela direita e por baixo. A janela fica em Manual (o WPF não refaz a conta ao
    /// mostrar), e no SourceInitialized, depois de o WPF pôr a janela na tela e na escala dela e antes de ela aparecer, o
    /// app a centra no alvo com o tamanho em pixels já na escala da tela (<see cref="WindowSizes.CenteredOrigin"/>). Se
    /// isso a leva para uma tela com outra escala, o tamanho muda, e ela é centrada de novo (duas vezes no máximo).
    /// </summary>
    private static void CenterWhenCreated(Window window, Func<Target?> target)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        void OnSourceInitialized(object? sender, EventArgs e)
        {
            window.SourceInitialized -= OnSourceInitialized;
            Center(new WindowInteropHelper(window).Handle, target);
        }
        window.SourceInitialized += OnSourceInitialized;
    }

    private static void Center(nint handle, Func<Target?> target)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (handle == 0 || target() is not { } t || !GetWindowRect(handle, out var r))
                return;
            var (x, y) = WindowSizes.CenteredOrigin(r.Right - r.Left, r.Bottom - r.Top, t.X, t.Y, t.Work.X, t.Work.Y,
                t.Work.Width, t.Work.Height);
            if (x == r.Left && y == r.Top)
                return;
            SetWindowPos(handle, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private const int WM_ENTERSIZEMOVE = 0x0231;
    private const int WM_EXITSIZEMOVE = 0x0232;

    /// <summary>
    /// A janela levada para uma tela com outra escala (L.34): o WPF guarda o tamanho lógico, e da 2K a 100 % para a 1080p
    /// a 150 % o 1440×810 vira 2160×1215 pixels, maior que a tela. Se ela não cabe na tela nova, refaz o tamanho pelo
    /// <see cref="Apply"/> com o tamanho escolhido, uma vez: com o mouse, depois de soltar (no fim do mover, o
    /// WM_EXITSIZEMOVE; mexer no tamanho no meio do arrasto brigaria com o mouse); sem o mouse (a escala da tela mudou,
    /// Win+Shift+seta), logo depois da troca. Nada por quadro: só na troca de escala.
    /// </summary>
    public static void KeepOnScreenAfterScaleChange(Window window, Func<WindowSizePreset> preset)
    {
        var moving = false;
        var pending = false;
        window.SourceInitialized += (_, _) =>
            HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)?.AddHook(
                (nint hwnd, int msg, nint wParam, nint lParam, ref bool handled) =>
                {
                    if (msg == WM_ENTERSIZEMOVE)
                    {
                        moving = true;
                    }
                    else if (msg == WM_EXITSIZEMOVE)
                    {
                        moving = false;
                        if (pending)
                        {
                            pending = false;
                            window.Dispatcher.BeginInvoke(() => RefitIfOffScreen(window, preset()));
                        }
                    }
                    return 0;
                });
        window.DpiChanged += (_, _) =>
        {
            if (moving)
                pending = true;
            else
                window.Dispatcher.BeginInvoke(() => RefitIfOffScreen(window, preset()));
        };
    }

    private static void RefitIfOffScreen(Window window, WindowSizePreset preset)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !window.IsVisible || window.WindowState != WindowState.Normal)
            return;
        var work = Forms.Screen.FromHandle(handle).WorkingArea;
        if (WindowSizes.FitsOnScreen(window.ActualWidth, window.ActualHeight, work.Width, work.Height,
                VisualTreeHelper.GetDpi(window).DpiScaleX))
            return;
        Apply(window, preset);
    }
}
