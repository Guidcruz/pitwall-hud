using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PitWall.Settings;

namespace PitWall.UI.Theme;

/// <summary>Barra de título do Windows no tema do app (escura no tema escuro; Windows 10 20H1+ e 11).</summary>
public static class TitleBar
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    /// <summary>Aplica agora e acompanha as trocas de tema enquanto a janela existir.</summary>
    public static void Follow(Window window)
    {
        void Apply() => SetDark(window, ThemeManager.Theme == AppTheme.Dark);
        EventHandler onChanged = (_, _) => Apply();
        window.SourceInitialized += (_, _) => Apply();
        ThemeManager.Changed += onChanged;
        window.Closed += (_, _) => ThemeManager.Changed -= onChanged;
    }

    private static void SetDark(Window window, bool dark)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0)
            return;
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
