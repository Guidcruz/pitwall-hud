using System.IO;
using PitWall.Overlays.Common;
using PitWall.Settings;
using PitWall.Settings.Backups;

namespace PitWall.App.Services;

/// <summary>
/// Configurações gerais e perfil ativo em memória; toda mudança é gravada na hora (JSON atômico, com nova tentativa).
/// Um arquivo de versão mais nova do app fica só em memória, e uma gravação que não dá certo é avisada na janela
/// (<see cref="StorageIssuesChanged"/>), sem caixa modal.
/// </summary>
public sealed class SettingsService
{
    private readonly SettingsStore _store;

    public SettingsService(SettingsStore store)
    {
        _store = store;
        // Antes de ler: o settings.json e o perfil ativo já podem ser de uma versão mais nova (L.29).
        store.NewerVersionFound += (_, _) => StorageIssuesChanged?.Invoke(this, EventArgs.Empty);
        store.SaveFailed += (_, _) =>
        {
            SaveFailed?.Invoke(this, EventArgs.Empty);
            StorageIssuesChanged?.Invoke(this, EventArgs.Empty);
        };
        store.SaveRecovered += _ => StorageIssuesChanged?.Invoke(this, EventArgs.Empty);
        Profiles = new ProfileManager(store);
        Settings = store.LoadApp();
        StartedWithNewProfile = !store.ProfileExists(Settings.ActiveProfile);
        Profile = store.LoadProfile(Settings.ActiveProfile) with { LastUsedUtc = DateTime.UtcNow };
        StoreProfile(Profile);
    }

    /// <summary>
    /// Nomes dos arquivos de configuração de uma versão mais nova do app lidos nesta sessão: usados como deu, nunca
    /// gravados por cima (L.29, decisão 2 da auditoria de 23/11).
    /// </summary>
    public IReadOnlyList<string> NewerVersionFiles =>
        _store.NewerVersionFiles.Select(path => Path.GetFileName(path)).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>
    /// Algum arquivo não foi gravado, nem tentando de novo (preso por outro programa): o que mudou vale até fechar o app.
    /// Volta a falso só quando cada arquivo que falhou for gravado (ou excluído) com sucesso; a gravação de outro arquivo
    /// não conta (no teste na tela de 24/11, o settings.json gravado na abertura apagava a faixa do perfil preso).
    /// </summary>
    public bool SaveFailing => _store.FailingFiles.Count > 0;

    /// <summary>Um arquivo de versão mais nova apareceu, ou a gravação passou a falhar ou voltou a dar certo.</summary>
    public event EventHandler? StorageIssuesChanged;

    /// <summary>Uma gravação acabou de falhar (antes do <see cref="StorageIssuesChanged"/> dela): a faixa fechada volta.</summary>
    public event EventHandler? SaveFailed;

    public AppSettings Settings { get; private set; }

    public Profile Profile { get; private set; }

    /// <summary>
    /// O perfil ativo nasceu nesta abertura (não havia arquivo): a escala dos overlays veio do monitor (docs/05 §5.23).
    /// Com um perfil que já existia (só o settings.json foi apagado), a escala é a salva.
    /// </summary>
    public bool StartedWithNewProfile { get; }

    public ProfileManager Profiles { get; }

    public AppPaths Paths => _store.Paths;

    /// <summary>Disparado depois de qualquer mudança (configurações ou perfil).</summary>
    public event EventHandler? Changed;

    /// <summary>Antes de trocar de perfil (o modo edição precisa gravar as posições no perfil que está saindo).</summary>
    public event EventHandler? ProfileSwitching;

    /// <summary>Outro perfil ficou ativo (ou o atual foi recriado por "Restaurar padrões").</summary>
    public event EventHandler? ProfileSwitched;

    /// <summary>
    /// Configurações trocadas de uma vez (importar, restaurar backup, restaurar padrões): idioma, tema e inicialização
    /// com o Windows precisam ser reaplicados.
    /// </summary>
    public event EventHandler? SettingsReplaced;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        Settings = change(Settings);
        StoreApp();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SaveProfile(Profile profile)
    {
        Profile = profile;
        StoreProfile(profile);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateProfile(Func<Profile, Profile> change) => SaveProfile(change(Profile));

    /// <summary>
    /// O que as barras do Standings e do Relative leem de fora do overlay: as unidades de velocidade (o Vento) e de
    /// temperatura (Configurações › Unidades) e a referência da seta do vento (a opção do Sessão).
    /// </summary>
    public InfoBarOptions BarOptions() => new(Settings.Units.Speed, Profile.Session.Wind, Settings.Units.Temperature);

    /// <summary>Grava vários perfis (ex.: a troca por carro mexe em dois); o ativo também é atualizado em memória.</summary>
    public void SaveProfiles(IEnumerable<Profile> profiles)
    {
        foreach (var p in profiles)
        {
            if (string.Equals(p.Name, Profile.Name, StringComparison.CurrentCultureIgnoreCase))
                Profile = p;
            StoreProfile(p);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SwitchProfile(string name)
    {
        if (string.Equals(name, Profile.Name, StringComparison.CurrentCultureIgnoreCase) && _store.ProfileExists(name))
            return;
        ProfileSwitching?.Invoke(this, EventArgs.Empty);
        Settings = Settings with { ActiveProfile = name };
        StoreApp();
        Profile = _store.LoadProfile(name) with { LastUsedUtc = DateTime.UtcNow };
        StoreProfile(Profile);
        ProfileSwitched?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ctrl+Shift+P.</summary>
    public void NextProfile() => SwitchProfile(Profiles.Next(Profile.Name));

    /// <summary>Renomeia; se for o ativo, ele continua ativo com o nome novo.</summary>
    public ProfileError RenameProfile(string name, string newName)
    {
        var wasActive = string.Equals(name, Profile.Name, StringComparison.CurrentCultureIgnoreCase);
        var (renamed, error) = Profiles.Rename(name, newName);
        if (renamed is not null && wasActive)
        {
            Profile = renamed;
            Settings = Settings with { ActiveProfile = renamed.Name };
            StoreApp();
        }
        if (error == ProfileError.None)
            Changed?.Invoke(this, EventArgs.Empty);
        return error;
    }

    /// <summary>Exclui; se era o ativo, ativa o primeiro que sobrou.</summary>
    public ProfileError DeleteProfile(string name)
    {
        var wasActive = string.Equals(name, Profile.Name, StringComparison.CurrentCultureIgnoreCase);
        if (wasActive)
            ProfileSwitching?.Invoke(this, EventArgs.Empty);
        var error = Profiles.Delete(name);
        if (error == ProfileError.None && wasActive)
            SwitchProfile(Profiles.All()[0].Name);
        else if (error == ProfileError.None)
            Changed?.Invoke(this, EventArgs.Empty);
        return error;
    }

    /// <summary>
    /// Configurações › Dados do app › Restaurar padrões: volta tudo ao padrão (o backup de segurança é feito antes, pelo
    /// <see cref="BackupService"/>). A introdução não volta, e a pasta do backup automático e a tela dos overlays
    /// continuam.
    /// </summary>
    public void RestoreDefaults()
    {
        // O perfil novo volta para o conjunto do perfil ativo (L.16): os overlays ligados e a configuração dele. Sem
        // conjunto (perfil de antes da L.16), como antes: só o Standings ligado, com os padrões de fábrica.
        var pack = Profile.Pack;
        ProfileSwitching?.Invoke(this, EventArgs.Empty);
        foreach (var profile in _store.LoadAllProfiles())
        {
            // Falso só num perfil de versão mais nova sem a cópia guardada: ele fica na pasta (revisão 2 da L.29).
            if (!_store.DeleteProfile(profile.Name))
                Serilog.Log.Warning("Restaurar padrões: o perfil {Profile}, de uma versão mais nova, ficou na pasta (sem a cópia, não foi apagado)",
                    profile.Name);
        }

        // A tela dos overlays é do PC e decide onde o perfil novo nasce (L.20): fica, como a pasta do backup.
        Settings = new AppSettings { OnboardingDone = true, Backup = Settings.Backup, OverlayScreen = Settings.OverlayScreen };
        StoreApp();
        var fresh = _store.NewProfile();
        if (pack is { } chosen)
            fresh = OverlayPacks.Apply(fresh, chosen);
        Profile = fresh with { LastUsedUtc = DateTime.UtcNow };
        StoreProfile(Profile);
        ProfileSwitched?.Invoke(this, EventArgs.Empty);
        SettingsReplaced?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Aplica uma importação já planejada (Backup › Importar ou restaurar um backup recente).</summary>
    public void ApplyImport(BackupFile file, ImportPlan plan)
    {
        ProfileSwitching?.Invoke(this, EventArgs.Empty);
        foreach (var name in plan.Removed)
            _store.DeleteProfile(name);
        foreach (var added in plan.Added)
            StoreProfile(added.Profile);

        Settings = ImportPlanner.ApplySettings(Settings, file, plan);
        if (!_store.ProfileExists(Settings.ActiveProfile))
            Settings = Settings with { ActiveProfile = Profiles.All().FirstOrDefault()?.Name ?? Profile.DefaultName };
        StoreApp();
        Profile = _store.LoadProfile(Settings.ActiveProfile) with { LastUsedUtc = DateTime.UtcNow };
        StoreProfile(Profile);
        ProfileSwitched?.Invoke(this, EventArgs.Empty);
        SettingsReplaced?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Gravar nunca derruba quem chamou (L.29): o store tenta de novo e, se não der, avisa pelo SaveFailed; o que está em
    // memória continua valendo. O aviso sai quando o próprio arquivo que falhou é gravado (SaveRecovered).
    private void StoreApp() => _store.SaveApp(Settings);

    private void StoreProfile(Profile profile) => _store.SaveProfile(profile);
}
