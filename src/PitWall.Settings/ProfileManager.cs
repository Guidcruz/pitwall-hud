namespace PitWall.Settings;

/// <summary>Por que uma operação de perfil não foi feita.</summary>
public enum ProfileError
{
    None,

    /// <summary>Já existe um perfil com esse nome (ou o arquivo teria o mesmo nome).</summary>
    NameTaken,

    InvalidName,

    /// <summary>Não dá para excluir o único perfil.</summary>
    LastProfile,

    NotFound,

    /// <summary>
    /// O perfil é de uma versão mais nova do app (L.29): esta versão não grava por cima dele, então não o renomeia (o
    /// arquivo novo sairia rebaixado e o antigo seria apagado).
    /// </summary>
    NewerVersion,

    /// <summary>Não deu para gravar o arquivo, nem tentando de novo (preso por outro programa, disco cheio).</summary>
    NotSaved,
}

/// <summary>
/// Perfis do Overlays › Perfil ativo (docs/03 §1.1): criar (cópia do ativo), duplicar, renomear, excluir, trocar e
/// "próximo perfil" (Ctrl+Shift+P). Sem limite de perfis (tudo é grátis, GR-020). Tudo gravado na hora.
/// </summary>
public sealed class ProfileManager
{
    public const int MaxNameLength = 40;

    private readonly SettingsStore _store;

    public ProfileManager(SettingsStore store)
    {
        _store = store;
    }

    public IReadOnlyList<Profile> All() => _store.LoadAllProfiles();

    /// <summary>Novo perfil como cópia do ativo, com o primeiro nome livre ("Perfil 2", "Perfil 3"…).</summary>
    public (Profile? Created, ProfileError Error) Create(Profile active, string baseName)
    {
        var all = All();
        var name = FreeName(all, baseName, startAt: all.Count + 1);
        return Save(Copy(active, name));
    }

    /// <summary>Cópia de um perfil: "Nome (cópia)", "Nome (cópia 2)"…</summary>
    public (Profile? Created, ProfileError Error) Duplicate(string name, string copySuffix)
    {
        var all = All();
        var source = all.FirstOrDefault(p => SameName(p.Name, name));
        if (source is null)
            return (null, ProfileError.NotFound);
        var copyName = FreeName(all, $"{source.Name} ({copySuffix})", startAt: 2, firstWithoutNumber: true);
        return Save(Copy(source, copyName));
    }

    public (Profile? Renamed, ProfileError Error) Rename(string name, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0 || newName.Length > MaxNameLength)
            return (null, ProfileError.InvalidName);
        var all = All();
        var source = all.FirstOrDefault(p => SameName(p.Name, name));
        if (source is null)
            return (null, ProfileError.NotFound);
        if (SettingsMigrator.IsNewer(source))
            return (null, ProfileError.NewerVersion);
        if (SameName(name, newName))
            return Save(source with { Name = newName });
        if (all.Any(p => SameName(p.Name, newName)) || SameFile(newName, all))
            return (null, ProfileError.NameTaken);
        var renamed = Save(source with { Name = newName });
        // Sem o arquivo novo gravado, o antigo fica: apagar seria perder o perfil.
        if (renamed.Error == ProfileError.None)
            _store.DeleteProfile(name);
        return renamed;
    }

    public ProfileError Delete(string name)
    {
        var all = All();
        if (all.Count <= 1)
            return ProfileError.LastProfile;
        if (!all.Any(p => SameName(p.Name, name)))
            return ProfileError.NotFound;
        // Um perfil de versão mais nova só é apagado com a cópia dele guardada (revisão 1 da L.29).
        return _store.DeleteProfile(name) ? ProfileError.None : ProfileError.NotSaved;
    }

    /// <summary>O perfil depois de <paramref name="current"/>, em ordem alfabética (volta ao primeiro).</summary>
    public string Next(string current)
    {
        var names = All().Select(p => p.Name).ToList();
        if (names.Count == 0)
            return current;
        var i = names.FindIndex(n => SameName(n, current));
        return names[(i + 1) % names.Count];
    }

    private (Profile? Saved, ProfileError Error) Save(Profile profile)
    {
        if (_store.SaveProfile(profile))
            return (profile, ProfileError.None);
        // Um perfil novo que não gravou não deixa a faixa de gravação ligada para sempre; o menu diz que não deu.
        _store.ForgetFailedNewProfile(profile.Name);
        return (null, ProfileError.NotSaved);
    }

    /// <summary>
    /// A cópia é um arquivo novo desta versão do app: a de um perfil de versão mais nova sai com o que esta versão leu
    /// dele (o original fica como está).
    /// </summary>
    private static Profile Copy(Profile source, string name) =>
        source with { Name = name, LastUsedUtc = null, AutoSwitchCars = [], SchemaVersion = Profile.CurrentSchemaVersion };

    private string FreeName(IReadOnlyList<Profile> all, string baseName, int startAt, bool firstWithoutNumber = false)
    {
        if (firstWithoutNumber && IsFree(all, baseName))
            return baseName;
        for (var n = startAt; ; n++)
        {
            var candidate = firstWithoutNumber ? $"{baseName.TrimEnd(')')} {n})" : $"{baseName} {n}";
            if (IsFree(all, candidate))
                return candidate;
        }
    }

    private bool IsFree(IReadOnlyList<Profile> all, string name) =>
        !all.Any(p => SameName(p.Name, name)) && !SameFile(name, all) && !_store.ProfileExists(name);

    private bool SameFile(string name, IReadOnlyList<Profile> all) =>
        all.Any(p => string.Equals(_store.ProfilePath(p.Name), _store.ProfilePath(name), StringComparison.OrdinalIgnoreCase));

    private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);
}
