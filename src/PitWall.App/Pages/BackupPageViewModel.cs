using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>Uma caixa de "Exportar" (o que vai no arquivo).</summary>
public sealed partial class ExportOption(BackupContents part) : ObservableObject
{
    public BackupContents Part { get; } = part;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isOn = true;
}

/// <summary>Uma linha de "Backups recentes", com a confirmação de restaurar.</summary>
public sealed partial class BackupRow : ObservableObject
{
    private readonly Action<BackupRow> _restore;

    public BackupRow(BackupEntry entry, Action<BackupRow> restore)
    {
        Entry = entry;
        _restore = restore;
    }

    public BackupEntry Entry { get; }

    [ObservableProperty] private string _date = "";
    [ObservableProperty] private string _kind = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _size = "";
    [ObservableProperty] private bool _isManual;
    [ObservableProperty] private bool _confirming;

    [RelayCommand]
    private void AskRestore() => Confirming = true;

    [RelayCommand]
    private void CancelRestore() => Confirming = false;

    [RelayCommand]
    private void ConfirmRestore()
    {
        Confirming = false;
        _restore(this);
    }
}

/// <summary>
/// Tela Backup (docs/03 §4, mockup Main.dc.html): exportar .pwhud escolhendo o que vai, importar com prévia do que
/// muda (Mesclar ou Substituir tudo), backup automático e a lista de backups recentes com Restaurar.
/// </summary>
public sealed partial class BackupPageViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly BackupService _backups;
    private readonly ILogger _logger;
    private BackupFile? _pendingFile;
    private string _pendingPath = "";
    private ImportPlan? _plan;

    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _messageIsError;
    [ObservableProperty] private string _lastExportPath = "";
    [ObservableProperty] private bool _hasPending;
    [ObservableProperty] private string _pendingTitle = "";
    [ObservableProperty] private string _pendingInfo = "";
    [ObservableProperty] private IReadOnlyList<string> _pendingLines = [];
    [ObservableProperty] private bool _canApply;
    [ObservableProperty] private string _importModeDescription = "";
    [ObservableProperty] private bool _autoOn;
    [ObservableProperty] private string _folderText = "";
    [ObservableProperty] private bool _hasBackups;

    public BackupPageViewModel(SettingsService settings, BackupService backups, ILogger logger)
    {
        _settings = settings;
        _backups = backups;
        _logger = logger;
        ExportOptions =
        [
            new ExportOption(BackupContents.Layouts),
            new ExportOption(BackupContents.OverlaySettings),
            new ExportOption(BackupContents.Hotkeys),
            new ExportOption(BackupContents.General),
            new ExportOption(BackupContents.Personal),
        ];
        ImportModes = new ChoiceGroup<ImportMode>([(ImportMode.Merge, "Bkp.Merge"), (ImportMode.Replace, "Bkp.Replace")],
            () => _mode, SetMode, k => Loc.Instance[k]);
        Frequency = new ChoiceGroup<AutoBackupFrequency>(
            [(AutoBackupFrequency.OnClose, "Bkp.OnClose"), (AutoBackupFrequency.Daily, "Bkp.Daily"), (AutoBackupFrequency.Weekly, "Bkp.Weekly")],
            () => settings.Settings.Backup.Frequency,
            v => settings.Update(s => s with { Backup = s.Backup with { Frequency = v } }), k => Loc.Instance[k]);

        backups.Changed += (_, _) => RefreshList();
        settings.Changed += (_, _) => RefreshAuto();
        Loc.Instance.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    private ImportMode _mode = ImportMode.Merge;

    public IReadOnlyList<ExportOption> ExportOptions { get; }
    public ChoiceGroup<ImportMode> ImportModes { get; }
    public ChoiceGroup<AutoBackupFrequency> Frequency { get; }
    public ObservableCollection<BackupRow> Recent { get; } = new();

    private BackupContents Contents => ExportOptions.Where(o => o.IsOn).Aggregate(BackupContents.None, (c, o) => c | o.Part);

    [RelayCommand]
    private void ExportAll() => Export(onlyCurrent: false);

    [RelayCommand]
    private void ExportCurrent() => Export(onlyCurrent: true);

    private void Export(bool onlyCurrent)
    {
        if (Contents == BackupContents.None)
        {
            Show(Loc.Instance["Bkp.NothingSelected"], error: true);
            return;
        }
        var baseName = onlyCurrent ? _settings.Profile.Name : "PitWallHUD";
        var dialog = new SaveFileDialog
        {
            Filter = Loc.Instance["Bkp.FileFilter"] + "|*" + BackupArchive.Extension,
            DefaultExt = BackupArchive.Extension,
            FileName = $"{SafeFileName(baseName)}-{DateTime.Now:yyyy-MM-dd}{BackupArchive.Extension}",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            var manifest = _backups.Export(dialog.FileName, Contents, onlyCurrent);
            LastExportPath = dialog.FileName;
            Show(WithLeftOutNewer(Loc.Instance.Format("Bkp.Exported", Path.GetFileName(dialog.FileName)), manifest));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Exportar backup falhou");
            Show(Loc.Instance["Bkp.ExportFailed"], error: true);
        }
    }

    [RelayCommand]
    private void ShowExported()
    {
        if (File.Exists(LastExportPath))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{LastExportPath}\"") { UseShellExecute = true });
    }

    [RelayCommand]
    private void ChooseFile()
    {
        var dialog = new OpenFileDialog { Filter = Loc.Instance["Bkp.FileFilter"] + "|*" + BackupArchive.Extension };
        if (dialog.ShowDialog() == true)
            LoadImport(dialog.FileName);
    }

    /// <summary>Lê o arquivo (escolhido ou arrastado) e mostra a prévia, sem aplicar nada ainda.</summary>
    public void LoadImport(string path)
    {
        try
        {
            _pendingFile = _backups.Read(path);
            _pendingPath = path;
            HasPending = true;
            Message = "";
            BuildPlan();
        }
        catch (Exception ex) when (ex is BackupFormatException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Arquivo de backup inválido: {Path}", path);
            CancelImport();
            Show(Loc.Instance.Format("Bkp.Invalid", Path.GetFileName(path)), error: true);
        }
    }

    [RelayCommand]
    private void ApplyImport()
    {
        if (_pendingFile is null || _plan is null)
            return;
        try
        {
            _backups.Import(_pendingFile, _plan, Path.GetFileName(_pendingPath));
            CancelImport();
            Show(Loc.Instance["Bkp.Imported"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Importar backup falhou");
            Show(Loc.Instance["Bkp.ImportFailed"], error: true);
        }
    }

    [RelayCommand]
    private void CancelImport()
    {
        _pendingFile = null;
        _plan = null;
        HasPending = false;
        PendingLines = [];
    }

    [RelayCommand]
    private void ChangeFolder()
    {
        var dialog = new OpenFolderDialog();
        if (Directory.Exists(_backups.Folder))
            dialog.InitialDirectory = _backups.Folder;
        try
        {
            if (dialog.ShowDialog() == true)
                _settings.Update(s => s with { Backup = s.Backup with { Folder = dialog.FolderName } });
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(ex, "Escolher a pasta de backups falhou");
        }
        RefreshList();
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(_backups.Folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_backups.Folder}\"") { UseShellExecute = true });
    }

    partial void OnAutoOnChanged(bool value)
    {
        if (value != _settings.Settings.Backup.Auto)
            _settings.Update(s => s with { Backup = s.Backup with { Auto = value } });
    }

    /// <summary>Lista e textos ao abrir a tela.</summary>
    public void Refresh()
    {
        var loc = Loc.Instance;
        foreach (var option in ExportOptions)
        {
            option.Label = loc["Bkp.Part." + option.Part];
            option.Description = loc[$"Bkp.Part.{option.Part}.Desc"];
        }
        ImportModes.Sync();
        ImportModeDescription = loc[_mode == ImportMode.Merge ? "Bkp.MergeDesc" : "Bkp.ReplaceDesc"];
        if (HasPending)
            BuildPlan();
        RefreshAuto();
        RefreshList();
    }

    private void RefreshAuto()
    {
        AutoOn = _settings.Settings.Backup.Auto;
        Frequency.Sync();
        FolderText = _backups.Folder;
    }

    private void RefreshList()
    {
        var loc = Loc.Instance;
        Recent.Clear();
        foreach (var entry in _backups.Recent())
        {
            Recent.Add(new BackupRow(entry, Restore)
            {
                Date = entry.CreatedUtc.ToLocalTime().ToString("g", loc.Culture),
                Kind = loc[entry.Kind == BackupKind.Automatic ? "Bkp.Kind.Automatic" : "Bkp.Kind.Manual"],
                Note = entry.Kind switch
                {
                    BackupKind.Automatic => loc["Bkp.Note." + _settings.Settings.Backup.Frequency],
                    BackupKind.BeforeImport => loc.Format("Bkp.Note.BeforeImport", entry.Note ?? ""),
                    BackupKind.BeforeRestore => loc.Format("Bkp.Note.BeforeRestore", entry.Note ?? ""),
                    BackupKind.BeforeReset => loc["Bkp.Note.BeforeReset"],
                    BackupKind.BeforePack => loc.Format("Bkp.Note.BeforePack",
                        entry.Note is { } pack ? loc["Onb.Pack." + pack] : ""),
                    BackupKind.BeforeScreen => loc.Format("Bkp.Note.BeforeScreen", entry.Note ?? ""),
                    _ => loc["Bkp.Note.Export"],
                },
                Size = Math.Max(1, (int)Math.Round(entry.SizeBytes / 1024.0)) + " KB",
                IsManual = entry.Kind != BackupKind.Automatic,
            });
        }
        HasBackups = Recent.Count > 0;
    }

    private void Restore(BackupRow row)
    {
        try
        {
            var plan = _backups.Restore(row.Entry);
            Show(string.Join(" ", new[] { Loc.Instance.Format("Bkp.Restored", row.Date) }.Concat(KeptNewerLines(plan))));
        }
        catch (Exception ex) when (ex is BackupFormatException or IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Restaurar backup falhou: {Path}", row.Entry.Path);
            Show(Loc.Instance["Bkp.RestoreFailed"], error: true);
        }
    }

    private void SetMode(ImportMode mode)
    {
        _mode = mode;
        Refresh();
    }

    /// <summary>A prévia do que a importação vai mudar (docs/03 §4: mostrar antes de aplicar).</summary>
    private void BuildPlan()
    {
        if (_pendingFile is null)
            return;
        var loc = Loc.Instance;
        var file = _pendingFile;
        var plan = _plan = _backups.Plan(file, _mode);
        PendingTitle = Path.GetFileName(_pendingPath);
        var parts = ExportOptions.Select(o => o.Part)
            .Where(p => file.Manifest.Contents.HasFlag(p))
            .Select(p => loc["Bkp.Part." + p].ToLower(loc.Culture));
        PendingInfo = loc.Format("Bkp.FileInfo", file.Manifest.CreatedUtc.ToLocalTime().ToString("g", loc.Culture),
            file.Manifest.AppVersion, string.Join(", ", parts));

        var lines = new List<string>();
        if (plan.Removed.Count > 0)
            lines.Add(loc.Format("Bkp.Plan.Removed", string.Join(", ", plan.Removed)));
        if (plan.Added.Count > 0)
            lines.Add(loc.Format("Bkp.Plan.Added", string.Join(", ", plan.Added.Select(a => a.Profile.Name))));
        if (plan.Added.Any(a => a.Renamed))
            lines.Add(loc.Format("Bkp.Plan.Renamed", string.Join(", ", plan.Added.Where(a => a.Renamed).Select(a => $"{a.SourceName} → {a.Profile.Name}"))));
        if (plan.ReplacesGeneral)
            lines.Add(loc["Bkp.Plan.General"]);
        if (plan.ReplacesPersonal)
            lines.Add(loc.Format("Bkp.Plan.Personal", file.Settings?.UserName is { Length: > 0 } n ? n : "—"));
        lines.AddRange(KeptNewerLines(plan));
        if (plan.ActiveProfile is { } active)
            lines.Add(loc.Format("Bkp.Plan.Active", active));
        if (!plan.ChangesAnything)
            lines.Add(loc["Bkp.Plan.Nothing"]);
        PendingLines = lines;
        CanApply = plan.ChangesAnything;
    }

    /// <summary>O que fica como está por ser de uma versão mais nova do app (L.29, revisão 1): na prévia e ao restaurar.</summary>
    private static IEnumerable<string> KeptNewerLines(ImportPlan plan)
    {
        if (plan.KeptNewer.Count > 0)
            yield return Loc.Instance.Format("Bkp.Plan.KeptNewer", string.Join(", ", plan.KeptNewer));
        if (plan.KeepsNewerSettings)
            yield return Loc.Instance["Bkp.Plan.KeptNewerSettings"];
    }

    /// <summary>O aviso de exportado, com o que ficou de fora do arquivo por ser de uma versão mais nova (L.29).</summary>
    private static string WithLeftOutNewer(string text, BackupManifest manifest)
    {
        var loc = Loc.Instance;
        var left = manifest.LeftOutNewerProfiles.ToList();
        if (manifest.LeftOutNewerSettings)
            left.Add(loc["Bkp.Part.General"].ToLower(loc.Culture));
        return left.Count == 0 ? text : text + " " + loc.Format("Bkp.LeftOutNewer", string.Join(", ", left));
    }

    private void Show(string text, bool error = false)
    {
        Message = text;
        MessageIsError = error;
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
        return safe.Length > 0 ? safe : "PitWallHUD";
    }
}
