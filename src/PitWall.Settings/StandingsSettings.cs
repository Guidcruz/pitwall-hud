namespace PitWall.Settings;

public enum MulticlassMode { AllClasses, MyClassOnly }
public enum NameFormat { Full, Initial, Last, Abbreviation }

/// <summary>Coluna Piloto numa corrida de equipe (docs/11): a equipe, quem está ao volante ou os dois.</summary>
public enum TeamNameMode { Team, Driver, Both }
public enum FlagFormat { Flag, Code }
public enum CarFormat { Logo, LogoModel, Model, Brand, BrandModel, Abbreviation }
public enum IRatingFormat { Short, Full }
public enum LicenseFormat { Full, Letter, SafetyRatingOnly }
public enum TireFormat { Icon, IconAge, TextAge, AgeOnly }
public enum StintFormat { Laps, Time, Both }
public enum RatingGrouping { Combined, Separate }
public enum Density { Normal, Compact }
public enum InfoPosition { Top, Bottom, Hidden }

/// <summary>Chaves das colunas do Standings (docs/04 §1 · Aba Colunas). "Cl" é fixa no início e não entra aqui.</summary>
public static class StandingsColumn
{
    public const string Status = "status";
    public const string Overall = "overall";
    public const string Number = "num";
    public const string Flag = "flag";
    public const string Name = "name";
    public const string Car = "car";
    /// <summary>Bloco iRating · ±iR · Licença (se move junto, em coluna única ou separadas).</summary>
    public const string Rating = "rating";
    public const string Gained = "gain";
    public const string Pit = "pit";
    public const string Tire = "tire";
    public const string Stint = "stint";
    public const string Last = "last";
    public const string Best = "best";
    public const string Gap = "gap";
    public const string Interval = "int";
    public const string Trend = "trend";

    /// <summary>Ordem padrão (docs/04).</summary>
    public static readonly IReadOnlyList<string> DefaultOrder =
        [Status, Overall, Number, Flag, Name, Car, Rating, Gained, Pit, Tire, Stint, Last, Best, Gap, Interval, Trend];
}

/// <summary>Itens de informação do topo/rodapé (docs/04 §1 · Aba Informações).</summary>
public static class StandingsInfo
{
    public const string Track = "track";
    public const string SessionType = "stype";
    public const string TimeRemaining = "time";
    public const string LapsRemaining = "laps";
    public const string Lap = "lap";
    public const string TrackTemp = "ttemp";
    public const string AirTemp = "atemp";
    public const string Wetness = "wet";
    public const string TimeOfDay = "tod";
    public const string Sof = "sof";
    public const string Incidents = "inc";
    public const string MyIRating = "myir";
    public const string PitProjection = "pitproj";

    /// <summary>
    /// Vento ("↗ 12 km/h", docs/04 §1): a seta segue a opção do Sessão (ao carro ou ao norte) e a velocidade, as
    /// unidades das Configurações. Item novo da L.16: oculto nos padrões de fábrica; ligado só no Completo.
    /// </summary>
    public const string Wind = "wind";

    /// <summary>
    /// Padrão (decisão de 2026-11-15, PAD-STD-1): topo = tipo de sessão, temp. da pista, temp. do ar e SOF; rodapé
    /// vazio. Cada overlay responde uma pergunta, sem repetir: a volta, o tempo restante e os incidentes ficam no
    /// Relative, a pista e a condição no Sessão, a posição após o pit na linha "Você após o pit" e na caixa de pit do
    /// Combustível. Perfil salvo mantém a sua lista.
    /// </summary>
    public static IReadOnlyList<InfoItem> Defaults() =>
    [
        new(SessionType, InfoPosition.Top), new(TrackTemp, InfoPosition.Top), new(AirTemp, InfoPosition.Top),
        new(Sof, InfoPosition.Top),
        new(Track, InfoPosition.Hidden), new(TimeRemaining, InfoPosition.Hidden), new(Lap, InfoPosition.Hidden),
        new(LapsRemaining, InfoPosition.Hidden), new(Incidents, InfoPosition.Hidden), new(MyIRating, InfoPosition.Hidden),
        new(Wetness, InfoPosition.Hidden), new(TimeOfDay, InfoPosition.Hidden), new(PitProjection, InfoPosition.Hidden),
        new(Wind, InfoPosition.Hidden),
    ];

    /// <summary>
    /// Completo (decisão do Guilherme de 2026-11-16, L.16): topo = tipo de sessão, temp. da pista (com a tendência),
    /// temp. do ar, condição, vento e SOF; rodapé = pista, hora no jogo e posição após o pit. O tempo restante, a volta,
    /// as voltas restantes, os incidentes e o seu iR ficam no Relative, sem repetir entre as duas barras.
    /// </summary>
    public static IReadOnlyList<InfoItem> Complete() =>
    [
        new(SessionType, InfoPosition.Top), new(TrackTemp, InfoPosition.Top), new(AirTemp, InfoPosition.Top),
        new(Wetness, InfoPosition.Top), new(Wind, InfoPosition.Top), new(Sof, InfoPosition.Top),
        new(Track, InfoPosition.Bottom), new(TimeOfDay, InfoPosition.Bottom), new(PitProjection, InfoPosition.Bottom),
        new(TimeRemaining, InfoPosition.Hidden), new(Lap, InfoPosition.Hidden), new(LapsRemaining, InfoPosition.Hidden),
        new(Incidents, InfoPosition.Hidden), new(MyIRating, InfoPosition.Hidden),
    ];

    /// <summary>
    /// A lista com os itens que faltam nela, no fim e ocultos: num perfil salvo antes de um item novo (o Vento, em
    /// 2026-11-16), a aba Informações não teria como ligá-lo. Sem falta nenhuma, devolve a mesma lista.
    /// </summary>
    /// <param name="defaults">A lista de fábrica do overlay (a do Standings ou a do Relative).</param>
    public static IReadOnlyList<InfoItem> WithMissing(IReadOnlyList<InfoItem>? items, IReadOnlyList<InfoItem> defaults)
    {
        // "info": null num arquivo editado à mão vira a lista de fábrica.
        if (items is null)
            return defaults;
        var missing = defaults.Where(d => !items.Any(i => i.Key == d.Key)).ToList();
        return missing.Count == 0 ? items : [.. items, .. missing.Select(m => m with { Position = InfoPosition.Hidden })];
    }
}

public sealed record InfoItem(string Key, InfoPosition Position);

/// <summary>Colunas ligadas (padrão do mockup: posição geral, posições ganhas e melhor volta começam desligadas).</summary>
public sealed record StandingsColumns
{
    public bool Status { get; init; } = true;
    public bool Overall { get; init; }
    public bool Gained { get; init; }
    public bool Number { get; init; } = true;
    public bool Flag { get; init; } = true;
    public bool Car { get; init; } = true;
    public bool IRating { get; init; } = true;
    public bool IRatingDelta { get; init; } = true;
    public bool License { get; init; } = true;
    public bool Pit { get; init; } = true;
    public bool Tire { get; init; } = true;
    public bool Stint { get; init; } = true;
    public bool Last { get; init; } = true;
    public bool Best { get; init; }
    public bool Gap { get; init; } = true;
    public bool Interval { get; init; } = true;

    /// <summary>Tendência de ritmo (cálculo 2.6; ainda não aparece).</summary>
    public bool Trend { get; init; } = true;
}

/// <summary>Configuração do Standings (docs/04 §1), guardada no perfil.</summary>
public sealed record StandingsSettings
{
    // Aba Classes
    public MulticlassMode Mode { get; init; } = MulticlassMode.AllClasses;
    public int MyClassTop { get; init; } = 3;
    public int OtherClassesTop { get; init; } = 1;
    /// <summary>Top N por classe (id da classe → N); sobrepõe os padrões acima. int.MaxValue = todos; 0 = ocultar.</summary>
    public Dictionary<int, int> ClassTop { get; init; } = new();
    /// <summary>Carros ao redor de você ±N (0–4), só na sua classe.</summary>
    public int Around { get; init; } = 1;
    public bool HighlightMe { get; init; } = true;
    public bool HighlightFastestLap { get; init; } = true;

    // Aba Colunas
    public StandingsColumns Columns { get; init; } = new();
    public NameFormat Name { get; init; } = NameFormat.Initial;
    public TeamNameMode TeamName { get; init; } = TeamNameMode.Team;
    public FlagFormat Flag { get; init; } = FlagFormat.Flag;
    public CarFormat Car { get; init; } = CarFormat.Logo;
    public IRatingFormat IRating { get; init; } = IRatingFormat.Short;
    public LicenseFormat License { get; init; } = LicenseFormat.Full;
    /// <summary>
    /// Só o ícone do composto (decisão de 2026-11-15, PAD-STD-2): a idade em voltas já está na coluna Stint, ligada ao
    /// lado. Perfil salvo mantém o formato que tem.
    /// </summary>
    public TireFormat Tire { get; init; } = TireFormat.Icon;
    public StintFormat Stint { get; init; } = StintFormat.Laps;
    public RatingGrouping RatingGrouping { get; init; } = RatingGrouping.Combined;

    /// <summary>
    /// Casas do gap e do intervalo: 1 (+13,3, o padrão desde 2026-11-15) ou 3 (+13,312). Perfil salvo antes, sem o
    /// campo, abre com 1.
    /// </summary>
    public int GapDecimals { get; init; } = 1;
    public IReadOnlyList<string> ColumnOrder { get; init; } = StandingsColumn.DefaultOrder;

    /// <summary>
    /// Melhor volta em treino, classificação e warmup mesmo com a coluna desligada (decisão do Guilherme de 2026-11-16,
    /// L.18): ali a tabela ordena por ela, e ela entra no lugar das colunas de corrida que saem. Só liga; desligada, a
    /// coluna segue só a escolha dela. Perfil salvo antes, sem o campo, abre com ela ligada.
    /// </summary>
    public bool BestOutsideRace { get; init; } = true;

    // Aba Informações
    public IReadOnlyList<InfoItem> Info { get; init; } = StandingsInfo.Defaults();

    // Aba Aparência
    public Density Density { get; init; } = Density.Normal;
    /// <summary>Atualização da tabela em Hz; 0 = a taxa padrão de Configurações › Desempenho.</summary>
    public int RefreshHz { get; init; }

    /// <summary>Top N da classe.</summary>
    public int TopFor(int classId, bool isMyClass) =>
        ClassTop.TryGetValue(classId, out var n) ? n : isMyClass ? MyClassTop : OtherClassesTop;
}
