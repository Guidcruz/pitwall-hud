using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>
/// Cartão de um overlay na grade (docs/03 §1, redesenho de 2026-11-18): sigla, nome, descrição de uma linha e a chave; o
/// "Mostrar em" em frase numa linha inteira; no rodapé o atalho e "Configurar →".
/// </summary>
public sealed partial class OverlayCard : ObservableObject
{
    private readonly Action<string, bool> _setEnabled;
    private bool _syncing;

    public OverlayCard(string id, string shortName, Action<string, bool> setEnabled, Action<string> configure)
    {
        Id = id;
        Short = shortName;
        _setEnabled = setEnabled;
        ConfigureCommand = new RelayCommand(() => configure(id), () => CanConfigure);
    }

    public RelayCommand ConfigureCommand { get; }

    /// <summary>Já tem tela de configuração (as outras chegam aos poucos).</summary>
    [ObservableProperty] private bool _canConfigure;

    partial void OnCanConfigureChanged(bool value) => ConfigureCommand.NotifyCanExecuteChanged();

    public string Id { get; }
    public string Short { get; }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private string _hotkey = "";

    /// <summary>
    /// A frase curta do cartão, numa linha: "Treino, quali e corrida"; no Radar, também o modo ("… · com carro
    /// chegando"; em espanhol "Práctica, qualy y carrera · coche acercándose").
    /// </summary>
    [ObservableProperty] private string _showIn = "";

    /// <summary>A mesma frase na forma longa, na dica ("Práctica, clasificación y carrera · con un coche acercándose").</summary>
    [ObservableProperty] private string _showInTip = "";

    public void Sync(bool enabled)
    {
        _syncing = true;
        Enabled = enabled;
        _syncing = false;
    }

    partial void OnEnabledChanged(bool value)
    {
        if (!_syncing)
            _setEnabled(Id, value);
    }
}

/// <summary>Uma regra automática (docs/03 §1.3).</summary>
public sealed partial class RuleItem : ObservableObject
{
    private readonly Action _save;
    private bool _syncing;

    public RuleItem(string key, bool soon, Action save)
    {
        Key = key;
        IsSoon = soon;
        _save = save;
    }

    public string Key { get; }
    public bool IsSoon { get; }
    public bool CanChange => !IsSoon;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private bool _isOn;

    public void Sync(bool on)
    {
        _syncing = true;
        IsOn = on;
        _syncing = false;
    }

    partial void OnIsOnChanged(bool value)
    {
        if (!_syncing)
            _save();
    }
}

/// <summary>Uma linha de "Atalhos globais": clique na tecla para regravar.</summary>
public sealed partial class HotkeyRow(string action, Action<HotkeyRow> record) : ObservableObject
{
    public string Action { get; } = action;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _keys = "";
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private bool _failed;

    [RelayCommand]
    private void Record() => record(this);
}

/// <summary>
/// Tela Overlays (docs/03 §1, redesenho de 2026-11-18): cabeçalho com a caixa de opacidade, os 9 cartões, a faixa das
/// regras automáticas e o botão "Atalhos globais". Sem a fileira de perfis: o perfil ativo está
/// no seletor da barra de cima (<see cref="ProfileMenuViewModel"/>). Tudo é gravado na hora no perfil ou no
/// settings.json.
/// </summary>
public sealed partial class OverlaysPageViewModel : ObservableObject, IHotkeyRecording
{
    private static readonly (string Id, string Short)[] Definitions =
    [
        (OverlayIds.Standings, "STD"), (OverlayIds.Relative, "REL"), (OverlayIds.Inputs, "INP"),
        (OverlayIds.Fuel, "FUE"), (OverlayIds.Session, "SES"), (OverlayIds.Delta, "DLT"),
        (OverlayIds.Radar, "RAD"), (OverlayIds.Map, "MAP"), (OverlayIds.Sectors, "SEC"),
    ];

    /// <summary>
    /// Os 9 overlays na ordem dos cartões, com a sigla (STD, REL…): a mesma ordem e as mesmas siglas nos cartões dos
    /// pacotes da introdução (docs/03 §7).
    /// </summary>
    public static IReadOnlyList<(string Id, string Short)> Codes { get; } = Array.AsReadOnly(Definitions);

    private static readonly string[] RuleKeys = ["outOfCar", "replay", "gameClosed", "vr"];

    private readonly SettingsService _settings;
    private readonly Action<string, bool> _setEnabled;
    private readonly Action _applyProfile;
    private readonly IHotkeyRecorder _hotkeys;
    private HotkeyRow? _recording;

    [ObservableProperty] private bool _uniformOpacity;
    [ObservableProperty] private int _overlayOpacity;

    /// <summary>"5 de 9 ligados no perfil GT3 Sprint · pacote Essencial".</summary>
    [ObservableProperty] private string _activeCount = "";

    [ObservableProperty] private string _recordingHint = "";

    /// <summary>O botão "Atalhos globais" aberto (a lista das teclas embaixo do botão).</summary>
    [ObservableProperty] private bool _hotkeysOpen;

    /// <summary>"13 atalhos · todos no padrão" ou "13 atalhos · 2 alterados".</summary>
    [ObservableProperty] private string _hotkeysSummary = "";

    /// <param name="setEnabled">Liga ou desliga um overlay (o <c>OverlayManager</c> grava no perfil e abre a janela).</param>
    /// <param name="applyProfile">Reaplica o perfil nos overlays abertos (a opacidade geral mudou).</param>
    public OverlaysPageViewModel(SettingsService settings, Action<string, bool> setEnabled, Action applyProfile,
        IHotkeyRecorder hotkeys)
    {
        _settings = settings;
        _setEnabled = setEnabled;
        _applyProfile = applyProfile;
        _hotkeys = hotkeys;
        Cards = Definitions.Select(d => new OverlayCard(d.Id, d.Short, SetEnabled, id => ConfigureRequested?.Invoke(id))).ToList();
        Rules = RuleKeys.Select(k => new RuleItem(k, soon: k == "vr", SaveRules)).ToList();
        Hotkeys = HotkeyActions.All.Select(a => new HotkeyRow(a, StartRecording)).ToList();

        _uniformOpacity = settings.Settings.UniformOpacity;
        _overlayOpacity = (int)Math.Round(settings.Settings.OverlayOpacity * 100);
        settings.Changed += (_, _) => Refresh();
        hotkeys.Changed += (_, _) => RefreshHotkeys();
        Loc.Instance.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    public IReadOnlyList<OverlayCard> Cards { get; }
    public IReadOnlyList<RuleItem> Rules { get; }
    public IReadOnlyList<HotkeyRow> Hotkeys { get; }

    /// <summary>"Configurar →" de um cartão.</summary>
    public event Action<string>? ConfigureRequested;

    /// <summary>Overlays que já têm tela de configuração.</summary>
    public void SetConfigurable(IReadOnlyCollection<string> ids)
    {
        foreach (var card in Cards)
            card.CanConfigure = ids.Contains(card.Id);
    }

    /// <summary>A linha de atalho esperando a tecla (a tela manda as teclas para <see cref="KeyPressed"/>).</summary>
    public HotkeyRow? Recording => _recording;

    partial void OnUniformOpacityChanged(bool value)
    {
        if (_settings.Settings.UniformOpacity == value)
            return;
        _settings.Update(s => s with { UniformOpacity = value });
        _applyProfile();
    }

    partial void OnOverlayOpacityChanged(int value)
    {
        if (Math.Abs(_settings.Settings.OverlayOpacity - value / 100.0) < 0.001)
            return;
        _settings.Update(s => s with { OverlayOpacity = value / 100.0 });
        _applyProfile();
    }

    partial void OnHotkeysOpenChanged(bool value)
    {
        if (!value)
            StopRecording();
    }

    private void SetEnabled(string id, bool enabled)
    {
        if (_settings.Profile.Overlay(id).Enabled != enabled)
            _setEnabled(id, enabled);
    }

    private void SaveRules()
    {
        var on = Rules.ToDictionary(r => r.Key, r => r.IsOn);
        _settings.UpdateProfile(p => p with
        {
            Rules = p.Rules with
            {
                HideOutOfCar = on["outOfCar"],
                HideInReplay = on["replay"],
                HideWhenGameClosed = on["gameClosed"],
            },
        });
    }

    // ----- Atalhos -----

    private void StartRecording(HotkeyRow row)
    {
        if (_recording is not null)
            _recording.IsRecording = false;
        _recording = row;
        row.IsRecording = true;
        RecordingHint = Loc.Instance["Hotkeys.PressKeys"];
        _hotkeys.Suspend();
        OnPropertyChanged(nameof(Recording));
    }

    /// <summary>
    /// Tecla apertada enquanto uma linha regrava: Esc cancela, Backspace/Delete deixa sem atalho, Ctrl ou Alt + tecla
    /// grava. Devolve se a tecla foi usada.
    /// </summary>
    public bool KeyPressed(Hotkey? pressed, bool escape, bool clear)
    {
        if (_recording is not { } row)
            return false;
        var input = HotkeyInput.Interpret(pressed, escape, clear);
        switch (input.Kind)
        {
            case HotkeyInputKind.Cancel:
                StopRecording();
                return true;
            case HotkeyInputKind.NeedModifier:
                RecordingHint = Loc.Instance["Hotkeys.NeedModifier"];
                return true;
            case HotkeyInputKind.Set:
                // Grava antes de parar: o Resume() registra os atalhos globais lendo o perfil.
                _settings.UpdateProfile(p => p with { Hotkeys = p.Hotkeys.With(row.Action, input.Hotkey) });
                StopRecording();
                return true;
            default:
                return false; // só Ctrl/Shift/Alt até agora: espera a tecla
        }
    }

    public void StopRecording()
    {
        if (_recording is null)
            return;
        _recording.IsRecording = false;
        _recording = null;
        RecordingHint = "";
        _hotkeys.Resume();
        OnPropertyChanged(nameof(Recording));
    }

    // ----- Textos -----

    /// <summary>"5 de 9 ligados no perfil GT3 Sprint · pacote Essencial" (sem o pacote num perfil de antes da L.16).</summary>
    public static string Subtitle(Profile profile, int enabled, int total)
    {
        var loc = Loc.Instance;
        var text = loc.Format("Overlays.ActiveCount", enabled, total, profile.Name);
        return profile.Pack is { } pack ? text + " · " + loc.Format("Overlays.PackName", loc["Onb.Pack." + pack]) : text;
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        var profile = _settings.Profile;

        var settings = _settings.Settings;
        UniformOpacity = settings.UniformOpacity;
        OverlayOpacity = (int)Math.Round(settings.OverlayOpacity * 100);

        foreach (var card in Cards)
        {
            var config = profile.Overlay(card.Id);
            card.Name = loc["Overlay." + card.Id];
            card.Description = loc["Ovl.Desc." + card.Id];
            card.Sync(config.Enabled);
            card.Hotkey = profile.Hotkeys.Get(HotkeyActions.Overlay(card.Id)) is { IsNone: false } hk ? hk.ToString() : "—";
            // O Radar diz também o Aparecer (L.19): "Treino, quali e corrida · com carro chegando".
            // No cartão, a frase curta (cabe numa linha nos três idiomas); na dica, a longa.
            RadarAppear? appear = card.Id == OverlayIds.Radar ? profile.Radar.Appear : null;
            card.ShowIn = Config.ShowInMarks.CardSummary(config.ShowIn, appear);
            card.ShowInTip = appear is { } mode
                ? Config.ShowInMarks.Summary(config.ShowIn, mode)
                : Config.ShowInMarks.Summary(config.ShowIn);
        }
        ActiveCount = Subtitle(profile, Cards.Count(c => c.Enabled), Cards.Count);

        var rules = profile.Rules;
        foreach (var rule in Rules)
        {
            rule.Label = loc["Rule." + rule.Key];
            rule.Sync(rule.Key switch
            {
                "outOfCar" => rules.HideOutOfCar,
                "replay" => rules.HideInReplay,
                "gameClosed" => rules.HideWhenGameClosed,
                _ => rules.UseVrLayout,
            });
        }
        RefreshHotkeys();
    }

    private void RefreshHotkeys()
    {
        var loc = Loc.Instance;
        var keys = _settings.Profile.Hotkeys;
        foreach (var row in Hotkeys)
        {
            row.Label = row.Action.StartsWith("overlay.", StringComparison.Ordinal)
                ? loc.Format("Hotkeys.ToggleOverlay", loc["Overlay." + row.Action["overlay.".Length..]])
                : loc["Hotkeys." + row.Action];
            var hotkey = keys.Get(row.Action);
            row.Keys = hotkey.IsNone ? loc["Hotkeys.None"] : hotkey.ToString();
            row.Failed = _hotkeys.Failed.Contains(row.Action);
        }
        var changed = Hotkeys.Count(r => keys.Get(r.Action) != HotkeyActions.Default(r.Action));
        HotkeysSummary = changed == 0
            ? loc.Format("Overlays.ShortcutsSummary", Hotkeys.Count)
            : loc.Format("Overlays.ShortcutsSummaryChanged", Hotkeys.Count, changed);
    }
}
