using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Base das telas de configurar um overlay (docs/03 §9, redesenho de 2026-11-18, L.22): a barra do overlay (o nome num
/// seletor que troca de overlay, a chave Ligado/Desligado, "N opções alteradas · padrão do pacote X"
/// e "Restaurar padrão ▾"), o trilho de seções com o resumo de cada uma, uma seção aberta por vez e a prévia ao vivo à
/// direita, com o overlay de verdade lendo uma corrida de exemplo. "Quando aparece" (o "Mostrar em" e o atalho) e o
/// começo da "Aparência" (opacidade e escala) são iguais nos 9 e ficam aqui. Toda mudança vai direto para o perfil ativo.
/// Desde a L.24: o "alterada" de cada linha (<see cref="Changes"/> e as <see cref="IChangeLine"/>, pelo
/// <see cref="OptionChanges.Summary"/>), a Sessão da prévia (<see cref="PreviewSessions"/>), o desenho apagado numa sessão
/// desmarcada, a sequência do Radar (<see cref="Sequence"/>) e o "Caber · N%" do Standings (<see cref="SizeChoices"/>).
/// </summary>
public abstract partial class OverlayConfigViewModel : ObservableObject, IHotkeyRecording
{
    private static readonly int[] OpacityValues = [60, 75, 85, 100];

    protected OverlayConfigViewModel(string id, SettingsService settings, OverlayManager overlays, Action back,
        PreviewScene scene)
    {
        Id = id;
        Settings = settings;
        Overlays = overlays;
        _back = back;
        Preview = new PreviewSource(scene);
        _baseScene = scene;
        PreviewSessions =
        [
            new ScenarioOption(nameof(SessionKind.Practice), SelectPreviewSession),
            new ScenarioOption(nameof(SessionKind.Qualify), SelectPreviewSession),
            new ScenarioOption(nameof(SessionKind.Race), SelectPreviewSession),
        ];
        SizeChoices =
        [
            new ScenarioOption(FitKey, SelectSize),
            new ScenarioOption(RealKey, SelectSize),
        ];
        SizeChoices[0].IsSelected = true;

        OwnOpacity = new ChoiceGroup<int>(OpacityValues.Select(v => (v, v + "%")), () => OwnOpacityValue,
            v => UpdateConfig(c => c with { OpacityOverride = v / 100.0 }), t => t);
        ScreenScale = () => Overlays.ScreenScaleFor(Id);
        Scale = ScaleGroup(100);
        ShowIn = new ShowInMarks(() => Config.ShowIn, v => UpdateConfig(c => c with { ShowIn = v }));
        OverlayChoices = OverlayIds.All.Select(o => new OverlayChoice(o, SwitchTo)).ToList();
        EnableOverlay = overlays.SetEnabled;

        settings.Changed += (_, _) => RefreshAll();
        Loc.Instance.PropertyChanged += (_, _) => RefreshAll();
    }

    private readonly Action _back;
    private readonly List<OptionEntry> _helpEntries = new();
    private OptionEntry? _openHelp;
    private bool _syncingActive;

    /// <summary>A tela está aberta: fechada, ela não refaz nada a cada mudança (refaz tudo ao abrir).</summary>
    private bool _active;
    private ConfigSection? _current;

    public string Id { get; }
    protected SettingsService Settings { get; }
    protected OverlayManager Overlays { get; }
    public PreviewSource Preview { get; }

    public ChoiceGroup<int> OwnOpacity { get; }

    /// <summary>
    /// A Escala da Aparência (D3 da L.34, decisão do Guilherme de 2026-11-27): "Tela · 70%", a escala da tela do overlay,
    /// e depois 85, 100 e 115 % sem repetir a da tela (<see cref="InitialOverlayScale.Pills"/>). Refeita quando a escala da
    /// tela muda (o overlay foi para outra tela).
    /// </summary>
    public ChoiceGroup<int> Scale { get; private set; }

    /// <summary>A escala da tela do overlay (a de um perfil novo nela); os testes trocam por um valor fixo.</summary>
    public Func<double> ScreenScale { get; set; }

    private int _scaleScreenPercent;

    private ChoiceGroup<int> ScaleGroup(int screenPercent)
    {
        _scaleScreenPercent = screenPercent;
        var pills = InitialOverlayScale.Pills(screenPercent);
        // A primeira pílula leva a chave do .resx com o valor ("Scale.ScreenPill:70"), traduzida a cada Sync (o idioma pode
        // mudar com a tela aberta); as outras, o texto ("85%").
        return new ChoiceGroup<int>(pills.Select((v, i) => (v, i == 0 ? ScreenPillKey + v : v + "%")),
            () => (int)Math.Round(Config.Scale * 100), v => UpdateConfig(c => c with { Scale = v / 100.0 }),
            t => t.StartsWith(ScreenPillKey, StringComparison.Ordinal)
                ? Loc.Instance.Format("Scale.ScreenPill", t[ScreenPillKey.Length..])
                : t);
    }

    private const string ScreenPillKey = "Scale.ScreenPill:";

    /// <summary>
    /// A escala da tela é lida de novo ao abrir a tela (<see cref="SetActive"/>) e quando o lugar do overlay muda (a posição
    /// salva) ou ele é ligado ou desligado; não a cada <c>settings.Changed</c> (um clique numa opção) nem a cada troca de
    /// idioma: sem posição salva, a tela dos overlays pode procurar a janela do jogo (docs/11 §Monitores; revisão da L.34).
    /// </summary>
    private bool _screenScaleStale = true;

    private (OverlayPlacement? Placement, bool Enabled)? _screenScaleKey;

    /// <summary>Refaz as pílulas de escala se a escala da tela do overlay mudou.</summary>
    private void SyncScalePills()
    {
        var config = Config;
        (OverlayPlacement? Placement, bool Enabled) key = (config.Placement, config.Enabled);
        if (!_screenScaleStale && _screenScaleKey == key)
            return;
        _screenScaleStale = false;
        _screenScaleKey = key;
        var screenPercent = (int)Math.Round(ScreenScale() * 100);
        if (screenPercent == _scaleScreenPercent)
            return;
        Scale = ScaleGroup(screenPercent);
        OnPropertyChanged(nameof(Scale));
    }

    /// <summary>"Mostrar em": Treino · Quali · Corrida (L.19), o passo 1 de "Quando aparece".</summary>
    public ShowInMarks ShowIn { get; }

    /// <summary>As seções na ordem do trilho: as particulares, "Quando aparece" e "Aparência" (docs/03 §9).</summary>
    public ObservableCollection<ConfigSection> Sections { get; } = new();

    /// <summary>Os 9 overlays do seletor "Trocar de overlay".</summary>
    public IReadOnlyList<OverlayChoice> OverlayChoices { get; }

    /// <summary>Liga ou desliga um overlay (a chave da barra; o <c>OverlayManager</c> grava no perfil e abre a janela).</summary>
    public Action<string, bool> EnableOverlay { get; set; }

    /// <summary>Abre a tela de outro overlay (o seletor da barra); quem cria a tela liga.</summary>
    public Action<string>? OpenOther { get; set; }

    /// <summary>Os atalhos globais, suspensos enquanto o atalho deste overlay é regravado; quem cria a tela liga.</summary>
    public IHotkeyRecorder? HotkeyRecorder { get; set; }

    /// <summary>O passo 2 e a caixa Resultado de "Quando aparece": só no Radar (docs/03 §9).</summary>
    public RadarAppearStep? AppearStep { get; protected init; }

    public bool HasAppearStep => AppearStep is not null;

    public ObservableCollection<ScenarioOption> Scenarios { get; } = new();

    /// <summary>As linhas alteradas, para o XAML das linhas fora de listas: <c>{Binding Changes[standings.mode]}</c> (L.24).</summary>
    public ChangeSet Changes { get; } = new();

    /// <summary>A Sessão da prévia (docs/03 §9, L.24): Treino · Quali · Corrida.</summary>
    public IReadOnlyList<ScenarioOption> PreviewSessions { get; }

    /// <summary>A sessão escolhida na prévia (no começo, a Corrida; sem ela marcada, a Quali; sem as duas, o Treino).</summary>
    public SessionKind PreviewSession { get; private set; } = SessionKind.Race;

    /// <summary>O tamanho da prévia, só no Standings: "Caber · 82%" · "Tamanho real" (docs/03 §9).</summary>
    public IReadOnlyList<ScenarioOption> SizeChoices { get; }

    /// <summary>O seletor de tamanho aparece (a tabela larga do Standings não cabe na prévia em tamanho real).</summary>
    public virtual bool HasSizeChoice => false;

    /// <summary>A sequência da prévia do Radar ("Corrida está marcada → … → O Radar aparece"); nula nos outros.</summary>
    public RadarPreviewSequence? Sequence { get; protected init; }

    public bool HasSequence => Sequence is not null;

    private const string FitKey = "fit";
    private const string RealKey = "real";
    private PreviewScene _baseScene;
    private bool _sessionChosen;
    private readonly List<IChangeLine> _lines = new();

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private string _activeText = "";
    [ObservableProperty] private string _activeName = "";
    [ObservableProperty] private bool _hasOwnOpacity;
    [ObservableProperty] private string _generalOpacity = "";
    [ObservableProperty] private string _hotkey = "";
    [ObservableProperty] private string _hotkeyName = "";
    [ObservableProperty] private bool _isRecordingHotkey;
    [ObservableProperty] private string _hotkeyHint = "";
    [ObservableProperty] private string _previewCaption = "";
    [ObservableProperty] private string _scenarioDescription = "";
    [ObservableProperty] private Brush _previewBackground = Brushes.Transparent;
    [ObservableProperty] private double _previewScale = 1;
    [ObservableProperty] private FrameworkElement? _previewContent;

    /// <summary>A barra: "3 opções alteradas · padrão do pacote **Essencial**" (o negrito entre "**").</summary>
    [ObservableProperty] private string _barStatus = "";
    [ObservableProperty] private int _changedTotal;

    [ObservableProperty] private bool _switcherOpen;
    [ObservableProperty] private bool _restoreMenuOpen;
    [ObservableProperty] private bool _confirmingReset;
    [ObservableProperty] private string _restoreAllText = "";
    [ObservableProperty] private string _restoreSectionText = "";

    /// <summary>A chave da seção aberta ("columns", "when", "look"): o painel mostra só ela.</summary>
    [ObservableProperty] private string _currentKey = "";
    [ObservableProperty] private string _currentTitle = "";
    [ObservableProperty] private string _currentSummary = "";

    /// <summary>A opção com o "?" aberto, dita embaixo da prévia, que fica marcada (docs/03 §9).</summary>
    [ObservableProperty] private string _helpTarget = "";

    /// <summary>A chave dessa opção ("stint", "avg"…), para a prévia marcar a parte dela; nula sem "?" aberto.</summary>
    [ObservableProperty] private string? _helpKey;

    [ObservableProperty] private bool _hasHelpTarget;

    /// <summary>A prévia marca uma coluna (Standings): a faixa no acento, de <see cref="HighlightLeft"/> a largura dada.</summary>
    [ObservableProperty] private bool _hasColumnHighlight;

    /// <summary>Sem a coluna, a prévia inteira ganha a moldura no acento.</summary>
    [ObservableProperty] private bool _hasWholeHighlight;
    [ObservableProperty] private double _highlightLeft;
    [ObservableProperty] private double _highlightWidth;

    /// <summary>A linha embaixo da prévia: a legenda do overlay ("Dados de exemplo · 3 classes · 15 carros") ou a geral.</summary>
    [ObservableProperty] private string _previewLegend = "";

    /// <summary>
    /// O overlay não apareceria na sessão da prévia ("Quando aparece"; no Radar, também o Aparecer): o desenho fica
    /// apagado, com a frase que diz por quê (no Radar, a sequência diz).
    /// </summary>
    [ObservableProperty] private bool _previewDimmed;
    [ObservableProperty] private string _previewHiddenText = "";

    /// <summary>O "Mostrar em" (passo 1) está diferente do padrão: o "alterada" no título do passo.</summary>
    [ObservableProperty] private bool _showInChanged;

    /// <summary>A opacidade própria está ligada (o padrão é a geral): o "alterada" na linha dela.</summary>
    [ObservableProperty] private bool _ownOpacityChanged;

    /// <summary>"Caber": o overlay encolhe para caber (o padrão); "Tamanho real", a prévia rola.</summary>
    [ObservableProperty] private bool _fitPreview = true;

    /// <summary>A porcentagem do "Caber · N%" (<see cref="PitWall.Core.Calc.PreviewFit"/>), medida pela página.</summary>
    [ObservableProperty] private int _fitPercent = 100;

    public ConfigSection? CurrentSection => _current;

    protected OverlayConfig Config => Settings.Profile.Overlay(Id);

    private int OwnOpacityValue => (int)Math.Round((Config.OpacityOverride ?? Settings.Settings.OverlayOpacity) * 100);

    /// <summary>O overlay de verdade para a prévia, lendo <see cref="Preview"/>.</summary>
    protected abstract FrameworkElement CreatePreview();

    /// <summary>Atualiza as opções próprias do overlay a partir do perfil.</summary>
    protected abstract void Refresh();

    /// <summary>
    /// As seções particulares do overlay, na ordem da tela; "Quando aparece" e "Aparência" entram no fim, iguais nos 9.
    /// As chaves são as de <see cref="OptionSections"/>, que conta as alteradas.
    /// </summary>
    protected void SetSections(params (string Key, string TitleKey, Func<string> Summary)[] particular)
    {
        Sections.Clear();
        // Os "?" dos passos de "Quando aparece" entram na regra de um "?" aberto por vez.
        ShowIn.PropertyChanged -= OnStepHelpChanged;
        ShowIn.PropertyChanged += OnStepHelpChanged;
        if (AppearStep is { } step)
        {
            step.PropertyChanged -= OnStepHelpChanged;
            step.PropertyChanged += OnStepHelpChanged;
        }
        foreach (var (key, titleKey, summary) in particular)
            Sections.Add(new ConfigSection(key, titleKey, summary, Select));
        Sections.Add(new ConfigSection(OptionSections.When, "When.Title", WhenSummary, Select));
        Sections.Add(new ConfigSection(OptionSections.Look, "Std.Cfg.TabLook", LookSummary, Select));
    }

    /// <summary>
    /// Registra as linhas com "alterada" (<see cref="IChangeLine"/>; as outras ficam de fora): a cada mudança do perfil, a
    /// marca de cada uma segue o <see cref="OptionChanges.Summary"/> (docs/03 §9, L.24).
    /// </summary>
    protected void Lines(IEnumerable<object> rows)
    {
        foreach (var line in rows.OfType<IChangeLine>())
        {
            if (!_lines.Contains(line))
                _lines.Add(line);
        }
    }

    /// <summary>
    /// Registra os itens com "?": abrir um fecha o outro, e a prévia marca a parte dele (a frase embaixo da prévia diz
    /// qual opção é).
    /// </summary>
    protected T Help<T>(T entries) where T : IEnumerable<OptionEntry>
    {
        foreach (var entry in entries)
        {
            _helpEntries.Add(entry);
            entry.PropertyChanged += OnHelpChanged;
        }
        Lines(entries);
        return entries;
    }

    private void OnHelpChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(OptionEntry.IsHelpOpen) || sender is not OptionEntry entry)
            return;
        if (entry.IsHelpOpen)
        {
            _openHelp = entry;
            CloseHelpsExcept(entry);
        }
        else if (_openHelp == entry)
        {
            _openHelp = null;
        }
        RefreshHelp();
    }

    private void OnStepHelpChanged(object? sender, PropertyChangedEventArgs e)
    {
        var opened = sender switch
        {
            ShowInMarks marks => marks.IsHelpOpen,
            RadarAppearStep step => step.IsHelpOpen,
            _ => false,
        };
        if (e.PropertyName == nameof(ShowInMarks.IsHelpOpen) && opened)
            CloseHelpsExcept(sender!);
    }

    /// <summary>Um "?" aberto por vez: fecha os itens e os passos que não são o que acabou de abrir.</summary>
    private void CloseHelpsExcept(object keep)
    {
        foreach (var other in _helpEntries.Where(o => o != keep && o.IsHelpOpen).ToList())
            other.IsHelpOpen = false;
        if (keep != ShowIn)
            ShowIn.IsHelpOpen = false;
        if (AppearStep is { } step && keep != step)
            step.IsHelpOpen = false;
    }

    /// <summary>
    /// A parte da prévia de uma opção, em px do overlay a 100 % (a prévia aplica a escala por cima): o começo e a largura
    /// de uma coluna. Nulo = a prévia inteira (o overlay não sabe dizer onde fica, ou a coluna não aparece agora).
    /// </summary>
    protected virtual (double Left, double Width)? PreviewSpan(string key) => null;

    /// <summary>A prévia mudou de forma (a ordem das colunas): a parte marcada pelo "?" aberto é medida de novo.</summary>
    protected void PreviewPartsChanged() => RefreshHelp();

    private void RefreshHelp()
    {
        var open = _openHelp;
        HelpKey = open?.Key;
        HelpTarget = open is null ? "" : Loc.Instance.Format("Cfg.HelpTarget", open.Label);
        HasHelpTarget = open is not null;
        var span = open is null ? null : PreviewSpan(open.Key);
        HasColumnHighlight = span is not null;
        HasWholeHighlight = open is not null && span is null;
        HighlightLeft = span?.Left ?? 0;
        HighlightWidth = span?.Width ?? 0;
    }

    /// <summary>Liga ou desliga a atualização da prévia (só com a tela aberta).</summary>
    public void SetActive(bool active)
    {
        _active = active;
        if (active)
        {
            // A Sessão da prévia: a Corrida (como no canvas); sem ela marcada, a Quali; sem as duas, o Treino. Depois, a escolhida.
            if (!_sessionChosen)
                SelectPreviewSession(DefaultSession(Config.ShowIn).ToString(), chosen: false);
            PreviewContent ??= CreatePreview();
            // Ao entrar, a primeira seção (a principal do overlay); depois, a última aberta enquanto o app estiver aberto.
            if (_current is null && Sections.Count > 0)
                Select(Sections[0]);
            // Ao abrir, a escala da tela do overlay é lida de novo (ele pode ter ido para outra tela com a tela fechada).
            _screenScaleStale = true;
            RefreshAll();
        }
        else
        {
            StopRecording();
            SwitcherOpen = false;
            RestoreMenuOpen = false;
        }
        (PreviewContent as IOverlayContent)?.SetActive(active);
    }

    /// <summary>Abre uma seção pela chave ("when" etc.).</summary>
    public void Select(string key)
    {
        if (Sections.FirstOrDefault(s => s.Key == key) is { } section)
            Select(section);
    }

    private void Select(ConfigSection section)
    {
        // A gravação do atalho é de "Quando aparece": em outra seção, as teclas voltam a ser da tela (Tab, Espaço, setas).
        StopRecording();
        _current = section;
        foreach (var s in Sections)
            s.Sync(s == section);
        CurrentKey = section.Key;
        // Fecha o "?" aberto de outra seção: a prévia deixa de marcar o que não está na tela.
        if (_openHelp is { } open)
            open.IsHelpOpen = false;
        RefreshCurrent();
        OnPropertyChanged(nameof(CurrentSection));
    }

    private void RefreshCurrent()
    {
        if (_current is not { } section)
            return;
        CurrentTitle = section.Title;
        CurrentSummary = section.Summary;
        RestoreSectionText = Loc.Instance.Format("Cfg.RestoreSectionNamed", section.Title);
    }

    [RelayCommand]
    private void Back() => _back();

    /// <summary>"Ver regras": as regras automáticas ficam na tela Overlays.</summary>
    [RelayCommand]
    private void SeeRules() => _back();

    /// <summary>
    /// O Esc no menu aberto da barra (o seletor dos 9 ou "Restaurar padrão ▾"; L.25): fecha, como o menu de perfil. O foco
    /// volta ao botão do menu (<see cref="PitWall.UI.Controls.MenuFocus"/>).
    /// </summary>
    [RelayCommand]
    private void CloseMenus()
    {
        SwitcherOpen = false;
        RestoreMenuOpen = false;
    }

    private void SwitchTo(string id)
    {
        SwitcherOpen = false;
        if (id != Id)
            OpenOther?.Invoke(id);
    }

    partial void OnIsActiveChanged(bool value)
    {
        if (!_syncingActive)
            EnableOverlay(Id, value);
    }

    partial void OnRestoreMenuOpenChanged(bool value)
    {
        if (!value)
            ConfirmingReset = false;
    }

    /// <summary>"Restaurar esta seção" (e o item do menu): só as opções da seção aberta voltam ao padrão do pacote.</summary>
    [RelayCommand]
    private void RestoreSection()
    {
        RestoreMenuOpen = false;
        if (_current is not { } section)
            return;
        Settings.UpdateProfile(p => OptionChanges.Restore(p, Id, section.Key));
        Overlays.ApplyProfile();
    }

    [RelayCommand]
    private void AskReset() => ConfirmingReset = true;

    [RelayCommand]
    private void CancelReset() => ConfirmingReset = false;

    /// <summary>
    /// "Restaurar este overlay" (menu "Restaurar padrão ▾", com confirmação): o mesmo de antes da L.22, com a escala na da
    /// tela do overlay, como o "Padrão" do modo edição (D2 da L.34, decisão do Guilherme de 2026-11-27; até ali, 100 %).
    /// </summary>
    [RelayCommand]
    private void ConfirmReset()
    {
        ConfirmingReset = false;
        RestoreMenuOpen = false;
        var screenScale = ScreenScale();
        Settings.UpdateProfile(p =>
        {
            // A configuração própria volta para a do conjunto do perfil (L.16: no Completo, o "tudo ligado").
            var reset = PackDefaults.Reset(p, Id);
            var config = reset.Overlay(Id);
            var defaults = OverlayConfig.Default(Id);
            return reset.With(Id, config with { ShowIn = defaults.ShowIn, Scale = screenScale, OpacityOverride = null });
        });
        Overlays.ApplyProfile();
    }

    [RelayCommand]
    private void UseOwnOpacity() => UpdateConfig(c => c with { OpacityOverride = Settings.Settings.OverlayOpacity });

    [RelayCommand]
    private void UseGeneralOpacity() => UpdateConfig(c => c with { OpacityOverride = null });

    // ----- Atalho (último passo de "Quando aparece") -----

    /// <summary>Clique no atalho: espera a combinação nova (Esc cancela; Backspace deixa sem atalho).</summary>
    [RelayCommand]
    private void RecordHotkey()
    {
        if (IsRecordingHotkey)
        {
            StopRecording();
            return;
        }
        IsRecordingHotkey = true;
        HotkeyHint = Loc.Instance["Hotkeys.PressKeys"];
        HotkeyRecorder?.Suspend();
    }

    /// <summary>Tecla apertada com o atalho em gravação; devolve se ela foi usada (como na tela Overlays).</summary>
    public bool KeyPressed(Hotkey? pressed, bool escape, bool clear)
    {
        if (!IsRecordingHotkey)
            return false;
        var input = HotkeyInput.Interpret(pressed, escape, clear);
        switch (input.Kind)
        {
            case HotkeyInputKind.Cancel:
                StopRecording();
                return true;
            case HotkeyInputKind.NeedModifier:
                HotkeyHint = Loc.Instance["Hotkeys.NeedModifier"];
                return true;
            case HotkeyInputKind.Set:
                // Grava antes de parar: o Resume() registra os atalhos globais lendo o perfil, e precisa ver o novo.
                Settings.UpdateProfile(p => p with { Hotkeys = p.Hotkeys.With(HotkeyActions.Overlay(Id), input.Hotkey) });
                StopRecording();
                return true;
            default:
                return false;
        }
    }

    public void StopRecording()
    {
        if (!IsRecordingHotkey)
            return;
        IsRecordingHotkey = false;
        HotkeyHint = "";
        HotkeyRecorder?.Resume();
    }

    protected void UpdateConfig(Func<OverlayConfig, OverlayConfig> change)
    {
        var profile = Settings.Profile;
        Settings.SaveProfile(profile.With(Id, change(profile.Overlay(Id))));
        Overlays.ApplyProfile();
    }

    /// <summary>Cenários da prévia: (chave, rótulo, cena). Sem cenários, a prévia mostra a corrida de exemplo.</summary>
    protected void SetScenarios(IReadOnlyList<(string Key, string LabelKey, Func<PreviewScene> Scene)> scenarios)
    {
        _scenarioScenes = scenarios.ToDictionary(s => s.Key, s => s.Scene);
        _scenarioLabels = scenarios.ToDictionary(s => s.Key, s => s.LabelKey);
        Scenarios.Clear();
        foreach (var s in scenarios)
            Scenarios.Add(new ScenarioOption(s.Key, SelectScenario) { Label = Loc.Instance[s.LabelKey] });
        if (Scenarios.Count > 0)
            Scenarios[0].IsSelected = true;
    }

    private Dictionary<string, Func<PreviewScene>> _scenarioScenes = new();
    private Dictionary<string, string> _scenarioLabels = new();

    /// <summary>Cenário escolhido na prévia (nulo sem cenários).</summary>
    protected string? CurrentScenario { get; private set; }

    private void SelectScenario(string key)
    {
        foreach (var s in Scenarios)
        {
            if (s.Key != key)
                s.IsSelected = false;
        }
        if (_scenarioScenes.TryGetValue(key, out var scene))
        {
            _baseScene = scene();
            Preview.Scene = SampleRace.InSession(_baseScene, PreviewSession);
        }
        CurrentScenario = key;
        Refresh();
        RefreshPreviewState();
    }

    // ----- Prévia: a Sessão, o que aparece nela e o tamanho (L.24) -----

    /// <summary>A sessão da prévia ao abrir: a Corrida; sem ela marcada, a Quali; sem as duas, o Treino.</summary>
    public static SessionKind DefaultSession(PitWall.Core.Rules.ShowIn marked) =>
        (marked & PitWall.Core.Rules.ShowIn.Race) != 0 ? SessionKind.Race
        : (marked & PitWall.Core.Rules.ShowIn.Qualify) != 0 ? SessionKind.Qualify
        : (marked & PitWall.Core.Rules.ShowIn.Practice) != 0 ? SessionKind.Practice
        : SessionKind.Race;

    private void SelectPreviewSession(string key) => SelectPreviewSession(key, chosen: true);

    /// <summary>Troca a sessão da cena da prévia; o overlay de verdade mostra o que muda nela.</summary>
    private void SelectPreviewSession(string key, bool chosen)
    {
        if (_selectingSession || !Enum.TryParse<SessionKind>(key, out var kind))
            return;
        _selectingSession = true;
        _sessionChosen |= chosen;
        PreviewSession = kind;
        foreach (var s in PreviewSessions)
            s.IsSelected = s.Key == key;
        _selectingSession = false;
        Preview.Scene = SampleRace.InSession(_baseScene, kind);
        OnPropertyChanged(nameof(PreviewSession));
        if (_active && chosen)
        {
            Refresh();
            RefreshPreviewState();
        }
    }

    private bool _selectingSession;

    private void SelectSize(string key)
    {
        foreach (var s in SizeChoices)
        {
            if (s.Key != key)
                s.IsSelected = false;
        }
        FitPreview = key == FitKey;
    }

    /// <summary>
    /// A página mediu a área da prévia e o overlay em tamanho real (com a escala dele): a porcentagem do "Caber"
    /// (<see cref="PitWall.Core.Calc.PreviewFit"/>).
    /// </summary>
    public void SetPreviewFit(double availableWidth, double availableHeight, double contentWidth, double contentHeight)
    {
        FitPercent = PitWall.Core.Calc.PreviewFit.Percent(availableWidth, availableHeight, contentWidth, contentHeight);
        RefreshSizeLabels();
    }

    private void RefreshSizeLabels()
    {
        SizeChoices[0].Label = Loc.Instance.Format("Cfg.PreviewFit", FitPercent);
        SizeChoices[1].Label = Loc.Instance["Cfg.PreviewReal"];
    }

    /// <summary>
    /// Se o overlay aparece na sessão da prévia: pelo "Mostrar em" (<see cref="PitWall.Core.Rules.VisibilityRules.InSession"/>)
    /// e, no Radar, pela sequência (o Aparecer e a Distância na cena).
    /// </summary>
    private void RefreshPreviewState()
    {
        var shows = PitWall.Core.Rules.VisibilityRules.InSession(Config.ShowIn, PreviewSession);
        if (Sequence is { } sequence)
        {
            sequence.Refresh(Preview.Scene.Snapshot, Config.ShowIn);
            shows = sequence.Shows;
            PreviewHiddenText = "";
        }
        else
        {
            PreviewHiddenText = shows ? "" : Loc.Instance["Cfg.PreviewHidden." + PreviewSession];
        }
        PreviewDimmed = !shows;
    }

    // ----- Resumos comuns -----

    // O resumo de cada seção cabe numa linha do trilho (docs/02, componente 14): os 1 ou 2 valores mais importantes.

    /// <summary>"Quando aparece": as sessões em palavras ("Todas as sessões", "Quali e corrida"). O Radar diz o Aparecer.</summary>
    protected virtual string WhenSummary() => SessionsSummary(Config.ShowIn);

    /// <summary>As sessões marcadas, curtas: "Todas as sessões" com as três, senão a frase do cartão ("Treino e quali").</summary>
    public static string SessionsSummary(PitWall.Core.Rules.ShowIn sessions) =>
        (sessions & PitWall.Core.Rules.ShowIn.All) == PitWall.Core.Rules.ShowIn.All ? Loc.Instance["When.Sum.All"] : ShowInMarks.CardSummary(sessions);

    /// <summary>"Aparência": a escala e a opacidade ("100% · opacidade geral", "115% · opacidade 75%").</summary>
    private string LookSummary() => LookSummary(Config.Scale, Config.OpacityOverride);

    public static string LookSummary(double scale, double? ownOpacity)
    {
        var loc = Loc.Instance;
        var opacity = ownOpacity is { } own
            ? loc.Format("Cfg.OpacityOwnShort", Math.Round(own * 100) + "%")
            : loc["Cfg.OpacityGeneralShort"];
        return Math.Round(scale * 100) + "% · " + opacity;
    }

    /// <summary>
    /// A barra do overlay: "3 opções alteradas · padrão do pacote **Essencial**", "Nada alterado · padrão do pacote
    /// **Essencial**" ou, num perfil sem pacote (salvo antes da L.16), "… · **padrão de fábrica**".
    /// </summary>
    public static string BarText(int changed, OverlayPack? pack)
    {
        var loc = Loc.Instance;
        var count = changed switch
        {
            <= 0 => loc["Cfg.BarNothing"],
            1 => loc["Cfg.BarChangedOne"],
            _ => loc.Format("Cfg.BarChanged", changed),
        };
        return pack is { } p ? loc.Format("Cfg.BarPack", count, loc["Onb.Pack." + p]) : loc.Format("Cfg.BarFactory", count);
    }

    /// <summary>O texto do "Restaurar este overlay" no menu: para onde ele volta.</summary>
    public static string RestoreAllFor(OverlayPack? pack) =>
        pack is { } p
            ? Loc.Instance.Format("Cfg.RestoreAllPack", Loc.Instance["Onb.Pack." + p])
            : Loc.Instance["Cfg.RestoreAllFactory"];

    private void RefreshAll()
    {
        // As telas já abertas ficam guardadas; fechadas, não comparam o perfil a cada mudança de outro lugar.
        if (!_active)
            return;
        var loc = Loc.Instance;
        var config = Config;
        var settings = Settings.Settings;
        var profile = Settings.Profile;
        Title = loc["Overlay." + Id];
        _syncingActive = true;
        IsActive = config.Enabled;
        _syncingActive = false;
        ActiveText = loc[config.Enabled ? "Overlays.Enabled" : "Cfg.Off"];
        ActiveName = loc.Format("Hotkeys.ToggleOverlay", Title);
        HasOwnOpacity = config.OpacityOverride is not null;
        GeneralOpacity = Math.Round(settings.OverlayOpacity * 100) + "%";
        Hotkey = profile.Hotkeys.Get(HotkeyActions.Overlay(Id)) is { IsNone: false } hk ? hk.ToString() : loc["Hotkeys.None"];
        HotkeyName = loc.Format("When.HotkeyRecord", Hotkey);
        OwnOpacity.Sync();
        SyncScalePills();
        Scale.Sync();
        ShowIn.Sync();
        foreach (var s in Scenarios)
            s.Label = loc[_scenarioLabels[s.Key]];
        foreach (var s in PreviewSessions)
            s.Label = loc["ShowIn." + s.Key];
        RefreshSizeLabels();

        // O "N alteradas" e o "alterada" de cada linha (docs/03 §9, L.24) antes das opções: a nota das guardadas do Mapa e
        // os cartões leem as marcas.
        var summary = OptionChanges.Summary(profile, Id);
        Changes.Update(summary.Lines);
        ShowInChanged = summary.Lines.Contains($"overlays.{Id}.showIn");
        OwnOpacityChanged = summary.Lines.Contains($"overlays.{Id}.opacityOverride");
        foreach (var choice in OverlayChoices)
        {
            choice.Name = loc["Overlay." + choice.Id];
            choice.IsCurrent = choice.Id == Id;
        }

        var opacity = settings.BackgroundFor(profile, Id);
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity * 255), 13, 15, 19));
        brush.Freeze();
        // Quem desenha o próprio fundo (Radar) fica sem o fundo da caixa, como na pista: senão apareciam duas faixas
        // cinza dos lados da visão de cima.
        PreviewBackground = PreviewContent is IOverlayOwnBackground ? Brushes.Transparent : brush;
        PreviewScale = config.Scale;
        (PreviewContent as IOverlayOwnBackground)?.SetBackground(brush);
        Refresh();
        AppearStep?.Refresh();
        foreach (var line in _lines)
            line.IsChanged = line.Line is { } key && summary.Lines.Contains(key);
        RefreshPreviewState();

        // Depois das opções próprias: os resumos leem o estado que o Refresh acabou de montar.
        var counts = summary.Counts;
        foreach (var section in Sections)
            section.Refresh(counts.TryGetValue(section.Key, out var n) ? n : 0);
        ChangedTotal = counts.Values.Sum();
        BarStatus = BarText(ChangedTotal, profile.Pack);
        RestoreAllText = RestoreAllFor(profile.Pack);
        PreviewLegend = PreviewCaption.Length > 0 ? PreviewCaption : loc["Cfg.PreviewNote"];
        RefreshCurrent();
        // A coluna marcada pode ter mudado de lugar (outra ordem, outra coluna ligada) e o rótulo de idioma.
        RefreshHelp();
    }
}
