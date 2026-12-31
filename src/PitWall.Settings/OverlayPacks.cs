namespace PitWall.Settings;

/// <summary>Conjunto inicial de overlays da introdução (docs/03 §7, passo 4).</summary>
public enum OverlayPack { Minimal, Essential, Complete }

public static class OverlayPacks
{
    /// <summary>
    /// Overlays ligados em cada conjunto, na ordem dos atalhos (decisão de 2026-11-15, L.16): Mínimo = Standings,
    /// Relative e Radar; Essencial = Standings, Relative, Combustível, Radar e Mapa; Completo = os 9.
    /// </summary>
    public static IReadOnlyList<string> Ids(OverlayPack pack) => pack switch
    {
        OverlayPack.Minimal => [OverlayIds.Standings, OverlayIds.Relative, OverlayIds.Radar],
        OverlayPack.Essential => [OverlayIds.Standings, OverlayIds.Relative, OverlayIds.Fuel, OverlayIds.Radar, OverlayIds.Map],
        _ => OverlayIds.All,
    };

    /// <summary>
    /// Liga os overlays do conjunto, desliga os outros e guarda o conjunto no perfil (<see cref="Profile.Pack"/>). A
    /// configuração de cada overlay só muda quando muda a família dos padrões (<see cref="PackDefaults.IsComplete"/>): do
    /// básico (Mínimo, Essencial ou perfil sem conjunto) para o Completo, ou ao contrário. Escolher o Essencial num perfil
    /// básico, por exemplo, não desfaz o que a pessoa já ajustou.
    /// </summary>
    public static Profile Apply(Profile profile, OverlayPack pack)
    {
        var on = Ids(pack);
        foreach (var id in OverlayIds.All)
            profile = profile.With(id, profile.Overlay(id) with { Enabled = on.Contains(id) });
        if (ChangesSettings(profile, pack))
            profile = PackDefaults.Apply(profile, pack);
        return profile with { Pack = pack };
    }

    /// <summary>
    /// Se aplicar o conjunto troca a configuração dos overlays: entrar no Completo ou sair dele. A introdução revista
    /// grava um backup antes (decisão do Guilherme de 2026-11-16).
    /// </summary>
    public static bool ChangesSettings(Profile profile, OverlayPack pack) =>
        PackDefaults.IsComplete(profile.Pack) != PackDefaults.IsComplete(pack);

    /// <summary>O conjunto que bate exatamente com os overlays ligados do perfil, ou nulo.</summary>
    public static OverlayPack? Match(Profile profile)
    {
        var enabled = OverlayIds.All.Where(id => profile.Overlay(id).Enabled).ToHashSet();
        foreach (var pack in Enum.GetValues<OverlayPack>())
        {
            if (enabled.SetEquals(Ids(pack)))
                return pack;
        }
        return null;
    }
}

/// <summary>
/// A configuração de cada overlay conforme o conjunto com que o perfil nasceu (decisão de 2026-11-16, L.16). O Mínimo,
/// o Essencial e um perfil sem conjunto (salvo antes da L.16) usam os padrões de fábrica; o Completo, o pacote dos testes,
/// liga o máximo de informação em cada overlay ("tudo ligado"). O "Restaurar padrão" de cada overlay e o geral voltam
/// para a configuração do conjunto do perfil.
/// </summary>
public static class PackDefaults
{
    /// <summary>Verdadeiro no "tudo ligado" (Completo); falso nos padrões de fábrica (os outros e o perfil sem conjunto).</summary>
    public static bool IsComplete(OverlayPack? pack) => pack == OverlayPack.Complete;

    /// <summary>
    /// Standings: todas as colunas (a Tendência fica guardada até o cálculo 2.6 existir) e as barras do Completo
    /// (<see cref="StandingsInfo.Complete"/>). Os formatos ficam os de fábrica: o pneu só com o ícone, porque a idade já
    /// está no Stint, ao lado (decisão de 2026-11-15, PAD-STD-2).
    /// </summary>
    public static StandingsSettings Standings(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Columns = new StandingsColumns { Overall = true, Gained = true, Best = true },
        Info = StandingsInfo.Complete(),
    };

    /// <summary>Relative: as barras do Completo (<see cref="RelativeSettings.Complete"/>) e a coluna Tendência (guardada até o cálculo 2.6).</summary>
    public static RelativeSettings Relative(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Columns = new RelativeColumns { Trend = true },
        Info = RelativeSettings.Complete(),
    };

    /// <summary>
    /// Inputs: todos os itens, com o "%" nas barras, a embreagem e os graus do volante. O volante fica pequeno: o grande
    /// não mostra nada a mais, só ocupa espaço.
    /// </summary>
    public static InputsSettings Inputs(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Items = new InputsItems { Clutch = true, SteeringDegrees = true },
        ShowPercent = true,
    };

    /// <summary>Combustível: os 6 blocos da grade (com "Paradas" e "Esticar o stint") e a conta da posição após o pit.</summary>
    public static FuelSettings Fuel(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Items = new FuelItems { Stops = true, Stretch = true, PitMath = true },
    };

    /// <summary>Sessão: todos os itens (no Completo a repetição com as barras é de propósito).</summary>
    public static SessionSettings Session(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Items = new SessionItems
        {
            SessionType = true,
            TimeRemaining = true,
            LapsRemaining = true,
            Humidity = true,
            Sof = true,
            TimeOfDay = true,
        },
    };

    /// <summary>Delta: com a volta prevista e os setores.</summary>
    public static DeltaSettings Delta(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Items = new DeltaItems { Predicted = true, Sectors = true },
    };

    /// <summary>Radar: com a cor por classe, o texto de aviso e a seta de carro mais rápido atrás. O som fica desligado.</summary>
    public static RadarSettings Radar(OverlayPack? pack) => !IsComplete(pack) ? new() : new RadarSettings() with
    {
        ClassColors = true,
        WarningText = true,
        FasterCarBehind = true,
    };

    /// <summary>Mapa: com o número nos carros e as marcas de setor.</summary>
    public static TrackMapSettings Map(OverlayPack? pack) => !IsComplete(pack) ? new() : new()
    {
        Items = new MapItems { Numbers = true, Sectors = true },
    };

    /// <summary>Setores: todas as linhas, que já são o padrão de fábrica.</summary>
    public static SectorsSettings Sectors(OverlayPack? pack) => new();

    /// <summary>A configuração própria de todos os overlays conforme o conjunto (<see cref="Reset"/> de cada um).</summary>
    public static Profile Apply(Profile profile, OverlayPack? pack)
    {
        foreach (var id in OverlayIds.All)
            profile = Reset(profile, id, pack);
        return profile;
    }

    /// <summary>
    /// "Restaurar padrão" de um overlay (docs/03 §9): a configuração própria dele volta para a do conjunto do perfil
    /// (<see cref="Profile.Pack"/>). Só a configuração própria; o "Mostrar em", a escala e a opacidade são da tela.
    /// </summary>
    public static Profile Reset(Profile profile, string id) => Reset(profile, id, profile.Pack);

    private static Profile Reset(Profile profile, string id, OverlayPack? pack) => id switch
    {
        OverlayIds.Standings => profile with { Standings = Standings(pack) },
        OverlayIds.Relative => profile with { Relative = Relative(pack) },
        OverlayIds.Inputs => profile with { Inputs = Inputs(pack) },
        // A parada obrigatória é por série, não uma preferência de aparência: continua como estava.
        OverlayIds.Fuel => profile with { Fuel = Fuel(pack) with { MandatoryStopBySeries = profile.Fuel.MandatoryStopBySeries } },
        OverlayIds.Session => profile with { Session = Session(pack) },
        OverlayIds.Delta => profile with { Delta = Delta(pack) },
        OverlayIds.Radar => profile with { Radar = Radar(pack) },
        OverlayIds.Map => profile with { Map = Map(pack) },
        OverlayIds.Sectors => profile with { Sectors = Sectors(pack) },
        _ => profile,
    };
}
