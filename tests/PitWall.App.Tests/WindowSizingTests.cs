using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PitWall.App.Services;
using PitWall.Overlays.Native;
using PitWall.Settings;
using Forms = System.Windows.Forms;

namespace PitWall.App.Tests;

/// <summary>
/// <see cref="WindowSizing.FitBeforeShow"/> (L.34): a janela de tamanho próprio sem dono abre centrada na tela que foi
/// medida (a do mouse), com a posição feita pelo app e não pelo CenterScreen do WPF, que centrava com o tamanho da
/// escala errada (1ª rodada do teste a 125 %). As janelas nunca são mostradas: no máximo o HWND é criado escondido
/// (EnsureHandle), e nada aparece na tela. O tamanho e a tela dependem do PC que roda o teste; aqui se confere que o
/// tamanho não cresce e que o canto é o da conta do <see cref="WindowSizes.CenteredOrigin"/>.
/// </summary>
[Collection("Loc")]
public class WindowSizingTests
{
    [Fact]
    public void Window_without_owner_is_positioned_by_the_app()
    {
        // O painel de diagnóstico não tem WindowStartupLocation (Manual) e a introdução tem CenterScreen no XAML: os dois
        // ficam em Manual, e quem centra é o app, no SourceInitialized.
        var (painel, introducao, width, height) = WpfHost.Run(() =>
        {
            var panel = new Window { Width = 1440, Height = 820, MinWidth = 900, MinHeight = 500 };
            WindowSizing.FitBeforeShow(panel);
            var intro = new Window
            {
                Width = 1100,
                Height = 720,
                MinWidth = 900,
                MinHeight = 620,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            WindowSizing.FitBeforeShow(intro);
            return (panel.WindowStartupLocation, intro.WindowStartupLocation, panel.Width, panel.Height);
        });
        painel.Should().Be(WindowStartupLocation.Manual);
        introducao.Should().Be(WindowStartupLocation.Manual);
        width.Should().BeLessThanOrEqualTo(1440);
        height.Should().BeLessThanOrEqualTo(820);
    }

    [Fact]
    public void Window_is_centered_on_the_measured_screen_when_its_handle_is_created()
    {
        // O HWND criado escondido (EnsureHandle dispara o SourceInitialized, como o Show, sem mostrar a janela): o canto
        // fica no centro da área livre da tela do mouse, com o tamanho em pixels que a janela tem.
        // O mouse é lido duas vezes (no FitBeforeShow e aqui): se o cursor trocar de tela entre as duas leituras, o teste
        // pode falhar sem defeito no app. No CI não há quem mexa no mouse; num PC, rode de novo.
        var (rect, work) = WpfHost.Run(() =>
        {
            var window = new Window { Width = 800, Height = 500, MinWidth = 300, MinHeight = 200, ShowInTaskbar = false };
            try
            {
                WindowSizing.FitBeforeShow(window);
                var mouse = Forms.Control.MousePosition;
                var measured = Monitors.FromPoint(mouse.X, mouse.Y).WorkArea;
                var handle = new WindowInteropHelper(window).EnsureHandle();
                GetWindowRect(handle, out var r);
                return (r, measured);
            }
            finally
            {
                window.Close();
            }
        });
        var (x, y) = WindowSizes.CenteredOrigin(rect.Right - rect.Left, rect.Bottom - rect.Top, work.X + work.Width / 2,
            work.Y + work.Height / 2, work.X, work.Y, work.Width, work.Height);
        (rect.Left, rect.Top).Should().Be((x, y), $"centrada na área livre {work}");
    }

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
}
