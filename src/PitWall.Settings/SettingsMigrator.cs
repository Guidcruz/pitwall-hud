using PitWall.Core.Rules;

namespace PitWall.Settings;

/// <summary>
/// Atualiza arquivos de versões antigas (docs/01 §Persistência: todo JSON tem "schemaVersion"). Um arquivo de versão
/// mais nova que a do app volta como veio, com a versão dele: nunca é rebaixado (decisão 2 da auditoria de 23/11), e o
/// <see cref="SettingsStore"/> não grava objeto com versão maior que a do app.
/// </summary>
public static class SettingsMigrator
{
    public static bool IsNewer(AppSettings settings) => settings.SchemaVersion > AppSettings.CurrentSchemaVersion;

    public static bool IsNewer(Profile profile) => profile.SchemaVersion > Profile.CurrentSchemaVersion;

    public static AppSettings Migrate(AppSettings settings)
    {
        if (IsNewer(settings))
            return settings;
        // v1 é de antes da introdução: quem já usava o app não precisa passar por ela.
        if (settings.SchemaVersion < 2)
            settings = settings with { OnboardingDone = true };
        return settings with { SchemaVersion = AppSettings.CurrentSchemaVersion };
    }

    public static Profile Migrate(Profile profile)
    {
        if (IsNewer(profile))
            return profile;
        if (profile.SchemaVersion < 2)
        {
            // v1 gravava a taxa do Standings e do Relative (10 Hz) sem o usuário poder mudar: passam a seguir
            // Configurações › Desempenho.
            profile = profile with
            {
                Standings = profile.Standings with { RefreshHz = 0 },
                Relative = profile.Relative with { RefreshHz = 0 },
            };
        }
        if (profile.SchemaVersion < 3)
        {
            // v2 é de antes da barra de RPM do Inputs (2026-11-15), que nasce ligada e fica na coluna do volante. Quem
            // tinha desligado volante, marcha, velocidade e ABS/TC ficaria com uma coluna vazia (ou a janela "Inputs ·
            // volante" vazia no modo Separados) quando o carro não informa as luzes de troca: para essa pessoa, a
            // barra começa desligada.
            var items = profile.Inputs.Items;
            if (!items.Steering && !items.Gear && !items.Speed && !items.Abs)
                profile = profile with { Inputs = profile.Inputs with { Items = items with { RpmBar = false } } };
        }
        if (profile.SchemaVersion < 4)
        {
            // v3 é de antes do "Mostrar a conta" do Combustível (2026-11-16, PAD-FUEL-2), que nasce desligado: quem já
            // tinha um perfil via a conta da posição após o pit na caixa e continua vendo.
            profile = profile with { Fuel = profile.Fuel with { Items = profile.Fuel.Items with { PitMath = true } } };
        }
        if (profile.SchemaVersion < 5 && profile.Overlays.TryGetValue(OverlayIds.Radar, out var radar)
            && (radar.ShowIn & ShowInJsonConverter.LegacyMarks) == 0)
        {
            // v4 é de antes do "Mostrar em" livre (L.19, 2026-11-17). O ShowInJsonConverter já leu as escolhas fixas como
            // marcações ("Sempre no carro" = as três, "Quali e corrida" = Quali + Corrida, "Só em corrida" = Corrida).
            // O "Aparecer" do Radar era o próprio "Mostrar em": "Com carro ao lado" e "Com carro chegando" chegam com a
            // marca e passam logo abaixo; as outras três escolhas eram "sempre", nas sessões delas. Sem o Radar no
            // arquivo, ele já estava no padrão (com carro chegando), que continua.
            profile = profile with { Radar = profile.Radar with { Appear = RadarAppear.Always } };
        }
        profile = MoveLegacyRadarModes(profile);
        if (profile.SchemaVersion < 5 && profile.Rules is { } rules && VisibilitySettingsJsonConverter.OnlyRaceSessions(rules))
        {
            // A regra automática "Mostrar só em sessões de corrida" saiu na L.19 (decisão do Guilherme de 2026-11-17),
            // duplicada com as marcações. Quem a tinha ligada via cada overlay só em corrida: os 9 ficam só com a
            // marcação Corrida (as partes do Inputs seguem o Inputs). Depois do Radar, para o modo dele já ter saído da
            // marca de leitura.
            var overlays = new Dictionary<string, OverlayConfig>(profile.Overlays);
            foreach (var id in OverlayIds.All)
                overlays[id] = profile.Overlay(id) with { ShowIn = ShowIn.Race };
            profile = profile with { Overlays = overlays };
        }

        // Itens das barras que o perfil ainda não tem (o Vento, de 2026-11-16) entram no fim, ocultos: sem eles a aba
        // Informações não teria como ligá-los. Roda em toda leitura, sem depender da versão (vale também para um perfil
        // importado de um backup ou editado à mão); o "pack" ausente fica nulo, os padrões de fábrica, sem migração.
        var standingsInfo = StandingsInfo.WithMissing(profile.Standings.Info, StandingsInfo.Defaults());
        if (!ReferenceEquals(standingsInfo, profile.Standings.Info))
            profile = profile with { Standings = profile.Standings with { Info = standingsInfo } };
        var relativeInfo = StandingsInfo.WithMissing(profile.Relative.Info, RelativeSettings.Defaults());
        if (!ReferenceEquals(relativeInfo, profile.Relative.Info))
            profile = profile with { Relative = profile.Relative with { Info = relativeInfo } };
        return profile with { SchemaVersion = Profile.CurrentSchemaVersion };
    }

    /// <summary>
    /// "Com carro ao lado" e "Com carro chegando" lidos no "Mostrar em" (perfil até a versão 4, ou um arquivo editado à
    /// mão): no Radar viram o <see cref="RadarSettings.Appear"/>; em qualquer overlay a marca sai e ficam as três
    /// sessões. Roda em toda leitura; sem marca nenhuma, devolve o mesmo perfil.
    /// </summary>
    private static Profile MoveLegacyRadarModes(Profile profile)
    {
        if (!profile.Overlays.Values.Any(c => (c.ShowIn & ShowInJsonConverter.LegacyMarks) != 0))
            return profile;
        if (profile.Overlays.TryGetValue(OverlayIds.Radar, out var radar) && (radar.ShowIn & ShowInJsonConverter.LegacyMarks) != 0)
        {
            var appear = (radar.ShowIn & ShowInJsonConverter.LegacyCarsNearby) != 0 ? RadarAppear.CarsNearby : RadarAppear.CarsApproaching;
            profile = profile with { Radar = profile.Radar with { Appear = appear } };
        }
        var overlays = profile.Overlays.ToDictionary(e => e.Key,
            e => e.Value with { ShowIn = e.Value.ShowIn & ~ShowInJsonConverter.LegacyMarks });
        return profile with { Overlays = overlays };
    }
}
