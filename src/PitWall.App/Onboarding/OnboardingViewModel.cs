using System.Globalization;
using System.IO;
using System.Security;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using PitWall.App.Pages;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Core.Formatting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using PitWall.UI.Theme;

namespace PitWall.App.Onboarding;

/// <summary>Bolinha numerada da barra de progresso.</summary>
public sealed partial class StepItem(int number) : ObservableObject
{
    public int Number { get; } = number;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private bool _isCurrent;
    [ObservableProperty] private bool _isDone;

    public string Text => IsDone ? "✓" : Number.ToString(CultureInfo.InvariantCulture);

    partial void OnIsDoneChanged(bool value) => OnPropertyChanged(nameof(Text));
}

/// <summary>Cartão de escolha única (idioma, conjunto de overlays).</summary>
public sealed partial class CardOption : ObservableObject
{
    private readonly Action _select;
    private bool _syncing;

    public CardOption(object value, Action select)
    {
        Value = value;
        _select = select;
    }

    public object Value { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";

    /// <summary>No cartão de um pacote: "5 de 9" e as 9 siglas, ligadas ou não.</summary>
    [ObservableProperty] private string _count = "";
    [ObservableProperty] private IReadOnlyList<PackChip> _chips = [];
    [ObservableProperty] private bool _isRecommended;
    [ObservableProperty] private bool _isSelected;

    public void Sync(bool selected)
    {
        _syncing = true;
        IsSelected = selected;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            _select();
    }
}

/// <summary>
/// Uma sigla no cartão de um pacote (docs/03 §7): "STD", ligada no acento ou desligada tracejada; o nome do overlay vai na
/// dica.
/// </summary>
public sealed record PackChip(string Code, string Name, bool IsOn);

/// <summary>Uma linha das prévias do passo "Nome" (Standings e Relative).</summary>
public sealed record PreviewRow(string Position, string Number, string Name, string Gap, bool IsMe);

public sealed record KeyRow(string Keys, string Description);

public sealed record SummaryRow(string Key, string Value);

/// <summary>
/// Introdução da primeira abertura (docs/03 §7, mockup Onboarding.dc.html), 6 passos: boas-vindas e idioma, nome
/// (só nas prévias) e formato, jogo, conjunto de overlays, preferências e "Bora pra pista". Idioma, nome e
/// preferências valem na hora; o conjunto de overlays é aplicado ao concluir. Pode ser revista pela Ajuda: aí o
/// conjunto só muda se a pessoa escolher um.
/// </summary>
public sealed partial class OnboardingViewModel : ObservableObject
{
    public const int StepCount = 6;

    private static readonly string[] StepKeys =
        ["Onb.Step.Start", "Onb.Step.Name", "Onb.Step.Game", "Onb.Step.Overlays", "Onb.Step.Prefs", "Onb.Step.Done"];

    private readonly SettingsService _settings;
    private readonly CultureInfo _windowsUiCulture;
    private readonly ILogger _logger;
    private readonly bool _firstRun;
    private readonly Func<OverlayPack, string?>? _backupBeforePack;
    private readonly Func<double>? _initialScale;
    private bool _packBackupFailed;
    private OverlayPack? _pack;
    private bool _packChosen;
    private bool _packApplied;
    private bool _loading;

    [ObservableProperty] private int _step = 1;
    [ObservableProperty] private string _userName;
    [ObservableProperty] private string _detectedLanguage = "";
    [ObservableProperty] private string _nextLabel = "";
    [ObservableProperty] private string _doneTitle = "";
    [ObservableProperty] private IReadOnlyList<PreviewRow> _standingsRows = [];
    [ObservableProperty] private IReadOnlyList<PreviewRow> _relativeRows = [];
    [ObservableProperty] private IReadOnlyList<KeyRow> _keys = [];
    [ObservableProperty] private IReadOnlyList<SummaryRow> _summary = [];
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _closeToTray;

    /// <param name="backupBeforePack">
    /// Grava o backup de antes de um pacote que troca a configuração (<see cref="BackupService.SnapshotBeforePack"/>);
    /// devolve o arquivo, ou nulo quando não precisou.
    /// </param>
    /// <param name="screens">A escolha da tela dos overlays no passo dos pacotes (L.20); nula = sem a escolha.</param>
    /// <param name="initialScale">
    /// A escala inicial pela tela dos overlays (docs/05 §5.23): na primeira abertura, com o perfil que acabou de nascer,
    /// escolher outra tela refaz a escala dele.
    /// </param>
    public OnboardingViewModel(SettingsService settings, CultureInfo windowsUiCulture, IReadOnlyList<GameInfo> games,
        bool firstRun, ILogger logger, Func<OverlayPack, string?>? backupBeforePack = null,
        ScreenPickerViewModel? screens = null, Func<double>? initialScale = null)
    {
        _backupBeforePack = backupBeforePack;
        _initialScale = initialScale;
        Screens = screens;
        if (screens is not null)
            screens.Chosen += (_, _) => OnScreenChosen();
        _settings = settings;
        _windowsUiCulture = windowsUiCulture;
        _logger = logger;
        _firstRun = firstRun;
        _userName = settings.Settings.UserName;
        Games = games;

        Steps = Enumerable.Range(1, StepCount).Select(n => new StepItem(n)).ToList();
        Languages = Enum.GetValues<AppLanguage>().Select(l => new CardOption(l, () => SetLanguage(l))).ToList();
        Packs = Enum.GetValues<OverlayPack>().Select(p => new CardOption(p, () => ChoosePack(p))
        {
            IsRecommended = p == OverlayPack.Essential,
        }).ToList();
        _pack = firstRun ? OverlayPack.Essential : OverlayPacks.Match(settings.Profile);

        NameFormats = new ChoiceGroup<NameFormat>(Enum.GetValues<NameFormat>().Select(f => (f, f.ToString())),
            () => settings.Profile.Standings.Name,
            v =>
            {
                settings.UpdateProfile(p => p with
                {
                    Standings = p.Standings with { Name = v },
                    Relative = p.Relative with { Name = v },
                });
                // A prévia "Assim você vai aparecer" segue o formato escolhido na hora.
                Refresh();
            },
            k => StandingsFormat.Name(DisplayName, Enum.Parse<NameFormat>(k)));
        Temperature = new ChoiceGroup<TemperatureUnit>([(TemperatureUnit.Celsius, "°C"), (TemperatureUnit.Fahrenheit, "°F")],
            () => settings.Settings.Units.Temperature, v => Save(s => s with { Units = s.Units with { Temperature = v } }), t => t);
        Speed = new ChoiceGroup<SpeedUnit>([(SpeedUnit.Kmh, "km/h"), (SpeedUnit.Mph, "mph")],
            () => settings.Settings.Units.Speed, v => Save(s => s with { Units = s.Units with { Speed = v } }), t => t);
        Fuel = new ChoiceGroup<FuelUnit>([(FuelUnit.Liters, "Onb.Liters"), (FuelUnit.Gallons, "Onb.Gallons")],
            () => settings.Settings.Units.Fuel, v => Save(s => s with { Units = s.Units with { Fuel = v } }), k => Loc.Instance[k]);
        Theme = new ChoiceGroup<AppTheme>([(AppTheme.Dark, "Theme.Dark"), (AppTheme.Light, "Theme.Light")],
            () => settings.Settings.Theme, SetTheme, k => Loc.Instance[k]);

        LoadPreferences();
        Refresh();
        Loc.Instance.PropertyChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Screens?.Relabel();
        Refresh();
    }

    /// <summary>A introdução terminou; true = abrir o modo edição.</summary>
    public event EventHandler<bool>? Finished;

    public IReadOnlyList<StepItem> Steps { get; }
    public IReadOnlyList<CardOption> Languages { get; }
    public IReadOnlyList<CardOption> Packs { get; }
    public IReadOnlyList<GameInfo> Games { get; }
    public ChoiceGroup<NameFormat> NameFormats { get; }
    public ChoiceGroup<TemperatureUnit> Temperature { get; }
    public ChoiceGroup<SpeedUnit> Speed { get; }
    public ChoiceGroup<FuelUnit> Fuel { get; }
    public ChoiceGroup<AppTheme> Theme { get; }

    /// <summary>A tela dos overlays, no passo "Por onde começar?" (L.20); nula sem a escolha.</summary>
    public ScreenPickerViewModel? Screens { get; }

    public bool HasScreens => Screens is not null;

    public bool CanSkip => Step < StepCount;
    public bool CanGoBack => Step > 1;
    public bool IsLast => Step == StepCount;

    /// <summary>O nome digitado, ou "Seu Nome" enquanto está vazio.</summary>
    private string DisplayName => string.IsNullOrWhiteSpace(UserName) ? Loc.Instance["Onb.NameExample"] : UserName.Trim();

    private string MyName => StandingsFormat.Name(DisplayName, _settings.Profile.Standings.Name);

    [RelayCommand]
    private void Next()
    {
        if (Step == StepCount - 1)
            ApplyPack();
        Step = Math.Min(StepCount, Step + 1);
    }

    [RelayCommand]
    private void Back() => Step = Math.Max(1, Step - 1);

    [RelayCommand]
    private void Skip()
    {
        ApplyPack();
        Step = StepCount;
    }

    [RelayCommand]
    private void OpenEditMode() => Finish(true);

    [RelayCommand]
    private void GoToApp() => Finish(false);

    /// <summary>Fechou a janela no meio: vale como concluída (não volta a aparecer sozinha).</summary>
    public void Close() => Finish(false);

    private bool _finished;

    private void Finish(bool openEditMode)
    {
        if (_finished)
            return;
        _finished = true;
        Loc.Instance.PropertyChanged -= OnLanguageChanged;
        ApplyPack();
        NameDefaultProfile();
        Save(s => s with { OnboardingDone = true });
        Finished?.Invoke(this, openEditMode);
    }

    /// <summary>
    /// Na primeira abertura, o perfil criado com o nome interno ("Padrão") ganha o nome no idioma escolhido
    /// ("Default", "Predeterminado"). Quem já tem perfis não é mexido.
    /// </summary>
    private void NameDefaultProfile()
    {
        var localized = Loc.Instance["Profiles.DefaultName"];
        var all = _settings.Profiles.All();
        if (!_firstRun || all.Count != 1 || all[0].Name != Profile.DefaultName || localized == Profile.DefaultName)
            return;
        _settings.RenameProfile(Profile.DefaultName, localized);
    }

    partial void OnStepChanged(int value)
    {
        OnPropertyChanged(nameof(CanSkip));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(IsLast));
        Refresh();
    }

    partial void OnUserNameChanged(string value)
    {
        Save(s => s with { UserName = value.Trim() });
        Refresh();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
            return;
        try
        {
            StartupRegistration.Apply(value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            _logger.LogWarning(ex, "Não deu para mudar a inicialização com o Windows");
        }
        Save(s => s with { Startup = s.Startup with { StartWithWindows = value } });
    }

    partial void OnStartMinimizedChanged(bool value) => Save(s => s with { Startup = s.Startup with { StartMinimized = value } });

    partial void OnCloseToTrayChanged(bool value) => Save(s => s with { Startup = s.Startup with { CloseToTray = value } });

    private void LoadPreferences()
    {
        _loading = true;
        var startup = _settings.Settings.Startup;
        StartWithWindows = startup.StartWithWindows;
        StartMinimized = startup.StartMinimized;
        CloseToTray = startup.CloseToTray;
        _loading = false;
    }

    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (!_loading)
            _settings.Update(change);
    }

    private void SetLanguage(AppLanguage language)
    {
        Save(s => s with { Language = language });
        Loc.Instance.SetCulture(LanguageResolver.Resolve(language, _windowsUiCulture));
    }

    private void SetTheme(AppTheme theme)
    {
        ThemeManager.SetTheme(theme);
        Save(s => s with { Theme = theme });
    }

    /// <summary>
    /// Outra tela dos overlays: na primeira abertura, o perfil que acabou de nascer refaz a escala inicial pela tela nova
    /// (85 % × altura lógica ÷ 1080, com o piso de uns 11 px reais e o teto de 100 %, docs/05 §5.23), e o "Pronto"
    /// mostra a escala nova. Revendo a introdução, ou com um perfil que já existia, a escala salva fica.
    /// </summary>
    private void OnScreenChosen()
    {
        if (!_firstRun || !_settings.StartedWithNewProfile || _initialScale is null)
            return;
        var scale = _initialScale();
        if (_settings.Profile.Overlay(OverlayIds.Relative).Scale == scale)
            return;
        _settings.UpdateProfile(p => p.WithInitialScale(scale));
        _logger.LogInformation("Tela dos overlays escolhida na introdução: overlays a {Scale}%", Math.Round(scale * 100));
        Refresh();
    }

    private void ChoosePack(OverlayPack pack)
    {
        _pack = pack;
        _packChosen = true;
        _packApplied = false;
        // O aviso do backup que falhou vale só para a última tentativa.
        _packBackupFailed = false;
        Refresh();
    }

    /// <summary>
    /// Na primeira abertura vale o conjunto marcado (Essencial); revendo, só se a pessoa escolheu um. Quando o conjunto
    /// troca a configuração dos overlays (entra no Completo ou sai dele), grava antes um backup, como o "Restaurar
    /// padrões" (decisão do Guilherme de 2026-11-16); um perfil que acabou de nascer não tem o que perder. Se o backup não
    /// der certo, o perfil fica como está.
    /// </summary>
    private void ApplyPack()
    {
        if (_packApplied || _pack is not { } pack || !(_firstRun || _packChosen))
            return;
        _packApplied = true;
        if (_backupBeforePack is not null && !(_firstRun && _settings.StartedWithNewProfile))
        {
            try
            {
                if (_backupBeforePack(pack) is { } backup)
                    _logger.LogInformation("Pacote {Pack} na introdução; backup em {Backup}", pack, backup);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Não deu para gravar o backup antes do pacote {Pack}; o perfil fica como está", pack);
                // O "Pronto" diz a verdade: o conjunto de antes (ou "Como estão") e a linha de aviso.
                _pack = OverlayPacks.Match(_settings.Profile);
                _packBackupFailed = true;
                Refresh();
                return;
            }
        }
        _settings.UpdateProfile(p => OverlayPacks.Apply(p, pack));
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        var culture = loc.Culture;
        for (var i = 0; i < Steps.Count; i++)
        {
            Steps[i].Label = loc[StepKeys[i]];
            Steps[i].IsCurrent = Steps[i].Number == Step;
            Steps[i].IsDone = Steps[i].Number < Step;
        }
        NextLabel = loc[Step == 1 ? "Onb.Begin" : Step == StepCount - 1 ? "Onb.Finish" : "Onb.Continue"];

        // Idioma: o automático diz qual veio do Windows.
        var windowsLanguage = LanguageName(LanguageResolver.Resolve(AppLanguage.Auto, _windowsUiCulture));
        DetectedLanguage = loc.Format("Onb.LangDetected", windowsLanguage);
        foreach (var option in Languages)
        {
            var language = (AppLanguage)option.Value;
            option.Label = language == AppLanguage.Auto
                ? loc.Format("Onb.LangAuto", windowsLanguage)
                : loc["Lang." + language];
            option.Description = language == AppLanguage.Auto ? "Windows" : "";
            option.Sync(language == _settings.Settings.Language);
        }

        // Nome nos exemplos.
        NameFormats.Sync();
        var me = MyName;
        string Other(string name) => StandingsFormat.Name(name, _settings.Profile.Standings.Name);
        // As casas do gap seguem o Standings (1 no padrão, docs/04 §1).
        var gapDecimals = RaceFormat.TableGapDecimals(_settings.Profile.Standings.GapDecimals);
        StandingsRows =
        [
            new("5", "3", Other("Tim van Dijk"), RaceFormat.Gap(11.204, gapDecimals, culture), false),
            new("6", "27", me, RaceFormat.Gap(12.460, gapDecimals, culture), true),
            new("7", "55", Other("Emilio Rossi"), RaceFormat.Gap(13.381, gapDecimals, culture), false),
        ];
        RelativeRows =
        [
            new("P5", "3", Other("Tim van Dijk"), "−" + 1.3.ToString("0.0", culture), false),
            new("P6", "27", me, "—", true),
            new("P7", "55", Other("Emilio Rossi"), "+" + 0.9.ToString("0.0", culture), false),
        ];

        // Conjuntos de overlays.
        foreach (var option in Packs)
        {
            var pack = (OverlayPack)option.Value;
            option.Label = loc["Onb.Pack." + pack];
            option.Description = loc[$"Onb.Pack.{pack}.Desc"];
            var on = OverlayPacks.Ids(pack);
            option.Count = loc.Format("Onb.PackCount", on.Count, OverlaysPageViewModel.Codes.Count);
            option.Chips = OverlaysPageViewModel.Codes
                .Select(c => new PackChip(c.Short, loc["Overlay." + c.Id], on.Contains(c.Id)))
                .ToList();
            option.Sync(_pack == pack);
        }

        Temperature.Sync();
        Speed.Sync();
        Fuel.Sync();
        Theme.Sync();

        // Pronto.
        var first = UserName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        DoneTitle = first is null ? loc["Onb.DoneTitle"] : loc.Format("Onb.DoneTitleName", first);
        var hotkeys = _settings.Profile.Hotkeys;
        Keys =
        [
            new(KeyText(hotkeys.Get(HotkeyActions.EditMode)), loc["Onb.Key.Edit"]),
            new(KeyText(hotkeys.Get(HotkeyActions.HideAll)), loc["Onb.Key.Hide"]),
            new(KeyText(hotkeys.Get(HotkeyActions.NextProfile)), loc["Onb.Key.Profile"]),
        ];
        var s = _settings.Settings;
        var startup = s.Startup.StartWithWindows
            ? loc[s.Startup.StartMinimized ? "Onb.Startup.WindowsMin" : "Onb.Startup.Windows"]
            : loc["Onb.Startup.Manual"];
        List<SummaryRow> summary =
        [
            new(loc["Settings.Language"], (s.Language == AppLanguage.Auto ? loc["Lang.Auto"] + " · " : "") + LanguageName(culture)),
            new(loc["Onb.NameInPreviews"], me),
            new("Overlays", _pack is { } chosen ? loc["Onb.Pack." + chosen]
                : loc.Format("Onb.PackKept", _settings.Profile.EnabledCount)),
        ];
        if (_packBackupFailed)
            summary.Add(new(loc["Nav.Backup"], loc["Onb.PackBackupFailed"]));
        if (Screens is not null)
            summary.Add(new(loc["Screen.Group"], Screens.Summary));
        // Na primeira abertura com um perfil que nasceu agora, a escala com que os overlays nasceram pelo monitor
        // (docs/05 §5.23). Revendo a introdução, ou com um perfil que já existia (só o settings.json foi apagado), cada
        // overlay já tem a sua e a frase "pela altura da sua tela" não vale.
        if (_firstRun && _settings.StartedWithNewProfile)
        {
            var scale = (int)Math.Round(_settings.Profile.Overlay(OverlayIds.Relative).Scale * 100);
            summary.Add(new(loc["Onb.Scale"], loc.Format("Onb.ScaleValue", scale)));
        }
        summary.Add(new(loc["Onb.Startup"], startup));
        summary.Add(new(loc["Settings.Units"], $"{Units.Symbol(s.Units.Temperature)} · {Units.Symbol(s.Units.Speed)} · {Units.Symbol(s.Units.Fuel)}"));
        Summary = summary;
    }

    private static string KeyText(Hotkey key) => key.IsNone ? Loc.Instance["Hotkeys.None"] : key.ToString();

    /// <summary>Nome do idioma no idioma atual ("Portuguese" em inglês); a lista de escolha usa o nome nativo.</summary>
    private static string LanguageName(CultureInfo culture) => Loc.Instance[culture.TwoLetterISOLanguageName switch
    {
        "pt" => "Onb.LangName.pt",
        "es" => "Onb.LangName.es",
        _ => "Onb.LangName.en",
    }];
}
