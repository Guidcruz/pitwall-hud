using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using PitWall.App.Logging;
using PitWall.App.Onboarding;
using PitWall.Connectors.IRacing;
using PitWall.Core.Calc;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Overlays.Delta;
using PitWall.Overlays.Fuel;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Inputs;
using PitWall.Overlays.Map;
using PitWall.Overlays.Native;
using PitWall.Online;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Radar;
using PitWall.Overlays.Relative;
using PitWall.Overlays.Sectors;
using PitWall.Overlays.Session;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using PitWall.UI.Theme;
using Serilog;
using Serilog.Extensions.Logging;

namespace PitWall.App;

public partial class App : Application
{
    private ILoggerFactory? _loggers;
    private TelemetryService? _telemetry;
    private SettingsService? _settings;
    private OverlayManager? _overlays;
    private OverlayScreenService? _screens;
    private HotkeyService? _hotkeyService;
    private HotkeyBinder? _hotkeys;
    private TrayIcon? _tray;
    private BackupService? _backups;
    private AutoProfileSwitcher? _autoProfile;
    private MemoryMonitor? _memory;
    private UpdateService? _updates;
    private SingleInstance? _instance;
    private MainViewModel? _main;
    // A única conexão do app: a lista de releases do GitHub e o download do instalador (dezenas de MB).
    private readonly System.Net.Http.HttpClient _downloads = new() { Timeout = TimeSpan.FromMinutes(15) };
    private CultureInfo _windowsUiCulture = CultureInfo.CurrentUICulture;
    private OnboardingWindow? _onboarding;
    private bool _exiting;
    private bool _sessionEnding;
    private bool _notifyUpdateAfterGame;
    private bool _started;

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            StartApp(e);
            _started = true;
        }
        catch (Exception ex)
        {
            FailStartup(ex);
        }
    }

    private void StartApp(StartupEventArgs e)
    {
        // Guardar antes de trocar a cultura: é o idioma do Windows usado no modo "Automático".
        var windowsUiCulture = _windowsUiCulture = CultureInfo.CurrentUICulture;
        var paths = AppPaths.Default;
        var autostart = e.Args.Contains(StartupRegistration.AutostartArgument);

        // Uma cópia só: abrir de novo (atalho, menu Iniciar) traz a janela da que já está aberta.
        _instance = SingleInstance.TryAcquire(paths, show: !autostart);
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        // A versão com o sufixo de pré-versão (0.2.0-beta.1), do InformationalVersion que o build grava.
        var version = AppVersion.TryParse(typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion, out var parsed) ? parsed : new AppVersion(0, 1, 0);
        var appVersion = version.ToString();

        AppLog.Initialize(paths);
        // Antes de ler qualquer arquivo: um ".bad" (arquivo que não abriu) vira aviso no log (L.37).
        JsonStore.BadCopySaved += JsonStoreLog.WarnTo(Log.Logger);
        RegisterGlobalExceptionHandlers();
        Log.Information("PitWall HUD {Version} iniciando; Windows em {Culture}", appVersion, windowsUiCulture.Name);
        // PITWALL_UPDATE_URL recusada (não é endereço; no Release, sem HTTPS nem loopback, decisão 15 de 27/11) vai para a
        // porta morta, nunca para o GitHub (decisões do Guilherme de 28/11).
        foreach (var name in AppLinks.IgnoredVariables)
            Log.Warning("{Variable} ignorada: não é um endereço ou, no build Release, não é HTTPS nem do próprio PC (127.0.0.1); usando o endereço morto http://127.0.0.1:1/releases", name);

        Log.Information("Monitores: {Monitors}", Monitors.Describe(Monitors.All()));
        // A telemetria nasce antes das configurações (só liga mais abaixo): um perfil novo mede a escala inicial na tela
        // dos overlays, e em "Na tela do jogo" ela vem da janela do jogo, que o conector acha (L.20).
        _loggers = new SerilogLoggerFactory(Log.Logger);
        _telemetry = new TelemetryService(_loggers, paths);
        // A escolha da tela vem do settings.json já lido pelo store (o SettingsService o lê antes do perfil).
        SettingsStore? store = null;
        store = new SettingsStore(paths, () => NewProfileScale((_settings?.Settings ?? store!.LastApp ?? new AppSettings()).OverlayScreen));
        LogStore(store);
        var settings = _settings = new SettingsService(store);
        Loc.Instance.SetCulture(LanguageResolver.Resolve(settings.Settings.Language, windowsUiCulture));
        ThemeManager.Initialize(Resources, settings.Settings.Theme, settings.Settings.Accent);
        if (!settings.Settings.Performance.GpuAcceleration)
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        // Seu nome nas prévias das telas de configuração (docs/03 §7).
        SampleRace.PlayerName = settings.Settings.UserName;
        settings.Changed += (_, _) => SampleRace.PlayerName = settings.Settings.UserName;

        base.OnStartup(e);

        _telemetry.RaceFinished += race => SaveRaceFuel(race, settings);
        _telemetry.Start();
        if (ReplayArgument(e.Args) is { } replayPath)
            _ = _telemetry.UseReplayAsync(replayPath);

        var screens = new OverlayScreenService(settings, () => _telemetry?.Current, _loggers.CreateLogger<OverlayScreenService>());
        var overlays = _overlays = CreateOverlays(_telemetry, settings, screens);
        // O "Trazer todos" sai do modo edição antes do backup, move depois. A pergunta da tela do jogo é conferida no timer
        // de 500 ms da janela principal (MainViewModel), que já lê o estado do jogo.
        screens.ExitEditMode = () => overlays.SetEditMode(false);
        screens.MoveAll = overlays.MoveAllTo;
        screens.OverlaysMonitor = overlays.OverlaysMonitor;
        screens.ChoiceChanged += (_, _) => overlays.PlaceUnsaved();
        overlays.PositionsEdited += screens.MarkPromptDone;
        _screens = screens;
        _hotkeyService = new HotkeyService(_loggers.CreateLogger<HotkeyService>());
        var hotkeys = _hotkeys = new HotkeyBinder(_hotkeyService, () => settings.Profile.Hotkeys, HotkeyActionsFor(settings, overlays));

        settings.ProfileSwitching += (_, _) => overlays.SetEditMode(false);
        settings.ProfileSwitched += (_, _) =>
        {
            overlays.ReloadProfile();
            hotkeys.Bind();
            Log.Information("Perfil ativo: {Profile}", settings.Profile.Name);
        };

        // Importar, restaurar um backup ou voltar aos padrões troca as configurações de uma vez: reaplica o que não é
        // lido a cada uso (idioma, tema, inicialização com o Windows).
        settings.SettingsReplaced += (_, _) =>
        {
            var s = settings.Settings;
            Loc.Instance.SetCulture(LanguageResolver.Resolve(s.Language, windowsUiCulture));
            ThemeManager.SetTheme(s.Theme);
            ThemeManager.SetAccent(s.Accent);
            try
            {
                StartupRegistration.Apply(s.Startup.StartWithWindows);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Log.Warning(ex, "Não deu para ajustar a inicialização com o Windows");
            }
        };

        var autoProfile = _autoProfile = new AutoProfileSwitcher(_telemetry, settings, _loggers.CreateLogger<AutoProfileSwitcher>());
        autoProfile.Start();
        // PITWALL_MEMLOG=10 mede a cada 10 s (desenvolvimento); o padrão é uma linha por minuto.
        var memlog = int.TryParse(Environment.GetEnvironmentVariable("PITWALL_MEMLOG"), out var sec) && sec > 0 ? TimeSpan.FromSeconds(sec) : (TimeSpan?)null;
        _memory = new MemoryMonitor(_loggers.CreateLogger<MemoryMonitor>(), memlog);
        _memory.Start();
        var backups = _backups = new BackupService(settings, appVersion, _loggers.CreateLogger<BackupService>());
        backups.RunAutomaticIfDue(closing: false);
        screens.Backup = backups.Snapshot;
        var updates = _updates = new UpdateService(settings, new UpdateClient(_downloads, AppLinks.Updates, version, InstallerKeys.ForThisBuild),
            paths.Updates, IsInGame, AutoUpdatePolicy.For(paths), _loggers.CreateLogger<UpdateService>());
        if (InstallerKeys.IsPending)
            Log.Warning("A chave pública do instalador ainda é o marcador: toda atualização baixada será recusada");
        var settingsPage = new SettingsPageViewModel(settings, backups, screens, windowsUiCulture, _loggers.CreateLogger<SettingsPageViewModel>());
        var viewModel = new MainViewModel(_telemetry, paths, settings, overlays,
            new OverlaysPageViewModel(settings, overlays.SetEnabled, overlays.ApplyProfile, hotkeys), settingsPage,
            new BackupPageViewModel(settings, backups, _loggers.CreateLogger<BackupPageViewModel>()),
            new HelpPageViewModel(settings, () => SystemInfo.Lines(appVersion, settings, _telemetry.Current),
                () => ShowOnboarding(firstRun: false), _loggers.CreateLogger<HelpPageViewModel>()),
            new AboutPageViewModel(settings, updates, InstallUpdateNow, _loggers.CreateLogger<AboutPageViewModel>()),
            screens, new ProfileMenuViewModel(settings, () => autoProfile.CurrentCar), hotkeys);

        _main = viewModel;
        var window = new MainWindow { DataContext = viewModel };
        // Alt-tab para o jogo ou fechar para a bandeja com um atalho em gravação: a gravação para.
        new HotkeyRecordingGuard(() => viewModel.RecordingScreens).Attach(window);
        // Tamanho da janela (Configurações › Aparência): ao abrir e quando muda.
        var windowSize = settings.Settings.WindowSize;
        WindowSizing.Apply(window, windowSize);
        // Levada para uma tela com outra escala e maior que ela: o tamanho escolhido, cabendo, depois de soltar (L.34).
        WindowSizing.KeepOnScreenAfterScaleChange(window, () => settings.Settings.WindowSize);
        settings.Changed += (_, _) =>
        {
            if (settings.Settings.WindowSize == windowSize)
                return;
            windowSize = settings.Settings.WindowSize;
            WindowSizing.Apply(window, windowSize);
        };
        MainWindow = window;
        window.Closing += (_, args) =>
        {
            // "Fechar para a bandeja": o X só esconde; os overlays continuam.
            if (!_exiting && settings.Settings.Startup.CloseToTray)
            {
                args.Cancel = true;
                window.Hide();
            }
        };
        window.Closed += (_, _) => ExitApp();
        viewModel.GameClosed += (_, _) =>
        {
            if (settings.Settings.Startup.HideWhenNoGame)
                window.Hide();
            if (_notifyUpdateAfterGame)
                NotifyUpdate();
        };

        _tray = new TrayIcon(new TrayIcon.Callbacks(
            Open: ShowMainWindow,
            ToggleEditMode: overlays.ToggleEditMode,
            IsEditMode: () => overlays.IsEditMode,
            ToggleHideAll: overlays.ToggleHideAll,
            IsHidingAll: () => overlays.HideAll,
            ProfileNames: () => (settings.Profiles.All().Select(p => p.Name).ToList(), settings.Profile.Name),
            SwitchProfile: settings.SwitchProfile,
            Exit: ExitApp));
        _instance.OnShowRequested(() => Dispatcher.BeginInvoke(() =>
        {
            if (_onboarding is not null)
                _onboarding.Activate();
            else
                ShowMainWindow();
        }));
        updates.BecameReady += (_, _) => NotifyUpdate();

        // Primeira abertura: a introdução vem antes da janela principal (docs/03 §7).
        // Aberto pelo Windows com "Iniciar minimizado": fica só o ícone na bandeja.
        if (!settings.Settings.OnboardingDone && !autostart)
        {
            new WindowInteropHelper(window).EnsureHandle();
            ShowOnboarding(firstRun: true);
        }
        else if (!(autostart && settings.Settings.Startup.StartMinimized))
        {
            window.Show();
        }
        else
        {
            new WindowInteropHelper(window).EnsureHandle();
        }

        // --debug abre o painel de diagnóstico junto (o mesmo do Ctrl+Shift+D).
        if (e.Args.Contains("--debug"))
            viewModel.OpenDebugCommand.Execute(null);

        // O Windows abriu o app e há uma versão nova já baixada: instala antes de tudo (dá 5 s para o conector achar
        // um jogo aberto; com jogo, fica para depois).
        if (autostart && updates.AutoOn && updates.IsReady)
        {
            var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            wait.Tick += (_, _) =>
            {
                wait.Stop();
                if (updates.Launch(silent: true, relaunch: true, autostart: true))
                    ExitApp(installing: true);
            };
            wait.Start();
        }
        updates.Start();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Windows desligando: nada de abrir o instalador agora.
        _sessionEnding = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Debug("Saída: backup");
        _backups?.RunAutomaticIfDue(closing: true);
        _autoProfile?.Stop();
        _memory?.Stop();
        _updates?.Stop();
        Log.Debug("Saída: bandeja");
        _tray?.Dispose();
        Log.Debug("Saída: overlays");
        _overlays?.Dispose(); // no modo edição, salva as posições antes de fechar
        Log.Debug("Saída: atalhos");
        _hotkeys?.Dispose();
        _hotkeyService?.Dispose();
        Log.Debug("Saída: telemetria");
        _telemetry?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _downloads.Dispose();
        _instance?.Dispose();
        _loggers?.Dispose();
        Log.Information("PitWall HUD encerrando (código {ExitCode})", e.ApplicationExitCode);
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    /// <summary>
    /// Não deu para abrir (settings.json preso por outro programa, pasta de dados inacessível): avisa com o motivo e a
    /// pasta, e fecha. Sem isso o processo ficava aberto sem janela nenhuma.
    /// </summary>
    private void FailStartup(Exception ex)
    {
        Log.Fatal(ex, "O app não conseguiu abrir");
        MessageBox.Show(Loc.Instance.Format("Error.Startup", ex.Message, AppPaths.Default.Root), Loc.Instance["App.Name"],
            MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    /// <summary>
    /// Planejador pré-corrida (docs/05 §5.1.8): ao fim de cada corrida, junta o consumo ao daquela combinação de carro e
    /// pista, se "Salvar consumo automaticamente" estiver ligado. Fora da thread da telemetria.
    /// </summary>
    private void SaveRaceFuel(FinishedRace race, SettingsService settings)
    {
        if (!settings.Profile.Fuel.SaveConsumption || _telemetry is not { } telemetry)
            return;
        Task.Run(() =>
        {
            try
            {
                var saved = telemetry.FuelHistory.Add(race);
                Log.Information("Consumo salvo: {Car} em {Track}: {PerLap:0.00} L/v ({Laps} voltas); média {Average:0.00} em {Count} corridas",
                    race.Car, race.Track, race.Race.PerLap, race.Race.Laps, saved.PerLap, saved.Count);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Não deu para salvar o consumo de {Car} em {Track}", race.Car, race.Track);
            }
        });
    }

    /// <summary>
    /// O que o store de configurações percebe vai para o log (L.29), só com o nome dos arquivos: versão mais nova (lida e
    /// nunca gravada), a cópia antes da migração e a gravação que não deu certo nem tentando de novo. O aviso na janela é
    /// do MainViewModel.
    /// </summary>
    private static void LogStore(SettingsStore store)
    {
        store.NewerVersionFound += (path, version) =>
            Log.Warning("{File} é de uma versão mais nova do app (esquema {Version}): lido como deu, e não será gravado nesta sessão",
                Path.GetFileName(path), version);
        store.BackedUpBeforeMigration += (path, copy, error) =>
        {
            if (copy is not null)
                Log.Information("Cópia de {File} antes da migração: {Copy}", Path.GetFileName(path), Path.GetFileName(copy));
            else
                Log.Warning(error, "Não deu para guardar a cópia de {File} antes da migração; a migração segue", Path.GetFileName(path));
        };
        // Antes de apagar ou gravar por cima de um arquivo de versão mais nova (excluir o perfil, Restaurar padrões,
        // importar): sem a cópia, ele fica no disco como está (revisão 2 da L.29).
        store.BackedUpNewer += (path, copy, error) =>
        {
            if (copy is not null)
                Log.Information("Cópia de {File}, de uma versão mais nova, antes de apagar ou regravar: {Copy}",
                    Path.GetFileName(path), Path.GetFileName(copy));
            else
                Log.Warning(error, "Não deu para guardar a cópia de {File}, de uma versão mais nova; o arquivo não foi apagado nem regravado",
                    Path.GetFileName(path));
        };
        store.SaveFailed += (path, error) =>
            Log.Warning(error, "Não deu para gravar {File} ({Attempts} tentativas); o que mudou fica em memória até a próxima gravação",
                Path.GetFileName(path), JsonStore.SaveAttempts);
    }

    /// <summary>
    /// Escala dos overlays num perfil criado do zero: pela altura lógica da tela dos overlays, onde eles nascem (a
    /// escolhida ou a do jogo, e a principal com o jogo fechado; docs/05 §5.23, L.20). Chamada só quando um perfil nasce
    /// e quando a introdução da primeira abertura troca a tela.
    /// </summary>
    private double NewProfileScale(OverlayScreenSettings choice)
    {
        // Roda dentro do carregamento do perfil, na abertura: sem monitor (a lista vem vazia) ou com um erro do Windows, o
        // perfil nasce a 100 % em vez de o app não abrir.
        try
        {
            var monitors = Monitors.All();
            var game = choice.Mode == OverlayScreenMode.Game ? _telemetry?.Current.FindGameWindow() : null;
            var monitor = PlacementMath.TargetMonitor(choice, monitors, game);
            var scale = InitialOverlayScale.For(monitor.Bounds.Height, monitor.DpiScale);
            Log.Information("Perfil novo: overlays a {Scale}% pela tela dos overlays ({Device} {Width}x{Height} a {Dpi}%{Game})",
                Math.Round(scale * 100), monitor.Device, monitor.Bounds.Width, monitor.Bounds.Height,
                Math.Round(monitor.DpiScale * 100), game is null ? "" : ", a do jogo");
            return scale;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Perfil novo: não deu para ler a tela dos overlays; overlays a 100%");
            return InitialOverlayScale.Normal;
        }
    }

    /// <summary>Introdução de 6 passos; também pela Ajuda › Rever a introdução.</summary>
    public void ShowOnboarding(bool firstRun)
    {
        if (_onboarding is not null)
        {
            _onboarding.Activate();
            return;
        }
        var settings = _settings!;
        var viewModel = new OnboardingViewModel(settings, _windowsUiCulture, [IRacingConnector.Detect()], firstRun,
            _loggers!.CreateLogger<OnboardingViewModel>(), _backups is { } backups ? backups.SnapshotBeforePack : null,
            _screens is { } screens ? new ScreenPickerViewModel(screens) : null,
            () => NewProfileScale(settings.Settings.OverlayScreen));
        var window = _onboarding = new OnboardingWindow { DataContext = viewModel };
        viewModel.Finished += (_, openEditMode) =>
        {
            _overlays?.ApplyProfile();
            ShowMainWindow();
            if (openEditMode)
                _overlays?.SetEditMode(true);
            _onboarding = null;
            if (!window.IsClosing)
                window.Close();
        };
        window.Closed += (_, _) => _onboarding = null;
        // 1100×720 lógicos, encolhendo para caber na tela em que abre, na escala dela (L.34).
        WindowSizing.FitBeforeShow(window);
        window.Show();
        window.Activate();
    }

    private void ShowMainWindow()
    {
        if (MainWindow is not { } window)
            return;
        window.Show();
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void ExitApp() => ExitApp(installing: false);

    private void ExitApp(bool installing)
    {
        if (_exiting)
            return;
        _exiting = true;
        Log.Information("Saindo do app");
        // Versão nova já baixada e "Atualizar automaticamente": instala ao sair, sem janelas e sem abrir o app de novo
        // (o Launch recusa com o jogo aberto). Fora da pasta de dados padrão, nunca (AutoUpdatePolicy).
        if (!installing && !_sessionEnding && _updates?.AutoOn == true && _updates.IsReady)
            _updates.Launch(silent: true, relaunch: false, autostart: false);
        Shutdown();
    }

    private bool IsInGame() => _telemetry?.Current.State == Core.Abstractions.ConnectionState.Connected;

    /// <summary>"Instalar agora" (tela Sobre): o instalador mostra o progresso e abre o app de novo no fim.</summary>
    private bool InstallUpdateNow()
    {
        if (_updates?.Launch(silent: false, relaunch: true, autostart: false) != true)
            return false;
        ExitApp(installing: true);
        return true;
    }

    /// <summary>Aviso na bandeja quando uma versão nova fica pronta; durante o jogo, espera ele fechar.</summary>
    private void NotifyUpdate()
    {
        if (_updates is not { IsReady: true } updates || _settings?.Settings.Notifications.Updates != true)
            return;
        if (IsInGame())
        {
            _notifyUpdateAfterGame = true;
            return;
        }
        _notifyUpdateAfterGame = false;
        _tray?.ShowNotice(Loc.Instance.Format("Tray.UpdateTitle", updates.NewVersion?.ToString() ?? ""),
            Loc.Instance["Tray.UpdateText"], () =>
            {
                if (_main is not null)
                    _main.GoTo(Page.About);
                ShowMainWindow();
            });
    }

    /// <summary>O que cada atalho global faz (docs/01 §Atalhos globais).</summary>
    private static Dictionary<string, Action> HotkeyActionsFor(SettingsService settings, OverlayManager overlays)
    {
        var actions = new Dictionary<string, Action>
        {
            [HotkeyActions.EditMode] = overlays.ToggleEditMode,
            [HotkeyActions.HideAll] = overlays.ToggleHideAll,
            [HotkeyActions.NextProfile] = settings.NextProfile,
            [HotkeyActions.StandingsMulticlass] = () => settings.UpdateProfile(p => p with
            {
                Standings = p.Standings with
                {
                    Mode = p.Standings.Mode == MulticlassMode.AllClasses ? MulticlassMode.MyClassOnly : MulticlassMode.AllClasses,
                },
            }),
        };
        foreach (var id in OverlayIds.All)
            actions[HotkeyActions.Overlay(id)] = () => overlays.ToggleOverlay(id);
        return actions;
    }

    private OverlayManager CreateOverlays(TelemetryService telemetry, SettingsService settings, OverlayScreenService screens)
    {
        // Quem não tem posição salva nasce na tela dos overlays (L.20): a escolhida ou a do jogo.
        var manager = new OverlayManager(telemetry, () => settings.Profile, settings.SaveProfile,
            () => settings.Settings, _loggers!.CreateLogger<OverlayManager>(), screens.Target);

        // No modo edição sem o jogo, cada overlay mostra a cena de exemplo da prévia dele, com a configuração do
        // perfil; com o jogo aberto, os dados de verdade.
        Core.Abstractions.ITelemetrySource Source(Func<PreviewScene> scene) => new EditPreviewSource(telemetry, () => manager.IsEditMode, scene);

        // Os 9 overlays (docs/00). Tamanho = fantasma no modo edição, em pixels lógicos a 100%, da tabela do PlacementMath
        // (nunca maior que a referência de cada um, que é o lugar que os vizinhos reservam para ele).
        static Size Ghost(string id)
        {
            var (width, height) = PlacementMath.GhostSize(id);
            return new Size(width, height);
        }
        manager.Register(new OverlayDefinition(OverlayIds.Standings, Ghost(OverlayIds.Standings),
            () => new StandingsView(Source(SampleRace.Race), () => settings.Profile.Standings, () => settings.Settings.Performance,
                settings.BarOptions)));
        manager.Register(new OverlayDefinition(OverlayIds.Relative, Ghost(OverlayIds.Relative),
            () => new RelativeView(Source(SampleRace.Relative), () => settings.Profile.Relative, () => settings.Profile.Standings,
                () => settings.Settings.Performance, settings.BarOptions)));
        // Inputs separado (docs/04 §4): o overlay inteiro some e as partes aparecem, cada uma com posição própria.
        bool InputsSplit() => settings.Profile.Inputs.Separate && settings.Profile.Overlay(OverlayIds.Inputs).Enabled;
        InputsView Inputs(InputsPart? part) => new(Source(() => SampleRace.Inputs(SampleRace.InputsScenarios[0])),
            () => settings.Profile.Inputs, () => settings.Settings.Units, () => settings.Settings.Performance, part);
        manager.Register(new OverlayDefinition(OverlayIds.Inputs, Ghost(OverlayIds.Inputs), () => Inputs(null),
            RequiresDriving: true, Present: () => !InputsSplit()));
        manager.Register(new OverlayDefinition(OverlayIds.InputsTrace, Ghost(OverlayIds.InputsTrace), () => Inputs(InputsPart.Trace),
            RequiresDriving: true, ParentId: OverlayIds.Inputs,
            Present: () => InputsSplit() && settings.Profile.Inputs.ShowsPart(OverlayIds.InputsTrace)));
        manager.Register(new OverlayDefinition(OverlayIds.InputsPedals, Ghost(OverlayIds.InputsPedals), () => Inputs(InputsPart.Pedals),
            RequiresDriving: true, ParentId: OverlayIds.Inputs,
            Present: () => InputsSplit() && settings.Profile.Inputs.ShowsPart(OverlayIds.InputsPedals)));
        manager.Register(new OverlayDefinition(OverlayIds.InputsWheel, Ghost(OverlayIds.InputsWheel), () => Inputs(InputsPart.Wheel),
            RequiresDriving: true, ParentId: OverlayIds.Inputs,
            Present: () => InputsSplit() && settings.Profile.Inputs.ShowsPart(OverlayIds.InputsWheel)));
        manager.Register(new OverlayDefinition(OverlayIds.Fuel, Ghost(OverlayIds.Fuel),
            () => new FuelView(Source(() => SampleRace.Fuel(SampleRace.FuelScenarios[0])), () => settings.Profile.Fuel,
                () => settings.Settings.Units, telemetry.FuelHistory.Find)));
        manager.Register(new OverlayDefinition(OverlayIds.Session, Ghost(OverlayIds.Session),
            () => new SessionView(Source(() => SampleRace.Session(SampleRace.SessionScenarios[0])), () => settings.Profile.Session,
                () => settings.Settings.Units)));
        manager.Register(new OverlayDefinition(OverlayIds.Delta, Ghost(OverlayIds.Delta),
            () => new DeltaView(Source(() => SampleRace.Delta(SampleRace.DeltaScenarios[0])), () => settings.Profile.Delta)));
        // Radar com carro dos dois lados: dá para ver o desenho inteiro ao posicionar.
        manager.Register(new OverlayDefinition(OverlayIds.Radar, Ghost(OverlayIds.Radar),
            () => new RadarView(Source(() => SampleRace.Radar(SampleRace.RadarScenarios[^1])), () => settings.Profile.Radar,
                () => settings.Profile.Relative), RequiresDriving: true));
        manager.Register(new OverlayDefinition(OverlayIds.Map, Ghost(OverlayIds.Map),
            () => new TrackMapView(Source(() => SampleRace.Map(SampleRace.MapScenarios[0])), () => settings.Profile.Map)));
        manager.Register(new OverlayDefinition(OverlayIds.Sectors, Ghost(OverlayIds.Sectors),
            () => new SectorsView(Source(() => SampleRace.Sectors(SampleRace.SectorsScenarios[0])), () => settings.Profile.Sectors)));
        manager.Start();
        return manager;
    }

    /// <summary><c>PitWallHUD.exe --replay arquivo.pwrec</c> abre direto numa gravação.</summary>
    private static string? ReplayArgument(string[] args)
    {
        var i = Array.IndexOf(args, "--replay");
        return i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1]) ? args[i + 1] : null;
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Fatal(args.ExceptionObject as Exception, "Exceção não tratada (terminando: {IsTerminating})",
                args.IsTerminating);
            Log.CloseAndFlush();
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Exceção não observada numa Task");
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (!_started)
        {
            FailStartup(e.Exception);
            return;
        }
        Log.Error(e.Exception, "Exceção não tratada na interface");
        MessageBox.Show(Loc.Instance["Error.Unexpected"], Loc.Instance["App.Name"],
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
