namespace PitWall.Settings;

/// <summary>
/// Onde as configurações moram em disco e como são lidas e gravadas. Três proteções da L.29 (decisões 2 e 5 da auditoria
/// de 23/11): um arquivo de versão mais nova que a do app é lido como der e nunca gravado por cima sem uma cópia; um
/// arquivo de versão antiga tem uma cópia guardada antes da migração; e uma gravação que não dá certo nem tentando de
/// novo é avisada, sem derrubar quem chamou.
/// </summary>
public sealed class SettingsStore
{
    /// <summary>Subpasta dos backups com os arquivos como estavam antes de serem migrados.</summary>
    public const string MigrationBackupFolder = "antes-da-migracao";

    /// <summary>
    /// Subpasta dos backups com os arquivos de versão mais nova como estavam antes de esta versão apagá-los ou gravar por
    /// cima deles de propósito (excluir o perfil, "Restaurar padrões", importar por cima). Revisão 1 da L.29.
    /// </summary>
    public const string NewerBackupFolder = "versao-mais-nova";

    private readonly AppPaths _paths;
    private readonly Func<double> _newProfileScale;
    private readonly HashSet<string> _newer = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failing = new(StringComparer.OrdinalIgnoreCase);

    // A última lista de perfis, por arquivo (caminho completo): a data de gravação e o tamanho quando foi lido, e o
    // perfil lido (C12).
    private readonly Dictionary<string, ((DateTime WriteUtc, long Length) Stamp, Profile Profile)> _list =
        new(StringComparer.OrdinalIgnoreCase);

    /// <param name="newProfileScale">
    /// Escala dos overlays num perfil criado do zero (primeira execução, arquivo que não abre, "Restaurar padrões"):
    /// a do monitor principal, <see cref="Core.Calc.InitialOverlayScale"/>. Nulo = 100 %. Perfil salvo mantém a dele.
    /// </param>
    public SettingsStore(AppPaths paths, Func<double>? newProfileScale = null)
    {
        _paths = paths;
        _newProfileScale = newProfileScale ?? (() => 1.0);
    }

    public AppPaths Paths => _paths;

    /// <summary>
    /// Um arquivo (caminho, versão dele) é de uma versão mais nova do app: lido como deu, nunca gravado por cima nesta
    /// sessão. Uma vez por arquivo.
    /// </summary>
    public event Action<string, int>? NewerVersionFound;

    /// <summary>Não deu para gravar um arquivo (caminho, erro), nem tentando de novo; o que está em memória continua.</summary>
    public event Action<string, Exception>? SaveFailed;

    /// <summary>
    /// Antes de migrar um arquivo de versão antiga, a cópia dele (original, cópia; ou original, nulo e o erro, se a cópia
    /// não deu certo). A migração segue mesmo sem a cópia: o arquivo só é regravado na próxima mudança.
    /// </summary>
    public event Action<string, string?, Exception?>? BackedUpBeforeMigration;

    /// <summary>
    /// Antes de apagar um arquivo de versão mais nova ou gravar por cima dele de propósito, a cópia dele (original, cópia;
    /// ou original, nulo e o erro: aí o arquivo não é apagado nem regravado).
    /// </summary>
    public event Action<string, string?, Exception?>? BackedUpNewer;

    /// <summary>Os arquivos de versão mais nova lidos até agora (caminhos completos).</summary>
    public IReadOnlyCollection<string> NewerVersionFiles
    {
        get
        {
            lock (_newer)
                return _newer.ToList();
        }
    }

    /// <summary>
    /// Os arquivos (caminhos completos) cuja última gravação não deu certo. Cada um, enquanto estiver aqui, tenta uma vez
    /// só, sem esperar (revisão 1 da L.29: com o arquivo preso de vez, cada mudança pagaria as 4 tentativas na thread da
    /// interface). Por arquivo, e não um aviso só (teste na tela de 24/11): um outro arquivo gravado com sucesso não diz
    /// nada do que está preso, nem deve fazê-lo voltar às 4 tentativas, e um preso não pode fazer o solto tentar uma vez só.
    /// </summary>
    public IReadOnlyCollection<string> FailingFiles
    {
        get
        {
            lock (_failing)
                return _failing.ToList();
        }
    }

    /// <summary>Um arquivo da <see cref="FailingFiles"/> foi gravado (ou apagado) com sucesso e saiu da lista.</summary>
    public event Action<string>? SaveRecovered;

    /// <summary>Um perfil criado do zero, com a escala do monitor (docs/05 §5.23).</summary>
    public Profile NewProfile(string name = Profile.DefaultName) => Profile.CreateDefault(name, _newProfileScale());

    /// <summary>
    /// O último settings.json lido ou gravado por este store (nulo antes do primeiro). Um perfil que nasce durante a
    /// abertura usa a tela dos overlays daqui, sem reler o arquivo (L.20).
    /// </summary>
    public AppSettings? LastApp { get; private set; }

    // Um settings.json mais novo que esta versão não entende fica com o padrão em memória, mas sem a introdução: quem
    // abriu a versão mais nova já passou por ela (revisão 1 da L.29).
    public AppSettings LoadApp() =>
        LastApp = Load(_paths.SettingsFile, () => new AppSettings(), () => new AppSettings { OnboardingDone = true },
            AppSettings.CurrentSchemaVersion, (s, version) => s with { SchemaVersion = version }, SettingsMigrator.Migrate,
            out _);

    /// <summary>
    /// Grava o settings.json. Falso se não gravou: configurações de uma versão mais nova (ficam só em memória) ou o
    /// arquivo preso (<see cref="SaveFailed"/>).
    /// </summary>
    public bool SaveApp(AppSettings settings)
    {
        LastApp = settings;
        return !SettingsMigrator.IsNewer(settings) && Save(_paths.SettingsFile, settings);
    }

    public Profile LoadProfile(string name) => LoadProfileFile(ProfilePath(name), name);

    /// <summary>
    /// Grava um perfil. Falso se não gravou: perfil de uma versão mais nova (fica só em memória) ou o arquivo preso
    /// (<see cref="SaveFailed"/>).
    /// </summary>
    public bool SaveProfile(Profile profile) =>
        !SettingsMigrator.IsNewer(profile) && Save(ProfilePath(profile.Name), profile);

    public bool ProfileExists(string name) => File.Exists(ProfilePath(name));

    /// <summary>
    /// Apaga o arquivo do perfil. Um perfil de versão mais nova tem a cópia guardada antes (<see cref="NewerBackupFolder"/>);
    /// sem a cópia, ele não é apagado e devolve falso.
    /// </summary>
    public bool DeleteProfile(string name)
    {
        var path = ProfilePath(name);
        ForgetListed(Path.GetFullPath(path));
        if (File.Exists(path))
        {
            if (JsonStore.ReadSchemaVersion(path) is { } version && version > Profile.CurrentSchemaVersion
                && !BackUpNewer(path, version))
                return false;
            File.Delete(path);
            lock (_newer)
                _newer.Remove(Path.GetFullPath(path));
        }
        // Um perfil que não gravava e foi excluído (ou renomeado) não tem mais o que avisar.
        Recovered(Path.GetFullPath(path));
        return true;
    }

    /// <summary>
    /// Tira da <see cref="FailingFiles"/> um perfil que não chegou a existir (criar, duplicar ou renomear para um nome novo
    /// que não gravou): ninguém mais grava nem exclui esse caminho, e a faixa ficaria ligada a sessão inteira. O menu de
    /// perfil já diz que não deu. Um arquivo que existe (o preso de verdade) continua na lista.
    /// </summary>
    public void ForgetFailedNewProfile(string name)
    {
        var path = ProfilePath(name);
        if (!File.Exists(path))
            Recovered(Path.GetFullPath(path));
    }

    private void Recovered(string fullPath)
    {
        bool removed;
        lock (_failing)
            removed = _failing.Remove(fullPath);
        if (removed)
            SaveRecovered?.Invoke(fullPath);
    }

    /// <summary>
    /// Perfis salvos (nome gravado dentro de cada arquivo), em ordem alfabética. Um arquivo que não mudou desde a última
    /// lista (a mesma data de gravação e o mesmo tamanho) não é lido de novo: vale o perfil já lido (auditoria de
    /// 2026-11-23, C12; a lista é pedida ao abrir o menu de perfil, na troca por carro, no backup…). Arquivo novo,
    /// mudado por fora ou gravado e excluído por este store é lido de novo; uma leitura que dá erro (arquivo preso o tempo
    /// todo: a exceção depois da espera) ou que não acha o arquivo não fica guardada.
    /// </summary>
    public IReadOnlyList<Profile> LoadAllProfiles()
    {
        if (!Directory.Exists(_paths.Profiles))
        {
            lock (_list)
                _list.Clear();
            return [];
        }
        var profiles = new List<Profile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(_paths.Profiles, "*.json"))
        {
            var full = Path.GetFullPath(file);
            seen.Add(full);
            // A data e o tamanho antes de ler: se o arquivo mudar no meio, a próxima lista vê a diferença e lê de novo.
            var info = new FileInfo(full);
            var stamp = info.Exists ? (info.LastWriteTimeUtc, info.Length) : (DateTime.MinValue, -1L);
            lock (_list)
            {
                if (_list.TryGetValue(full, out var cached) && cached.Stamp == stamp)
                {
                    profiles.Add(cached.Profile);
                    continue;
                }
            }
            // A leitura fica fora do lock: um arquivo preso espera até 3 s, e gravar outro perfil não deve esperar junto.
            var profile = LoadProfileFile(file, null, out var read);
            lock (_list)
            {
                if (read)
                    _list[full] = (stamp, profile);
                else
                    _list.Remove(full);
            }
            profiles.Add(profile);
        }
        lock (_list)
        {
            foreach (var gone in _list.Keys.Where(k => !seen.Contains(k)).ToList())
                _list.Remove(gone);
        }
        return profiles.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Tira um arquivo da lista guardada: ele foi gravado ou excluído por este store.</summary>
    private void ForgetListed(string fullPath)
    {
        lock (_list)
            _list.Remove(fullPath);
    }

    /// <summary>Nome do arquivo do perfil, sem caracteres inválidos no Windows.</summary>
    public string ProfilePath(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
        return Path.Combine(_paths.Profiles, (safe.Length > 0 ? safe : Profile.DefaultName) + ".json");
    }

    /// <param name="name">O nome pedido; nulo = o gravado no arquivo (ou o do arquivo, se vazio).</param>
    private Profile LoadProfileFile(string path, string? name) => LoadProfileFile(path, name, out _);

    /// <param name="read">Os bytes do arquivo foram lidos (falso: o arquivo não existe; preso, a leitura lança exceção).</param>
    private Profile LoadProfileFile(string path, string? name, out bool read)
    {
        var fallbackName = name ?? Path.GetFileNameWithoutExtension(path);
        var profile = Load(path, () => NewProfile(fallbackName), () => NewProfile(fallbackName), Profile.CurrentSchemaVersion,
            (p, version) => p with { SchemaVersion = version }, SettingsMigrator.Migrate, out read);
        return profile with { Name = name ?? (string.IsNullOrWhiteSpace(profile.Name) ? fallbackName : profile.Name) };
    }

    /// <summary>
    /// Lê um arquivo versionado, uma vez só e com a espera de um arquivo preso. Versão mais nova: lido como der (sem ".bad"
    /// se esta versão não entender o arquivo; aí o <paramref name="newerFallback"/>), com a versão dele, e marcado para
    /// nunca ser gravado. Versão antiga: a cópia antes da migração. Depois, o migrador.
    /// </summary>
    /// <param name="read">Os bytes foram lidos; falso quando o arquivo não existe (vale o padrão; preso, a leitura lança exceção).</param>
    private T Load<T>(string path, Func<T> fallback, Func<T> newerFallback, int current, Func<T, int, T> withVersion,
        Func<T, T> migrate, out bool read)
    {
        read = false;
        if (JsonStore.ReadBytes(path, JsonStore.RetryFor) is not { } json)
            return migrate(fallback());
        read = true;
        var version = JsonStore.SchemaVersionOf(json);
        if (version > current)
        {
            var newer = withVersion(JsonStore.FromBytes(json, path, newerFallback, saveBadCopy: false), version.Value);
            MarkNewer(path, version.Value);
            return newer;
        }
        if (version < current)
            CopyRaw(path, json, version.Value, MigrationBackupFolder, BackedUpBeforeMigration);
        return migrate(JsonStore.FromBytes(json, path, fallback, saveBadCopy: true));
    }

    private void MarkNewer(string path, int version)
    {
        bool added;
        lock (_newer)
            added = _newer.Add(Path.GetFullPath(path));
        if (added)
            NewerVersionFound?.Invoke(path, version);
    }

    /// <summary>A cópia de um arquivo de versão mais nova antes de apagá-lo ou gravar por cima. Falso se não deu.</summary>
    private bool BackUpNewer(string path, int version)
    {
        try
        {
            return CopyRaw(path, File.ReadAllBytes(path), version, NewerBackupFolder, BackedUpNewer);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BackedUpNewer?.Invoke(path, null, ex);
            return false;
        }
    }

    /// <summary>
    /// A cópia do arquivo como está, também na versão gratuita: em backups\<paramref name="folderName"/>,
    /// "settings.v1.json" ou "profiles\Padrão.v4.json". A mesma cópia não é feita duas vezes (o mesmo arquivo é lido de
    /// novo na abertura, na troca de perfil e quando muda); um conteúdo diferente com o mesmo nome ganha "-2", "-3"…
    /// Falso se a cópia não deu certo.
    /// </summary>
    private bool CopyRaw(string path, byte[] original, int version, string folderName, Action<string, string?, Exception?>? report)
    {
        try
        {
            var folder = Path.Combine(_paths.Backups, folderName);
            if (!string.Equals(Path.GetFullPath(Path.GetDirectoryName(path)!), Path.GetFullPath(_paths.Root),
                    StringComparison.OrdinalIgnoreCase))
                folder = Path.Combine(folder, Path.GetFileName(Path.GetDirectoryName(path)!));
            Directory.CreateDirectory(folder);
            var stem = $"{Path.GetFileNameWithoutExtension(path)}.v{version}";
            for (var n = 1; ; n++)
            {
                var copy = Path.Combine(folder, (n == 1 ? stem : $"{stem}-{n}") + ".json");
                if (File.Exists(copy))
                {
                    if (File.ReadAllBytes(copy).AsSpan().SequenceEqual(original))
                        return true;
                    continue;
                }
                File.WriteAllBytes(copy, original);
                report?.Invoke(path, copy, null);
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report?.Invoke(path, null, ex);
            return false;
        }
    }

    private bool Save<T>(string path, T value)
    {
        var full = Path.GetFullPath(path);
        ForgetListed(full);
        bool wasNewer;
        lock (_newer)
            wasNewer = _newer.Contains(full);
        try
        {
            // Gravar de propósito por cima de um arquivo mais novo (Restaurar padrões, importar): a cópia antes.
            if (wasNewer && JsonStore.ReadSchemaVersion(path) is { } version && !BackUpNewer(path, version))
                return Failed(full, path, new IOException("Sem a cópia do arquivo de versão mais nova, ele não foi regravado."));
            bool failing;
            lock (_failing)
                failing = _failing.Contains(full);
            JsonStore.SaveAtomic(path, value, failing ? 1 : JsonStore.SaveAttempts, JsonStore.SaveRetryEvery);
            lock (_newer)
                _newer.Remove(full);
            Recovered(full);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failed(full, path, ex);
        }
    }

    private bool Failed(string fullPath, string path, Exception error)
    {
        lock (_failing)
            _failing.Add(fullPath);
        SaveFailed?.Invoke(path, error);
        return false;
    }
}
