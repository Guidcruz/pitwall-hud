namespace PitWall.Settings;

/// <summary>Pastas de dados do app (docs/01 §Persistência).</summary>
public sealed class AppPaths
{
    public AppPaths(string root, string? cache = null)
    {
        Root = root;
        Cache = cache ?? Path.Combine(root, "cache");
    }

    /// <summary>
    /// Documents\PitWallHUD do usuário atual. Para testes de desenvolvimento, <c>PITWALL_DATA_DIR</c> aponta para outra
    /// pasta (assim um teste não mexe nos perfis de verdade).
    /// </summary>
    public static AppPaths Default { get; } = For(Environment.GetEnvironmentVariable("PITWALL_DATA_DIR"));

    /// <summary>
    /// As pastas para o valor de <c>PITWALL_DATA_DIR</c> (recebido aqui, para os testes não dependerem do ambiente):
    /// vazio ou nulo, Documentos\PitWallHUD com o cache em %LOCALAPPDATA%; senão, tudo na pasta indicada.
    /// </summary>
    public static AppPaths For(string? dataDir) =>
        dataDir is { Length: > 0 }
            ? new AppPaths(dataDir)
            : new AppPaths(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PitWallHUD"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PitWallHUD"));

    /// <summary>A pasta padrão (Documentos\PitWallHUD)? Com <c>PITWALL_DATA_DIR</c>, não.</summary>
    public bool IsDefault => Path.GetFullPath(Root).Equals(Path.GetFullPath(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PitWallHUD")), StringComparison.OrdinalIgnoreCase);

    public string Root { get; }

    /// <summary>
    /// O que não é configuração nem precisa de backup (instaladores baixados): em %LOCALAPPDATA%\PitWallHUD, fora de
    /// Documentos, que muitas vezes está no OneDrive.
    /// </summary>
    public string Cache { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string Profiles => Path.Combine(Root, "profiles");
    public string Data => Path.Combine(Root, "data");
    public string Backups => Path.Combine(Root, "backups");
    public string Logs => Path.Combine(Root, "logs");
    public string Recordings => Path.Combine(Root, "recordings");
    public string Updates => Path.Combine(Cache, "updates");
}
