using System.Globalization;

namespace PitWall.Settings.Backups;

/// <summary>Frequência do backup automático (docs/03 §4).</summary>
public enum AutoBackupFrequency { OnClose, Daily, Weekly }

/// <summary>Backup › Backup automático. A pasta pode ser uma pasta sincronizada.</summary>
public sealed record BackupSettings
{
    public bool Auto { get; init; }
    public AutoBackupFrequency Frequency { get; init; } = AutoBackupFrequency.OnClose;

    /// <summary>Nulo = Documentos\PitWallHUD\backups.</summary>
    public string? Folder { get; init; }
}

/// <summary>Um backup da lista "Backups recentes".</summary>
public sealed record BackupEntry(string Path, DateTime CreatedUtc, BackupKind Kind, string? Note, long SizeBytes);

/// <summary>
/// A pasta dos backups do app: cria com nome padronizado, lista os recentes e mantém só os últimos 10. Só mexe nos
/// arquivos que o próprio app criou (pitwallhud-*.pwhud), porque a pasta pode ser uma pasta compartilhada.
/// </summary>
public static class BackupFolder
{
    public const int Keep = 10;
    private const string Prefix = "pitwallhud-";

    /// <summary>Caminho de um backup novo: pitwallhud-20261009-154200-auto.pwhud.</summary>
    public static string NewPath(string folder, BackupKind kind, DateTime nowLocal)
    {
        var tag = kind switch
        {
            BackupKind.Automatic => "auto",
            BackupKind.BeforeImport => "antes-de-importar",
            BackupKind.BeforeRestore => "antes-de-restaurar",
            BackupKind.BeforeReset => "antes-dos-padroes",
            BackupKind.BeforePack => "antes-do-pacote",
            BackupKind.BeforeScreen => "antes-da-tela",
            _ => "manual",
        };
        var path = Path.Combine(folder, $"{Prefix}{nowLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{tag}{BackupArchive.Extension}");
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{Prefix}{nowLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{tag}-{n}{BackupArchive.Extension}");
        return path;
    }

    /// <summary>Backups do app na pasta, do mais novo para o mais antigo (arquivos ilegíveis ficam de fora).</summary>
    public static IReadOnlyList<BackupEntry> List(string folder)
    {
        if (!Directory.Exists(folder))
            return [];
        return Directory.EnumerateFiles(folder, Prefix + "*" + BackupArchive.Extension)
            .Select(path => BackupArchive.ReadManifest(path) is { } m
                ? new BackupEntry(path, m.CreatedUtc, m.Kind, m.Note, new FileInfo(path).Length)
                : null)
            .OfType<BackupEntry>()
            .OrderByDescending(e => e.CreatedUtc)
            .ToList();
    }

    /// <summary>Apaga os backups do app além dos <see cref="Keep"/> mais novos.</summary>
    public static void Prune(string folder)
    {
        foreach (var old in List(folder).Skip(Keep))
        {
            try
            {
                File.Delete(old.Path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Sincronizando ou aberto: fica para a próxima.
            }
        }
    }

    /// <summary>
    /// Está na hora do backup automático? Ao fechar: sempre que o app fecha. Diário/semanal: ao abrir ou fechar, se o
    /// último automático tem mais de 1 ou 7 dias.
    /// </summary>
    public static bool IsAutoDue(BackupSettings settings, DateTime? lastAutoUtc, DateTime nowUtc, bool closing) =>
        settings.Auto && settings.Frequency switch
        {
            AutoBackupFrequency.OnClose => closing,
            AutoBackupFrequency.Daily => lastAutoUtc is not { } d || nowUtc - d >= TimeSpan.FromDays(1),
            _ => lastAutoUtc is not { } w || nowUtc - w >= TimeSpan.FromDays(7),
        };
}
