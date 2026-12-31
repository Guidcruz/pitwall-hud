using System.IO.Compression;
using System.Text.Json;

namespace PitWall.Settings.Backups;

/// <summary>O que vai num arquivo .pwhud (Backup › Exportar, docs/03 §4).</summary>
[Flags]
public enum BackupContents
{
    None = 0,

    /// <summary>Perfis e layouts: os perfis, a posição e a escala de cada overlay e a troca automática por carro.</summary>
    Layouts = 1,

    /// <summary>Colunas, formatos, cores e regras de cada overlay (ligado, "mostrar em", opacidade, regras automáticas).</summary>
    OverlaySettings = 2,

    Hotkeys = 4,

    /// <summary>Configurações gerais (settings.json), sem os dados pessoais.</summary>
    General = 8,

    /// <summary>Dados pessoais: o nome da introdução. Desligado para compartilhar um layout.</summary>
    Personal = 16,

    ProfileParts = Layouts | OverlaySettings | Hotkeys,
    All = Layouts | OverlaySettings | Hotkeys | General | Personal,
}

/// <summary>Por que o backup foi criado (aparece em "Backups recentes").</summary>
public enum BackupKind
{
    /// <summary>Exportado pela pessoa para um arquivo.</summary>
    Export,

    /// <summary>Backup automático.</summary>
    Automatic,

    /// <summary>Estado de antes de importar um arquivo.</summary>
    BeforeImport,

    /// <summary>Estado de antes de restaurar um backup.</summary>
    BeforeRestore,

    /// <summary>Estado de antes de Configurações › Restaurar padrões.</summary>
    BeforeReset,

    /// <summary>
    /// Estado de antes de a introdução revista entrar no Completo ou sair dele (L.16): a configuração dos overlays muda
    /// toda. A nota é o pacote escolhido ("Complete").
    /// </summary>
    BeforePack,

    /// <summary>
    /// Estado de antes do "Trazer todos para esta tela" (L.20): as posições de todos os overlays mudam. A nota é o
    /// número da tela de destino ("2").
    /// </summary>
    BeforeScreen,
}

/// <summary>Cabeçalho do .pwhud (manifest.json).</summary>
public sealed record BackupManifest
{
    public const string FormatName = "pitwall-hud-backup";
    public const int CurrentSchemaVersion = 1;

    public string Format { get; init; } = FormatName;
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string AppVersion { get; init; } = "";
    public DateTime CreatedUtc { get; init; }
    public BackupKind Kind { get; init; }

    /// <summary>Detalhe para a lista, ex.: o nome do arquivo importado.</summary>
    public string? Note { get; init; }

    public BackupContents Contents { get; init; }
    public IReadOnlyList<string> Profiles { get; init; } = [];
    public string? ActiveProfile { get; init; }

    /// <summary>
    /// Perfis de uma versão mais nova do app que estavam na pasta e ficaram de fora do arquivo (L.29): continuam no disco.
    /// </summary>
    public IReadOnlyList<string> LeftOutNewerProfiles { get; init; } = [];

    /// <summary>O settings.json era de uma versão mais nova do app e ficou de fora do arquivo (L.29).</summary>
    public bool LeftOutNewerSettings { get; init; }
}

/// <summary>Um .pwhud lido: cabeçalho, perfis e configurações (nulas se o arquivo não trouxe).</summary>
public sealed record BackupFile(BackupManifest Manifest, IReadOnlyList<Profile> Profiles, AppSettings? Settings);

/// <summary>O arquivo não é um .pwhud válido (ou é de uma versão mais nova do app).</summary>
public sealed class BackupFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Formato .pwhud (docs/03 §4): um zip com manifest.json, settings.json (configurações gerais e/ou dados pessoais) e
/// profiles/N.json. O que não foi escolhido na exportação sai como padrão, para o arquivo servir para compartilhar
/// um layout sem levar o resto.
/// </summary>
public static class BackupArchive
{
    public const string Extension = ".pwhud";

    private const string ManifestEntry = "manifest.json";
    private const string SettingsEntry = "settings.json";
    private const string ProfilesFolder = "profiles/";

    /// <summary>
    /// Monta e grava o arquivo com só o que <paramref name="contents"/> pede. Perfis e configurações de uma versão mais
    /// nova do app (lidos só em memória, L.29) ficam de fora, com os nomes no manifesto: esta versão não sabe guardá-los
    /// sem rebaixar, e eles continuam no disco, que ela nunca regrava sem cópia. Assim todo backup feito por esta versão
    /// é restaurável por ela (revisão 1 da L.29).
    /// </summary>
    public static BackupManifest Write(string path, BackupContents contents, BackupKind kind, string? note, string appVersion,
        IReadOnlyList<Profile> profiles, AppSettings settings, DateTime nowUtc)
    {
        var withProfiles = (contents & BackupContents.ProfileParts) != 0;
        var included = withProfiles
            ? profiles.Where(p => !SettingsMigrator.IsNewer(p)).Select(p => StripProfile(p, contents)).ToList()
            : [];
        var withSettings = (contents & (BackupContents.General | BackupContents.Personal)) != 0;
        var newerSettings = withSettings && SettingsMigrator.IsNewer(settings);
        var manifest = new BackupManifest
        {
            AppVersion = appVersion,
            CreatedUtc = nowUtc,
            Kind = kind,
            Note = note,
            Contents = contents,
            Profiles = included.Select(p => p.Name).ToList(),
            ActiveProfile = included.Any(p => p.Name == settings.ActiveProfile) ? settings.ActiveProfile : included.FirstOrDefault()?.Name,
            LeftOutNewerProfiles = withProfiles ? profiles.Where(SettingsMigrator.IsNewer).Select(p => p.Name).ToList() : [],
            LeftOutNewerSettings = newerSettings,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            Add(zip, ManifestEntry, manifest);
            if (withSettings && !newerSettings)
                Add(zip, SettingsEntry, StripSettings(settings, contents));
            for (var i = 0; i < included.Count; i++)
                Add(zip, $"{ProfilesFolder}{i + 1}.json", included[i]);
        }
        File.Move(temp, path, overwrite: true);
        return manifest;
    }

    /// <summary>Lê e valida um .pwhud. Perfis e configurações passam pelo migrador, como os arquivos da pasta.</summary>
    public static BackupFile Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifest = Load<BackupManifest>(zip, ManifestEntry)
                           ?? throw new BackupFormatException("Sem manifest.json.");
            if (manifest.Format != BackupManifest.FormatName)
                throw new BackupFormatException("Não é um backup do PitWall HUD.");
            if (manifest.SchemaVersion > BackupManifest.CurrentSchemaVersion)
                throw new BackupFormatException("Backup de uma versão mais nova do app.");

            var profiles = zip.Entries
                .Where(e => e.FullName.StartsWith(ProfilesFolder, StringComparison.Ordinal) && e.FullName.EndsWith(".json", StringComparison.Ordinal))
                .OrderBy(e => int.TryParse(Path.GetFileNameWithoutExtension(e.Name), out var n) ? n : int.MaxValue)
                .Select(e => Load<Profile>(zip, e.FullName))
                .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name))
                .Select(p => p!)
                .ToList();
            var settings = Load<AppSettings>(zip, SettingsEntry);
            // Perfil ou configurações de uma versão mais nova dentro do arquivo (L.29, decisão 2 da auditoria de 23/11): é
            // um backup feito por uma versão mais nova do app (esta nunca os põe no arquivo, Write). O manifesto pode ser
            // da mesma versão e o perfil não; importar gravaria o perfil rebaixado, e o arquivo inteiro é recusado.
            if (profiles.Any(SettingsMigrator.IsNewer) || (settings is not null && SettingsMigrator.IsNewer(settings)))
                throw new BackupFormatException("Backup de uma versão mais nova do app.");
            return new BackupFile(manifest,
                profiles.Select(p => SettingsMigrator.Migrate(p) with { Name = p.Name.Trim() }).ToList(),
                settings is null ? null : SettingsMigrator.Migrate(settings));
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or NotSupportedException)
        {
            throw new BackupFormatException("Arquivo danificado ou de outro formato.", ex);
        }
    }

    /// <summary>Só o cabeçalho (para a lista de backups, sem ler os perfis).</summary>
    public static BackupManifest? ReadManifest(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifest = Load<BackupManifest>(zip, ManifestEntry);
            return manifest?.Format == BackupManifest.FormatName ? manifest : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>O perfil com só as partes escolhidas; as outras voltam ao padrão.</summary>
    public static Profile StripProfile(Profile profile, BackupContents contents)
    {
        var layouts = contents.HasFlag(BackupContents.Layouts);
        var overlaySettings = contents.HasFlag(BackupContents.OverlaySettings);
        var defaults = Profile.CreateDefault(profile.Name);
        var overlays = OverlayIds.WithParts.ToDictionary(id => id, id =>
        {
            var mine = profile.Overlay(id);
            var rules = overlaySettings ? mine : defaults.Overlay(id);
            return new OverlayConfig(rules.Enabled, rules.ShowIn, layouts ? mine.Scale : 1.0, rules.OpacityOverride,
                layouts ? mine.Placement : null);
        });
        var result = overlaySettings ? profile : defaults with
        {
            SchemaVersion = profile.SchemaVersion,
            Hotkeys = profile.Hotkeys,
            AutoSwitchCars = profile.AutoSwitchCars,
        };
        return result with
        {
            Overlays = overlays,
            Hotkeys = contents.HasFlag(BackupContents.Hotkeys) ? profile.Hotkeys : new HotkeySettings(),
            AutoSwitchCars = layouts ? profile.AutoSwitchCars : [],
            LastUsedUtc = null,
        };
    }

    /// <summary>Configurações com só o que foi escolhido: as gerais e/ou o nome.</summary>
    public static AppSettings StripSettings(AppSettings settings, BackupContents contents)
    {
        var result = contents.HasFlag(BackupContents.General) ? settings : new AppSettings { ActiveProfile = settings.ActiveProfile };
        return result with
        {
            UserName = contents.HasFlag(BackupContents.Personal) ? settings.UserName : "",
            OnboardingDone = true,
        };
    }

    private static void Add<T>(ZipArchive zip, string name, T value)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        JsonSerializer.Serialize(stream, value, JsonStore.Options);
    }

    private static T? Load<T>(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        if (entry is null)
            return default;
        using var stream = entry.Open();
        return JsonSerializer.Deserialize<T>(stream, JsonStore.Options);
    }
}
