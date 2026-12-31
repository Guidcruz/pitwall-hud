using System.IO;
using Microsoft.Extensions.Logging;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Services;

/// <summary>
/// Backups do app (docs/03 §4): exportar, ler e importar .pwhud, restaurar um backup recente e o backup automático
/// (desligado de fábrica). Antes de importar, restaurar ou voltar aos padrões, sempre grava o estado atual na pasta de backups.
/// </summary>
public sealed class BackupService
{
    private readonly SettingsService _settings;
    private readonly string _appVersion;
    private readonly ILogger _logger;

    public BackupService(SettingsService settings, string appVersion, ILogger logger)
    {
        _settings = settings;
        _appVersion = appVersion;
        _logger = logger;
    }

    /// <summary>Pasta dos backups: a escolhida em Backup automático ou Documentos\PitWallHUD\backups.</summary>
    public string Folder => _settings.Settings.Backup.Folder is { Length: > 0 } folder ? folder : _settings.Paths.Backups;

    /// <summary>A lista de backups mudou (um novo, uma restauração).</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<BackupEntry> Recent() => BackupFolder.List(Folder);

    /// <summary>Backup › Exportar: todos os perfis ou só o atual, com o que foi marcado.</summary>
    public BackupManifest Export(string path, BackupContents contents, bool onlyCurrentProfile)
    {
        var profiles = onlyCurrentProfile ? [_settings.Profile] : _settings.Profiles.All();
        var manifest = BackupArchive.Write(path, contents, BackupKind.Export, null, _appVersion, profiles, _settings.Settings,
            DateTime.UtcNow);
        _logger.LogInformation("Backup exportado em {Path} ({Contents})", path, contents);
        return manifest;
    }

    /// <summary>Grava o estado atual inteiro na pasta de backups e mantém os últimos 10. Devolve o arquivo.</summary>
    public string Snapshot(BackupKind kind, string? note = null)
    {
        var path = BackupFolder.NewPath(Folder, kind, DateTime.Now);
        BackupArchive.Write(path, BackupContents.All, kind, note, _appVersion, _settings.Profiles.All(), _settings.Settings,
            DateTime.UtcNow);
        BackupFolder.Prune(Folder);
        _logger.LogInformation("Backup {Kind} em {Path}", kind, path);
        Changed?.Invoke(this, EventArgs.Empty);
        return path;
    }

    /// <summary>
    /// Introdução revista: antes de entrar no Completo ou sair dele (a configuração dos overlays muda toda), grava o estado
    /// atual, como o "Restaurar padrões" (decisão do Guilherme de 2026-11-16). Vale na versão gratuita, como o dele.
    /// Devolve o arquivo, ou nulo quando o pacote não troca a configuração.
    /// </summary>
    public string? SnapshotBeforePack(OverlayPack pack) =>
        OverlayPacks.ChangesSettings(_settings.Profile, pack) ? Snapshot(BackupKind.BeforePack, pack.ToString()) : null;

    public BackupFile Read(string path) => BackupArchive.Read(path);

    public ImportPlan Plan(BackupFile file, ImportMode mode) =>
        ImportPlanner.Plan(file, _settings.Profiles.All(), mode, Loc.Instance["Bkp.ImportedSuffix"], _settings.Settings);

    /// <summary>Importa depois de guardar o estado atual. Devolve o backup de segurança.</summary>
    public string Import(BackupFile file, ImportPlan plan, string sourceName)
    {
        var safety = Snapshot(BackupKind.BeforeImport, sourceName);
        _settings.ApplyImport(file, plan);
        _logger.LogInformation("Importado {Source} ({Mode}): {Added} perfis, {Removed} removidos", sourceName, plan.Mode,
            plan.Added.Count, plan.Removed.Count);
        return safety;
    }

    /// <summary>
    /// Volta para um backup recente (substitui tudo) depois de guardar o estado atual. Devolve o que foi aplicado: os
    /// perfis e configurações de uma versão mais nova ficam como estão (<see cref="ImportPlan.KeptNewer"/>, L.29).
    /// </summary>
    public ImportPlan Restore(BackupEntry entry)
    {
        var file = Read(entry.Path);
        var plan = Plan(file, ImportMode.Replace);
        var safety = Snapshot(BackupKind.BeforeRestore, entry.CreatedUtc.ToLocalTime().ToString("g", Loc.Instance.Culture));
        _settings.ApplyImport(file, plan);
        _logger.LogInformation("Backup restaurado: {Path} (o de segurança: {Safety}; de versão mais nova, ficaram: {Kept})",
            entry.Path, safety, plan.KeptNewer.Count + (plan.KeepsNewerSettings ? 1 : 0));
        return plan;
    }

    /// <summary>Backup automático, ao abrir e ao fechar o app, conforme a frequência.</summary>
    public void RunAutomaticIfDue(bool closing)
    {
        var settings = _settings.Settings.Backup;
        try
        {
            var last = Recent().FirstOrDefault(e => e.Kind == BackupKind.Automatic)?.CreatedUtc;
            if (BackupFolder.IsAutoDue(settings, last, DateTime.UtcNow, closing))
                Snapshot(BackupKind.Automatic);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Backup automático não deu certo em {Folder}", Folder);
        }
    }
}
