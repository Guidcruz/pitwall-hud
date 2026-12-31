namespace PitWall.Settings;

/// <summary>Ações com atalho global (docs/01 §Atalhos globais).</summary>
public static class HotkeyActions
{
    public const string EditMode = "editMode";
    public const string HideAll = "hideAll";
    public const string NextProfile = "nextProfile";
    public const string StandingsMulticlass = "standingsMulticlass";

    public static string Overlay(string overlayId) => "overlay." + overlayId;

    /// <summary>Na ordem da tela de atalhos.</summary>
    public static IReadOnlyList<string> All { get; } =
        [EditMode, HideAll, NextProfile, StandingsMulticlass, .. OverlayIds.All.Select(Overlay)];

    public static Hotkey Default(string action)
    {
        if (action.StartsWith("overlay.", StringComparison.Ordinal))
        {
            var index = OverlayIds.All.ToList().IndexOf(action["overlay.".Length..]);
            return new Hotkey(true, true, false, (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        return action switch
        {
            EditMode => new Hotkey(true, true, false, "E"),
            HideAll => new Hotkey(true, true, false, "H"),
            NextProfile => new Hotkey(true, true, false, "P"),
            StandingsMulticlass => new Hotkey(true, true, false, "M"),
            _ => Hotkey.None,
        };
    }
}

/// <summary>
/// Uma combinação de teclas, sem depender do WPF: "Ctrl+Shift+E", "Alt+F9", "Ctrl+Shift+1". <see cref="Key"/> é o nome
/// da tecla (letra, número, F1–F24…); vazio = sem atalho.
/// </summary>
public readonly record struct Hotkey(bool Ctrl, bool Shift, bool Alt, string Key)
{
    public static Hotkey None { get; } = new(false, false, false, "");

    public bool IsNone => string.IsNullOrEmpty(Key);

    /// <summary>Atalho global precisa de Ctrl ou Alt (só Shift atrapalharia digitar).</summary>
    public bool IsValid => !IsNone && (Ctrl || Alt);

    public override string ToString()
    {
        if (IsNone)
            return "";
        var parts = new List<string>(4);
        if (Ctrl) parts.Add("Ctrl");
        if (Shift) parts.Add("Shift");
        if (Alt) parts.Add("Alt");
        parts.Add(Key);
        return string.Join('+', parts);
    }

    public static Hotkey Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return None;
        bool ctrl = false, shift = false, alt = false;
        var key = "";
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl" or "control": ctrl = true; break;
                case "shift": shift = true; break;
                case "alt": alt = true; break;
                default: key = raw.Length == 1 ? raw.ToUpperInvariant() : raw; break;
            }
        }
        return new Hotkey(ctrl, shift, alt, key);
    }
}

/// <summary>Atalhos do perfil: só os que o usuário mudou ficam gravados; o resto é o padrão.</summary>
public sealed record HotkeySettings
{
    /// <summary>Ação → "Ctrl+Shift+E" (vazio = sem atalho).</summary>
    public Dictionary<string, string> Bindings { get; init; } = new();

    public Hotkey Get(string action) =>
        Bindings.TryGetValue(action, out var text) ? Hotkey.Parse(text) : HotkeyActions.Default(action);

    /// <summary>Troca o atalho de uma ação; se outra ação usava a mesma combinação, ela fica sem atalho.</summary>
    public HotkeySettings With(string action, Hotkey hotkey)
    {
        var bindings = new Dictionary<string, string>(Bindings);
        if (!hotkey.IsNone)
        {
            foreach (var other in HotkeyActions.All)
            {
                if (other != action && Get(other) == hotkey)
                    bindings[other] = "";
            }
        }
        if (hotkey == HotkeyActions.Default(action))
            bindings.Remove(action);
        else
            bindings[action] = hotkey.ToString();
        return this with { Bindings = bindings };
    }
}
