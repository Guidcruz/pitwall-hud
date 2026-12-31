namespace PitWall.Settings.Backups;

/// <summary>Backup › Importar: Mesclar (soma os perfis) ou Substituir tudo.</summary>
public enum ImportMode { Merge, Replace }

/// <param name="Profile">O perfil como vai ser gravado (já com o nome final).</param>
/// <param name="SourceName">O nome no arquivo.</param>
public sealed record PlannedProfile(Profile Profile, string SourceName)
{
    public bool Renamed => !string.Equals(Profile.Name, SourceName, StringComparison.Ordinal);
}

/// <summary>
/// O que a importação vai fazer, para a prévia antes de aplicar (docs/03 §4): perfis que entram (e com que nome), os
/// que saem (Substituir) e se as configurações gerais e o nome mudam. Não há limite de perfis (GR-020).
/// </summary>
public sealed record ImportPlan(
    ImportMode Mode,
    IReadOnlyList<PlannedProfile> Added,
    IReadOnlyList<string> Removed,
    bool ReplacesGeneral,
    bool ReplacesPersonal,
    string? ActiveProfile)
{
    public bool ChangesAnything => Added.Count > 0 || Removed.Count > 0 || ReplacesGeneral || ReplacesPersonal;

    /// <summary>
    /// Perfis de uma versão mais nova do app na pasta (L.29, revisão 1): Substituir não os apaga nem grava por cima; um
    /// perfil do arquivo com o mesmo nome entra renomeado. A prévia e o aviso de restaurado dizem quais ficaram.
    /// </summary>
    public IReadOnlyList<string> KeptNewer { get; init; } = [];

    /// <summary>
    /// O settings.json de agora é de uma versão mais nova do app: as configurações gerais e o nome do arquivo não entram
    /// (o arquivo do disco continua como está), e a prévia diz isso.
    /// </summary>
    public bool KeepsNewerSettings { get; init; }
}

public static class ImportPlanner
{
    /// <param name="current">Perfis de agora.</param>
    /// <param name="importedSuffix">"importado" no idioma do app: "Endurance (importado)".</param>
    /// <param name="currentSettings">As configurações de agora; de uma versão mais nova, elas ficam (L.29).</param>
    public static ImportPlan Plan(BackupFile file, IReadOnlyList<Profile> current, ImportMode mode,
        string importedSuffix, AppSettings? currentSettings = null)
    {
        var contents = file.Manifest.Contents;
        var bringsSettings = file.Settings is not null && (contents.HasFlag(BackupContents.General) || contents.HasFlag(BackupContents.Personal));
        var keepsNewerSettings = bringsSettings && currentSettings is not null && SettingsMigrator.IsNewer(currentSettings);
        var general = !keepsNewerSettings && file.Settings is not null && contents.HasFlag(BackupContents.General);
        var personal = !keepsNewerSettings && file.Settings is not null && contents.HasFlag(BackupContents.Personal);
        var added = new List<PlannedProfile>();

        if (mode == ImportMode.Replace && file.Profiles.Count > 0)
        {
            // Os perfis do arquivo tomam o lugar dos atuais, menos os de uma versão mais nova: esta versão não os guarda
            // num backup sem rebaixar, então apagá-los seria perdê-los (revisão 1 da L.29).
            var kept = current.Where(SettingsMigrator.IsNewer).Select(p => p.Name).ToList();
            var taken = new List<string>();
            foreach (var profile in file.Profiles)
            {
                if (added.Any(p => Same(p.SourceName, profile.Name)))
                    continue;
                // Renomeia contra os mais novos e contra os nomes que já entraram (revisão 2): com "GT3" mais novo na pasta
                // e "GT3" e "GT3 (importado)" no arquivo, o primeiro vira "GT3 (importado)" e o segundo não pode ter o mesmo
                // nome, ou um seria gravado por cima do outro.
                var name = kept.Any(k => Same(k, profile.Name)) || taken.Any(t => Same(t, profile.Name))
                    ? FreeName([.. kept, .. taken], profile.Name, importedSuffix)
                    : profile.Name;
                taken.Add(name);
                added.Add(new PlannedProfile(profile with { Name = name }, profile.Name));
            }
            var active = file.Manifest.ActiveProfile is { } a && added.FirstOrDefault(p => Same(p.SourceName, a)) is { } chosen
                ? chosen.Profile.Name
                : added.FirstOrDefault()?.Profile.Name;
            var removed = current.Where(p => !SettingsMigrator.IsNewer(p)).Select(p => p.Name).ToList();
            return new ImportPlan(mode, added, removed, general, personal, active)
            {
                KeptNewer = kept,
                KeepsNewerSettings = keepsNewerSettings,
            };
        }

        // Mesclar (ou Substituir sem perfis no arquivo): soma ao que existe, renomeando o que já tem.
        var names = current.Select(p => p.Name).ToList();
        foreach (var profile in file.Profiles)
        {
            var name = FreeName(names, profile.Name, importedSuffix);
            names.Add(name);
            added.Add(new PlannedProfile(profile with { Name = name }, profile.Name));
        }
        return new ImportPlan(mode, added, [], general, personal, null) { KeepsNewerSettings = keepsNewerSettings };
    }

    /// <summary>
    /// As configurações depois de importar: as gerais do arquivo (se vieram) e o nome (se veio). Perfil ativo,
    /// introdução e a pasta do backup automático continuam os deste PC.
    /// </summary>
    public static AppSettings ApplySettings(AppSettings current, BackupFile file, ImportPlan plan)
    {
        var result = current;
        if (plan.ReplacesGeneral && file.Settings is { } incoming)
        {
            result = incoming with
            {
                SchemaVersion = current.SchemaVersion,
                OnboardingDone = current.OnboardingDone,
                UserName = current.UserName,
                ActiveProfile = current.ActiveProfile,
                Backup = current.Backup,
                // A tela dos overlays é deste PC: as telas de outro PC não estão aqui (L.20).
                OverlayScreen = current.OverlayScreen,
            };
        }
        if (plan.ReplacesPersonal && file.Settings is { } withName)
            result = result with { UserName = withName.UserName };
        if (plan.ActiveProfile is { } active)
            result = result with { ActiveProfile = active };
        return result;
    }

    /// <summary>"Nome", "Nome (importado)", "Nome (importado 2)"…, até 40 caracteres.</summary>
    private static string FreeName(List<string> names, string name, string suffix)
    {
        if (!names.Any(n => Same(n, name)))
            return name;
        for (var n = 1; ; n++)
        {
            var tail = n == 1 ? $" ({suffix})" : $" ({suffix} {n})";
            var head = name.Length + tail.Length > ProfileManager.MaxNameLength
                ? name[..Math.Max(1, ProfileManager.MaxNameLength - tail.Length)].TrimEnd()
                : name;
            var candidate = head + tail;
            if (!names.Any(x => Same(x, candidate)))
                return candidate;
        }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);
}
