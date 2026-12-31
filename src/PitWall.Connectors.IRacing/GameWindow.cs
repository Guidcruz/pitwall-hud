using System.Diagnostics;
using System.Runtime.InteropServices;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Core.Abstractions;

namespace PitWall.Connectors.IRacing;

/// <summary>
/// Acha a janela do simulador para a "Tela dos overlays" (L.20, docs/11 §Monitores): a janela principal do processo do
/// jogo, visível e não minimizada, com o retângulo em pixels físicos. Só olha a lista de processos e o retângulo da
/// janela; não lê nem mexe em nada do jogo. Custa alguns milissegundos (a lista de processos): o app chama ao conectar e
/// quando a pessoa pede, nunca a 60 Hz.
/// </summary>
internal static class GameWindow
{
    /// <summary>O processo do simulador (o mesmo que os roteiros de tools/qa conferem antes de abrir o app).</summary>
    internal const string ProcessName = "iRacingSim64DX11";

    /// <summary>
    /// Só para desenvolvimento: com PITWALL_SDK_SUFFIX (ex.: "-sim"), o conector procura a janela com este título mais
    /// o sufixo ("PitWallSimGame-sim"), que o tools/qa/fake-game.ps1 abre na tela escolhida. Assim o "Na tela do jogo"
    /// se testa com o tools/SdkSimulator, sem o jogo.
    /// </summary>
    internal const string SimWindowTitle = "PitWallSimGame";

    public static ScreenRect? Find()
    {
        try
        {
            var hwnd = SdkLayout.NameSuffix.Length > 0 ? FindWindowW(null, SimWindowTitle + SdkLayout.NameSuffix) : MainWindow();
            if (hwnd == 0 || !IsWindowVisible(hwnd) || IsIconic(hwnd) || !GetWindowRect(hwnd, out var r))
                return null;
            var rect = new ScreenRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            return rect.Width > 0 && rect.Height > 0 ? rect : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            // Processo fechando no meio da consulta, ou sem permissão para lê-lo: como se não houvesse janela.
            return null;
        }
    }

    private static nint MainWindow()
    {
        var processes = Process.GetProcessesByName(ProcessName);
        try
        {
            foreach (var process in processes)
            {
                var hwnd = process.MainWindowHandle;
                if (hwnd != 0)
                    return hwnd;
            }
            return 0;
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string? className, string windowName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);
}
