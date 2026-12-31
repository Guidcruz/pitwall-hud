using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using static PitWall.Overlays.Native.NativeMethods;

namespace PitWall.Overlays.Hosting;

/// <summary>
/// Atalhos globais (docs/01 §Atalhos) via RegisterHotKey numa janela de mensagens. Funcionam com o jogo em foco.
/// Se outro programa já usa a combinação, o registro falha e fica em <see cref="Failed"/> (docs/11 §Atalhos).
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private readonly ILogger _logger;
    private readonly HwndSource _window;
    private readonly Dictionary<int, Action> _actions = new();
    private readonly List<string> _failed = new();
    private int _nextId = 1;

    public HotkeyService(ILogger logger)
    {
        _logger = logger;
        // Janela só de mensagens (HWND_MESSAGE), invisível.
        _window = new HwndSource(new HwndSourceParameters("PitWallHotkeys") { ParentWindow = -3, Width = 0, Height = 0 });
        _window.AddHook(WndProc);
    }

    public IReadOnlyList<string> Failed => _failed;

    public bool Register(ModifierKeys modifiers, Key key, Action action)
    {
        var mods = MOD_NOREPEAT;
        if (modifiers.HasFlag(ModifierKeys.Control)) mods |= MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift)) mods |= MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Alt)) mods |= MOD_ALT;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        var id = _nextId++;
        var name = $"{modifiers.ToString().Replace(", ", "+")}+{key}";
        if (!RegisterHotKey(_window.Handle, id, mods, vk))
        {
            _failed.Add(name);
            _logger.LogWarning("Atalho {Hotkey} já está em uso por outro programa", name);
            return false;
        }
        _actions[id] = action;
        return true;
    }

    /// <summary>Solta todos os atalhos (para regravar um ou trocar de perfil).</summary>
    public void Clear()
    {
        foreach (var id in _actions.Keys)
            UnregisterHotKey(_window.Handle, id);
        _actions.Clear();
        _failed.Clear();
    }

    public void Dispose()
    {
        Clear();
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar atalho");
            }
        }
        return 0;
    }
}
