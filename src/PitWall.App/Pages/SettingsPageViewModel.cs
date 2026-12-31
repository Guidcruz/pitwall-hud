using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Core.Formatting;
using PitWall.Overlays.Hosting;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;
using PitWall.UI.Theme;

namespace PitWall.App.Pages;

/// <summary>
/// Tela Configurações (docs/03 §2, redesenho de 2026-11-18, L.23): o mesmo esqueleto das telas de configurar, com o trilho
/// de seções com resumo (252 px) e uma seção aberta por vez, sem grupos recolhíveis. Cada seção tem o "?" com a explicação
/// dela. Cada mudança é gravada na hora e aplicada sem reiniciar (menos a aceleração por GPU, que vale ao reabrir).
/// </summary>
public sealed partial class SettingsPageViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly BackupService _backups;
    private readonly OverlayScreenService _screens;
    private readonly CultureInfo _windowsUiCulture;
    private readonly ILogger _logger;
    private ConfigSection? _current;
    private bool _loading;

    [ObservableProperty] private AppTheme _theme;
    [ObservableProperty] private AccentColor _accent;
    [ObservableProperty] private WindowSizePreset _windowSize;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private bool _hideWhenNoGame;
    [ObservableProperty] private AppLanguage _language;
    [ObservableProperty] private TemperatureUnit _temperature;
    [ObservableProperty] private SpeedUnit _speed;
    [ObservableProperty] private FuelUnit _fuel;
    [ObservableProperty] private int _tableRefreshHz;
    [ObservableProperty] private bool _gpuAcceleration;
    [ObservableProperty] private bool _lowCpu;
    [ObservableProperty] private bool _notifyUpdates;
    [ObservableProperty] private bool _notifyBackup;
    [ObservableProperty] private bool _confirmingReset;
    [ObservableProperty] private string _resetMessage = "";
    [ObservableProperty] private string _bringAllMessage = "";

    /// <summary>A seção aberta: a chave (<see cref="SettingsSummaries.Keys"/>), o título e a explicação do "?".</summary>
    [ObservableProperty] private string _currentKey = "";
    [ObservableProperty] private string _currentTitle = "";
    [ObservableProperty] private string _currentHelp = "";

    /// <summary>"Ajuda: Tela dos overlays", o nome do "?" para o leitor de tela.</summary>
    [ObservableProperty] private string _helpName = "";
    [ObservableProperty] private bool _isHelpOpen;

    public SettingsPageViewModel(SettingsService settings, BackupService backups, OverlayScreenService screens,
        CultureInfo windowsUiCulture, ILogger logger)
    {
        _settings = settings;
        _backups = backups;
        _screens = screens;
        _windowsUiCulture = windowsUiCulture;
        _logger = logger;
        Screens = new ScreenPickerViewModel(screens, ScreenPickerViewModel.SettingsThumbWidth, ScreenPickerViewModel.SettingsThumbHeight);
        Screens.Chosen += (_, _) => BringAllMessage = "";
        Screens.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ScreenPickerViewModel.RailSummary))
                RefreshSections();
        };

        Sections =
        [
            Section(SettingsSummaries.Appearance, "Settings.Appearance", () => SettingsSummaries.AppearanceOf(Theme, Accent, WindowSize)),
            Section(SettingsSummaries.Screens, "Screen.Group", () => Screens.RailSummary),
            Section(SettingsSummaries.Startup, "Settings.Startup", () => SettingsSummaries.StartupOf(_settings.Settings.Startup)),
            Section(SettingsSummaries.Language, "Settings.LanguageRegion", () => SettingsSummaries.LanguageOf(Language, Resolved())),
            Section(SettingsSummaries.Units, "Settings.Units", () => SettingsSummaries.UnitsOf(_settings.Settings.Units)),
            Section(SettingsSummaries.Performance, "Settings.Performance",
                () => SettingsSummaries.PerformanceOf(_settings.Settings.Performance)),
            Section(SettingsSummaries.Notifications, "Settings.Notifications",
                () => SettingsSummaries.NotificationsOf(_settings.Settings.Notifications)),
            Section(SettingsSummaries.Data, "Settings.Data", () => SettingsSummaries.DataOf(DataFolder)),
        ];
        Load();
        // Ao entrar, a primeira seção (como nas telas de configurar, L.22); depois, a última aberta enquanto o app está aberto
        // (esta tela vive o tempo todo).
        Select(Sections[0]);
        settings.Changed += (_, _) => Load();
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            Screens.Relabel();
            RaiseSummaries();
        };
    }

    /// <summary>O trilho: as 8 seções na ordem de docs/03 §2, com o resumo de uma linha.</summary>
    public ObservableCollection<ConfigSection> Sections { get; }

    /// <summary>Configurações › Tela dos overlays (L.20): a escolha em cartões, a frase "Agora" e a miniatura grande.</summary>
    public ScreenPickerViewModel Screens { get; }

    /// <summary>Abre uma seção pela chave ("screens" etc.).</summary>
    public void Select(string key)
    {
        if (Sections.FirstOrDefault(s => s.Key == key) is { } section)
            Select(section);
    }

    private ConfigSection Section(string key, string titleKey, Func<string> summary) =>
        new(key, titleKey, summary, Select);

    private void Select(ConfigSection section)
    {
        _current = section;
        foreach (var s in Sections)
            s.Sync(s == section);
        CurrentKey = section.Key;
        // O "?" é da seção: abrir outra fecha a explicação.
        IsHelpOpen = false;
        ConfirmingReset = false;
        RefreshCurrent();
    }

    private void RefreshCurrent()
    {
        if (_current is not { } section)
            return;
        var loc = Loc.Instance;
        CurrentTitle = section.Title;
        CurrentHelp = loc["Settings.Help." + section.Key];
        HelpName = loc.Format("Settings.HelpName", section.Title);
    }

    private void RefreshSections()
    {
        foreach (var section in Sections)
            section.Refresh(0);
        RefreshCurrent();
    }

    /// <summary>
    /// "Trazer todos para esta tela": os overlays vão para a tela que vale agora (a escolhida ou a do jogo), cada um à
    /// mesma distância da borda mais perto (os do meio, com o mesmo centro relativo), depois de um backup (também na
    /// versão gratuita). Sem backup, nada muda.
    /// </summary>
    [RelayCommand]
    private void BringAll()
    {
        var screens = _screens.Screens();
        var target = _screens.Target(screens);
        var number = ScreenList.NumberOf(target, screens);
        BringAllMessage = _screens.BringAllTo(target) == BringAllResult.Moved
            ? Loc.Instance.Format("Screen.BringDone", number)
            : Loc.Instance["Screen.BringFailed"];
        Screens.Refresh();
    }

    public string DataFolder => _settings.Paths.Root;

    /// <summary>
    /// As taxas de atualização em uso, com o texto que o rodapé do menu lateral tinha: "Atualização: 60 Hz (inputs) /
    /// 10 Hz (tabelas)". Saíram do menu no redesenho (decisão de 2026-11-18).
    /// </summary>
    public string Rates
    {
        get
        {
            var perf = _settings.Settings.Performance;
            return Loc.Instance.Format("Nav.Rates", perf.InputsHz(_settings.Profile.Inputs.RefreshHz), perf.TableHz(0));
        }
    }

    /// <summary>"Detectado pelo Windows: Português" quando o idioma é automático.</summary>
    public string LanguageDescription => Language == AppLanguage.Auto
        ? Loc.Instance.Format("Settings.DetectedLanguage", SettingsSummaries.LanguageName(Resolved()))
        : Loc.Instance["Settings.LanguageManual"];

    [RelayCommand]
    private void OpenDataFolder()
    {
        Directory.CreateDirectory(DataFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{DataFolder}\"") { UseShellExecute = true });
    }

    [RelayCommand]
    private void AskReset()
    {
        ResetMessage = "";
        ConfirmingReset = true;
    }

    [RelayCommand]
    private void CancelReset() => ConfirmingReset = false;

    [RelayCommand]
    private void ConfirmReset()
    {
        ConfirmingReset = false;
        try
        {
            var backup = _backups.Snapshot(BackupKind.BeforeReset);
            _settings.RestoreDefaults();
            _logger.LogInformation("Padrões restaurados; backup em {Backup}", backup);
            ResetMessage = Loc.Instance["Settings.ResetDone"];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Não deu para restaurar os padrões");
            ResetMessage = Loc.Instance["Settings.ResetFailed"];
        }
    }

    private void Load()
    {
        _loading = true;
        var s = _settings.Settings;
        Theme = s.Theme;
        Accent = s.Accent;
        WindowSize = s.WindowSize;
        StartWithWindows = s.Startup.StartWithWindows;
        StartMinimized = s.Startup.StartMinimized;
        CloseToTray = s.Startup.CloseToTray;
        HideWhenNoGame = s.Startup.HideWhenNoGame;
        Language = s.Language;
        Temperature = s.Units.Temperature;
        Speed = s.Units.Speed;
        Fuel = s.Units.Fuel;
        TableRefreshHz = s.Performance.TableRefreshHz;
        GpuAcceleration = s.Performance.GpuAcceleration;
        LowCpu = s.Performance.LowCpu;
        NotifyUpdates = s.Notifications.Updates;
        NotifyBackup = s.Notifications.BackupCreated;
        _loading = false;
        RaiseSummaries();
    }

    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (_loading)
            return;
        _settings.Update(change);
    }

    /// <summary>O app aplica na janela quando a configuração muda (App.xaml.cs).</summary>
    partial void OnWindowSizeChanged(WindowSizePreset value) => Save(s => s with { WindowSize = value });

    partial void OnThemeChanged(AppTheme value)
    {
        ThemeManager.SetTheme(value);
        Save(s => s with { Theme = value });
    }

    /// <summary>As 5 cores do acento são de todos (GR-020).</summary>
    partial void OnAccentChanged(AccentColor value)
    {
        ThemeManager.SetAccent(value);
        Save(s => s with { Accent = value });
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
            return;
        try
        {
            StartupRegistration.Apply(value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _logger.LogWarning(ex, "Não deu para mudar a inicialização com o Windows");
        }
        Save(s => s with { Startup = s.Startup with { StartWithWindows = value } });
    }

    partial void OnStartMinimizedChanged(bool value) => Save(s => s with { Startup = s.Startup with { StartMinimized = value } });

    partial void OnCloseToTrayChanged(bool value) => Save(s => s with { Startup = s.Startup with { CloseToTray = value } });

    partial void OnHideWhenNoGameChanged(bool value) => Save(s => s with { Startup = s.Startup with { HideWhenNoGame = value } });

    partial void OnLanguageChanged(AppLanguage value)
    {
        if (!_loading)
            Loc.Instance.SetCulture(LanguageResolver.Resolve(value, _windowsUiCulture));
        Save(s => s with { Language = value });
    }

    partial void OnTemperatureChanged(TemperatureUnit value) => Save(s => s with { Units = s.Units with { Temperature = value } });

    partial void OnSpeedChanged(SpeedUnit value) => Save(s => s with { Units = s.Units with { Speed = value } });

    partial void OnFuelChanged(FuelUnit value) => Save(s => s with { Units = s.Units with { Fuel = value } });

    partial void OnTableRefreshHzChanged(int value) =>
        Save(s => s with { Performance = s.Performance with { TableRefreshHz = value } });

    partial void OnGpuAccelerationChanged(bool value) =>
        Save(s => s with { Performance = s.Performance with { GpuAcceleration = value } });

    partial void OnLowCpuChanged(bool value) => Save(s => s with { Performance = s.Performance with { LowCpu = value } });

    partial void OnNotifyUpdatesChanged(bool value) =>
        Save(s => s with { Notifications = s.Notifications with { Updates = value } });

    partial void OnNotifyBackupChanged(bool value) =>
        Save(s => s with { Notifications = s.Notifications with { BackupCreated = value } });

    /// <summary>Os resumos do trilho, as taxas e o idioma detectado (o idioma ou uma configuração mudou).</summary>
    private void RaiseSummaries()
    {
        RefreshSections();
        OnPropertyChanged(nameof(Rates));
        OnPropertyChanged(nameof(LanguageDescription));
    }

    private CultureInfo Resolved() => LanguageResolver.Resolve(Language, _windowsUiCulture);
}
