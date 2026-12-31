using System.Globalization;
using System.Windows.Input;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.App.Services;

/// <summary>
/// Liga os atalhos do perfil ativo às ações do app (docs/01 §Atalhos globais). Refaz tudo quando o perfil ou um
/// atalho muda, e fica suspenso enquanto o usuário regrava uma tecla (senão o próprio atalho seria disparado).
/// </summary>
public sealed class HotkeyBinder : IHotkeyRecorder, IDisposable
{
    private readonly HotkeyService _service;
    private readonly Func<HotkeySettings> _hotkeys;
    private readonly Dictionary<string, Action> _actions;
    private readonly HashSet<string> _failed = new();
    private bool _suspended;

    public HotkeyBinder(HotkeyService service, Func<HotkeySettings> hotkeys, Dictionary<string, Action> actions)
    {
        _service = service;
        _hotkeys = hotkeys;
        _actions = actions;
        Bind();
    }

    /// <summary>Ações cujo atalho outro programa já usa (docs/11 §Atalhos).</summary>
    public IReadOnlySet<string> Failed => _failed;

    public event EventHandler? Changed;

    public void Bind()
    {
        _service.Clear();
        _failed.Clear();
        if (!_suspended)
        {
            var settings = _hotkeys();
            foreach (var action in HotkeyActions.All)
            {
                var hotkey = settings.Get(action);
                if (!hotkey.IsValid || !_actions.TryGetValue(action, out var run) || ToWpf(hotkey) is not { } wpf)
                    continue;
                if (!_service.Register(wpf.Modifiers, wpf.Key, run))
                    _failed.Add(action);
            }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Suspend()
    {
        _suspended = true;
        Bind();
    }

    public void Resume()
    {
        _suspended = false;
        Bind();
    }

    public void Dispose() => _service.Clear();

    public static (ModifierKeys Modifiers, Key Key)? ToWpf(Hotkey hotkey)
    {
        var name = hotkey.Key;
        Key key;
        if (name.Length == 1 && char.IsDigit(name[0]))
            key = Key.D0 + (name[0] - '0');
        else if (!Enum.TryParse(name, ignoreCase: true, out key))
            return null;
        var mods = ModifierKeys.None;
        if (hotkey.Ctrl) mods |= ModifierKeys.Control;
        if (hotkey.Shift) mods |= ModifierKeys.Shift;
        if (hotkey.Alt) mods |= ModifierKeys.Alt;
        return (mods, key);
    }

    /// <summary>Tecla apertada → atalho; nulo para teclas que sozinhas não servem (Ctrl, Shift, Alt, Win).</summary>
    public static Hotkey? FromWpf(ModifierKeys modifiers, Key key)
    {
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin or Key.System or Key.None)
            return null;
        var name = key is >= Key.D0 and <= Key.D9
            ? ((int)(key - Key.D0)).ToString(CultureInfo.InvariantCulture)
            : key.ToString();
        return new Hotkey(modifiers.HasFlag(ModifierKeys.Control), modifiers.HasFlag(ModifierKeys.Shift),
            modifiers.HasFlag(ModifierKeys.Alt), name);
    }
}
