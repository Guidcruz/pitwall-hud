using System.Runtime.InteropServices;
using static PitWall.Overlays.Native.NativeMethods;

namespace PitWall.Overlays.Native;

/// <summary>Retângulo em pixels físicos.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <param name="Device">Ex.: \\.\DISPLAY1 (o Windows renumera; não serve para reconhecer o monitor sozinho).</param>
/// <param name="DpiScale">1,0 = 96 dpi (100%); 1,5 = 150%.</param>
/// <param name="Id">Caminho do dispositivo (modelo + saída de vídeo), estável entre reinícios; nulo se não der para ler.</param>
public sealed record MonitorInfo(string Device, PixelRect Bounds, PixelRect WorkArea, double DpiScale, bool IsPrimary,
    string? Id = null);

/// <summary>Monitores conectados, com área útil e escala (o app declara PerMonitorV2, docs/11).</summary>
public static class Monitors
{
    private static readonly object IdsLock = new();
    private static IReadOnlyDictionary<string, string>? _ids;
    private static long _idsReadAt;

    public static IReadOnlyList<MonitorInfo> All()
    {
        var list = new List<MonitorInfo>();
        MonitorEnumProc callback = (nint hMonitor, nint _, ref RECT _, nint _) =>
        {
            if (Describe(hMonitor) is { } info)
                list.Add(info);
            return true;
        };
        EnumDisplayMonitors(0, 0, callback, 0);
        GC.KeepAlive(callback);
        return list;
    }

    /// <summary>Identificadores por nome, relidos no máximo a cada 2 s (a consulta é chamada a cada movimento no modo edição).</summary>
    private static IReadOnlyDictionary<string, string> Ids()
    {
        lock (IdsLock)
        {
            var now = Environment.TickCount64;
            if (_ids is null || now - _idsReadAt > 2000)
            {
                _ids = DisplayConfig.MonitorPathsByDevice();
                _idsReadAt = now;
            }
            return _ids;
        }
    }

    /// <summary>Uma linha por monitor, para o log e o diagnóstico.</summary>
    public static string Describe(IReadOnlyList<MonitorInfo> monitors) => string.Join("; ", monitors.Select(m =>
        $"{m.Device} {m.Bounds.Width}x{m.Bounds.Height} em ({m.Bounds.X},{m.Bounds.Y}) {m.DpiScale * 100:0}%{(m.IsPrimary ? " principal" : "")} id={m.Id ?? "?"}"));

    public static MonitorInfo Primary() =>
        All().FirstOrDefault(m => m.IsPrimary) ?? All().First();

    public static MonitorInfo FromPoint(int x, int y) =>
        Describe(MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST)) ?? Primary();

    public static MonitorInfo FromWindow(nint hwnd) =>
        Describe(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST)) ?? Primary();

    private static MonitorInfo? Describe(nint hMonitor)
    {
        var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>(), szDevice = "" };
        if (!GetMonitorInfo(hMonitor, ref info))
            return null;
        var scale = GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 ? dpiX / 96.0 : 1.0;
        return new MonitorInfo(
            info.szDevice,
            ToRect(info.rcMonitor),
            ToRect(info.rcWork),
            scale,
            (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
            Ids().TryGetValue(info.szDevice, out var id) ? id : null);
    }

    private static PixelRect ToRect(RECT r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
}
