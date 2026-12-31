using PitWall.Settings;

namespace PitWall.App.Services;

public enum HotkeyInputKind
{
    /// <summary>Só Ctrl/Shift/Alt até agora: espera a tecla.</summary>
    Wait,

    /// <summary>Esc: para de gravar, sem mudar o atalho.</summary>
    Cancel,

    /// <summary>Uma tecla sem Ctrl nem Alt: atalho global precisa de um dos dois.</summary>
    NeedModifier,

    /// <summary>Grava <see cref="HotkeyInput.Hotkey"/> (Backspace/Delete = sem atalho).</summary>
    Set,
}

/// <summary>
/// O que fazer com uma tecla apertada enquanto um atalho é regravado (docs/11 §Atalhos): Esc cancela, Backspace/Delete
/// deixa sem atalho, Ctrl ou Alt + tecla grava.
/// </summary>
public readonly record struct HotkeyInput(HotkeyInputKind Kind, Hotkey Hotkey)
{
    public static HotkeyInput Interpret(Hotkey? pressed, bool escape, bool clear)
    {
        if (escape)
            return new(HotkeyInputKind.Cancel, Hotkey.None);
        if (clear)
            return new(HotkeyInputKind.Set, Hotkey.None);
        if (pressed is not { } key)
            return new(HotkeyInputKind.Wait, Hotkey.None);
        return key.IsValid ? new(HotkeyInputKind.Set, key) : new(HotkeyInputKind.NeedModifier, Hotkey.None);
    }
}
