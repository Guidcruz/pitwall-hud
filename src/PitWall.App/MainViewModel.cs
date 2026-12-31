using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Diagnostics;
using PitWall.App.Pages;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App;

/// <summary>Status do jogo na barra superior (docs/03 §Estrutura geral).</summary>
public enum GameStatus
{
    Waiting,
    Connected,
    Replay,
}

/// <summary>
/// Janela principal (docs/03 §Estrutura geral, redesenho de 2026-11-18): barra superior com o status do jogo e o seletor
/// de perfil, navegação lateral (ou o trilho de ícones nas telas de configurar um overlay) com a linha de CPU/RAM. Cada
/// seção tem o próprio ViewModel.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly TelemetryService _telemetry;
    private readonly AppPaths _paths;
    private readonly OverlayManager _overlays;
    private readonly OverlayScreenService _screens;
    private int _screenPromptNumber;
    private bool _screenPromptFailed;
    private readonly Dictionary<Page, object> _pages;
    private readonly Dictionary<string, Func<OverlayConfigViewModel>> _configFactories;
    private readonly Dictionary<string, OverlayConfigViewModel> _configs = new();
    private readonly IHotkeyRecorder? _hotkeys;
    private readonly Process _process = Process.GetCurrentProcess();
    private TelemetryDebugWindow? _debugWindow;
    private TimeSpan _lastCpu;
    private DateTime _lastSample;
    private bool _wasLive;

    [ObservableProperty] private object _currentContent;
    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private GameStatus _gameStatus;
    [ObservableProperty] private string _gameStatusText = "";
    [ObservableProperty] private string _sessionSummary = "";
    [ObservableProperty] private string _usage = "";

    /// <summary>A faixa "O jogo está na Tela N. Trazer os overlays para lá?" (L.20), uma vez só.</summary>
    [ObservableProperty] private bool _showScreenPrompt;
    [ObservableProperty] private string _screenPromptText = "";
    [ObservableProperty] private string _screenPromptError = "";

    /// <summary>O atalho do modo edição do perfil ativo (pode ter sido regravado); vazio sem atalho.</summary>
    [ObservableProperty] private string _editModeHotkey = "";

    public MainViewModel(TelemetryService telemetry, AppPaths paths, SettingsService settings, OverlayManager overlays,
        OverlaysPageViewModel overlaysPage, SettingsPageViewModel settingsPage, BackupPageViewModel backupPage,
        HelpPageViewModel helpPage, AboutPageViewModel aboutPage,
        OverlayScreenService screens, ProfileMenuViewModel profileMenu, IHotkeyRecorder? hotkeys = null)
    {
        _hotkeys = hotkeys;
        Nav = new NavigationViewModel();
        Nav.Navigated += ShowPage;
        ProfileMenu = profileMenu;
        profileMenu.EditRequested += OpenProfileCars;
        _telemetry = telemetry;
        _screens = screens;
        screens.PromptRequested += number =>
        {
            _screenPromptNumber = number;
            _screenPromptFailed = false;
            RefreshScreenPrompt();
            ShowScreenPrompt = true;
        };
        _paths = paths;
        _overlays = overlays;
        _pages = new Dictionary<Page, object>
        {
            [Page.Overlays] = overlaysPage,
            [Page.Settings] = settingsPage,
            [Page.Backup] = backupPage,
            [Page.Help] = helpPage,
            [Page.About] = aboutPage,
        };
        _currentContent = overlaysPage;
        Storage = new StorageNoticesViewModel(settings);
        EditModeHotkey = EditHotkey(settings);
        settings.Changed += (_, _) => EditModeHotkey = EditHotkey(settings);

        // Telas de configuração dos overlays (docs/03 §9); as que faltam chegam aos poucos.
        _configFactories = new Dictionary<string, Func<OverlayConfigViewModel>>
        {
            [OverlayIds.Standings] = () => new StandingsConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Relative] = () => new RelativeConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Fuel] = () => new FuelConfigViewModel(settings, overlays, ShowOverlays,
                () => telemetry.Current.Latest, telemetry.FuelHistory),
            [OverlayIds.Inputs] = () => new InputsConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Session] = () => new SessionConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Delta] = () => new DeltaConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Radar] = () => new RadarConfigViewModel(settings, overlays, ShowOverlays),
            [OverlayIds.Map] = () => new MapConfigViewModel(settings, overlays, ShowOverlays, () => telemetry.Current.Latest),
            [OverlayIds.Sectors] = () => new SectorsConfigViewModel(settings, overlays, ShowOverlays),
        };
        overlaysPage.SetConfigurable(_configFactories.Keys);
        overlaysPage.ConfigureRequested += OpenConfig;

        overlays.EditModeChanged += on => IsEditMode = on;
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            RefreshStatus();
            RefreshScreenPrompt();
        };

        _lastCpu = _process.TotalProcessorTime;
        _lastSample = DateTime.UtcNow;
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        var ticks = 0;
        timer.Tick += (_, _) =>
        {
            RefreshStatus();
            // A pergunta da tela do jogo (L.20): só lê o estado; a janela do jogo é procurada só depois de conectar.
            _screens.Poll(_telemetry.Current.State == ConnectionState.Connected && !_telemetry.IsReplay);
            if (++ticks % 4 == 0)
                RefreshUsage();
        };
        timer.Start();
        RefreshStatus();
        RefreshUsage();
    }

    /// <summary>A navegação lateral e o trilho de ícones (o item ativo, o grupo Análise).</summary>
    public NavigationViewModel Nav { get; }

    /// <summary>O seletor de perfil da barra de cima e o menu dele.</summary>
    public ProfileMenuViewModel ProfileMenu { get; }

    /// <summary>As faixas de gravação no topo da janela (L.29).</summary>
    public StorageNoticesViewModel Storage { get; }

    /// <summary>O jogo fechou (estava conectado e não está mais): a janela pode ir para a bandeja.</summary>
    public event EventHandler? GameClosed;

    /// <summary>Vai para uma página do menu (a bandeja e os avisos também chamam).</summary>
    public void GoTo(Page page) => Nav.GoCommand.Execute(page);

    private void ShowPage(Page page)
    {
        CurrentContent = _pages[page];
        if (page != Page.Overlays && _pages[Page.Overlays] is OverlaysPageViewModel overlaysPage)
            overlaysPage.StopRecording();
    }

    private static string EditHotkey(SettingsService settings) =>
        settings.Profile.Hotkeys.Get(HotkeyActions.EditMode) is { IsNone: false } key ? key.ToString() : "";

    /// <summary>"Trazer os overlays" na faixa: backup e os overlays na tela do jogo; sem backup, a faixa diz e fica.</summary>
    [RelayCommand]
    private void ScreenPromptYes()
    {
        if (_screens.AnswerPrompt(bring: true) == BringAllResult.BackupFailed)
        {
            _screenPromptFailed = true;
            RefreshScreenPrompt();
            return;
        }
        ShowScreenPrompt = false;
    }

    /// <summary>Os textos da faixa no idioma atual (ela fica na tela enquanto a pessoa troca o idioma).</summary>
    private void RefreshScreenPrompt()
    {
        if (_screenPromptNumber == 0)
            return;
        ScreenPromptText = Loc.Instance.Format("Screen.Prompt", _screenPromptNumber);
        ScreenPromptError = _screenPromptFailed ? Loc.Instance["Screen.BringFailed"] : "";
    }

    /// <summary>"Agora não": a pergunta não volta.</summary>
    [RelayCommand]
    private void ScreenPromptNo()
    {
        _screens.AnswerPrompt(bring: false);
        ShowScreenPrompt = false;
    }

    /// <summary>As telas que regravam atalhos: a tela Overlays e as telas de configurar já abertas.</summary>
    public IEnumerable<IHotkeyRecording> RecordingScreens =>
        _pages.Values.OfType<IHotkeyRecording>().Concat(_configs.Values);

    /// <summary>
    /// Abre a configuração de um overlay: fica no item Overlays do menu, e a navegação vira o trilho de ícones (§9).
    /// </summary>
    public void OpenConfig(string id)
    {
        if (!_configFactories.TryGetValue(id, out var create))
            return;
        if (!_configs.TryGetValue(id, out var config))
        {
            _configs[id] = config = create();
            // O seletor da barra troca de overlay sem voltar à lista; o atalho regravado suspende os globais.
            config.OpenOther = OpenConfig;
            config.HotkeyRecorder = _hotkeys;
        }
        Nav.CurrentPage = Page.Overlays;
        Nav.IsCompact = true;
        CurrentContent = config;
    }

    /// <summary>"← Overlays" da tela de configurar: a lista dos overlays, com a navegação larga de novo.</summary>
    private void ShowOverlays()
    {
        Nav.IsCompact = false;
        CurrentContent = _pages[Page.Overlays];
    }

    /// <summary>"Editar perfil…" do seletor: a janelinha com os carros da troca automática, por cima da principal.</summary>
    private static void OpenProfileCars(ProfileCarsViewModel cars)
    {
        var window = new ProfileCarsWindow { DataContext = cars, Owner = Application.Current.MainWindow };
        window.Closed += (_, _) => cars.Detach();
        window.ShowDialog();
    }

    /// <summary>Botão "Modo edição" da barra superior (o mesmo do Ctrl+Shift+E).</summary>
    [RelayCommand]
    private void ToggleEditMode() => _overlays.ToggleEditMode();

    /// <summary>Ctrl+Shift+D: painel de diagnóstico da telemetria (gravar e reproduzir sessões).</summary>
    [RelayCommand]
    private void OpenDebug()
    {
        if (_debugWindow is not null)
        {
            _debugWindow.Activate();
            return;
        }
        _debugWindow = new TelemetryDebugWindow(new TelemetryDebugViewModel(_telemetry, _paths))
        {
            Owner = Application.Current.MainWindow,
        };
        _debugWindow.Closed += (_, _) => _debugWindow = null;
        // 1440×820 lógicos, encolhendo para caber na tela da janela principal, na escala dela (L.34).
        WindowSizing.FitBeforeShow(_debugWindow);
        _debugWindow.Show();
    }

    private void RefreshStatus()
    {
        var connector = _telemetry.Current;
        var hz = Math.Round(connector.UpdateRateHz);
        var live = connector.State == ConnectionState.Connected;

        if (live && _telemetry.IsReplay)
        {
            GameStatus = GameStatus.Replay;
            GameStatusText = Loc.Instance.Format("Game.Replay", hz);
        }
        else if (live)
        {
            // "Jogo conectado · 60 Hz", sem o nome do jogo (regra 2; redesenho de 2026-11-18).
            GameStatus = GameStatus.Connected;
            GameStatusText = Loc.Instance.Format("Game.Connected", hz);
        }
        else
        {
            GameStatus = GameStatus.Waiting;
            GameStatusText = Loc.Instance["Game.Waiting"];
        }

        var snap = connector.Latest;
        SessionSummary = live && snap is not null && snap.Session.TrackName.Length > 0
            ? Loc.Instance.Format("Game.SessionSummary", snap.Session.TrackName,
                Loc.Instance["Session." + snap.Session.Kind], snap.Session.Drivers.Count)
            : "";

        if (_wasLive && !live && !_telemetry.IsReplay)
            GameClosed?.Invoke(this, EventArgs.Empty);
        _wasLive = live;
    }

    /// <summary>
    /// A linha "CPU · RAM" no pé da navegação. As taxas de atualização foram para Configurações › Desempenho
    /// (decisão de 2026-11-18).
    /// </summary>
    private void RefreshUsage()
    {
        _process.Refresh();
        var now = DateTime.UtcNow;
        var cpu = _process.TotalProcessorTime;
        var wall = (now - _lastSample).TotalSeconds;
        var percent = wall > 0 ? (cpu - _lastCpu).TotalSeconds / wall / Environment.ProcessorCount * 100 : 0;
        _lastCpu = cpu;
        _lastSample = now;
        var culture = Loc.Instance.Culture;
        Usage = Loc.Instance.Format("Nav.Usage", percent.ToString("0.0", culture), ProcessMemory.PrivateWorkingSet(_process) / (1024 * 1024));
    }
}
