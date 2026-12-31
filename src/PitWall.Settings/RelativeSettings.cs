namespace PitWall.Settings;

/// <summary>Chaves das colunas do Relative (docs/04 §2). A faixa da cor da classe fica sempre no início.</summary>
public static class RelativeColumn
{
    public const string Position = "pos";
    public const string Number = "num";
    public const string Name = "name";
    /// <summary>iRating · ±iR · Licença — segue a configuração do Standings.</summary>
    public const string Rating = "rating";
    public const string Trend = "trend";
    public const string Gap = "gap";

    public static readonly IReadOnlyList<string> DefaultOrder = [Position, Number, Name, Rating, Trend, Gap];
}

public sealed record RelativeColumns
{
    public bool Position { get; init; } = true;
    public bool Number { get; init; } = true;
    public bool Rating { get; init; } = true;

    /// <summary>Tendência de ritmo (cálculo 2.6; ainda não aparece).</summary>
    public bool Trend { get; init; }

    public bool Gap { get; init; } = true;
}

/// <summary>Configuração do Relative (docs/04 §2), guardada no perfil.</summary>
public sealed record RelativeSettings
{
    // Carros exibidos
    public int Ahead { get; init; } = 3;
    public int Behind { get; init; } = 3;
    public bool ShowPitCars { get; init; } = true;
    public bool HideDisconnected { get; init; } = true;

    // Colunas
    public bool ColumnNames { get; init; } = true;
    public RelativeColumns Columns { get; init; } = new();
    public NameFormat Name { get; init; } = NameFormat.Initial;
    /// <summary>Casas do gap: 1 (−1,3) ou 3 (−1,256).</summary>
    public int GapDecimals { get; init; } = 1;
    public IReadOnlyList<string> ColumnOrder { get; init; } = RelativeColumn.DefaultOrder;

    // Cores e avisos
    public bool LapColors { get; init; } = true;
    public bool FasterClassWarning { get; init; } = true;
    public int FasterClassWarningSec { get; init; } = 3;
    public bool DimPitCars { get; init; } = true;

    // Informações da sessão
    public bool Title { get; init; } = true;
    public IReadOnlyList<InfoItem> Info { get; init; } = Defaults();

    /// <summary>Atualização da tabela em Hz; 0 = a taxa padrão de Configurações › Desempenho.</summary>
    public int RefreshHz { get; init; }

    /// <summary>
    /// Padrão (decisão de 2026-11-15, PAD-REL-1): topo = título, tempo restante, volta e incidentes; sem rodapé. As
    /// temperaturas e o SOF ficam no Standings, e o ganho de iR na pílula da sua linha. Perfil salvo mantém a sua lista.
    /// </summary>
    public static IReadOnlyList<InfoItem> Defaults() =>
    [
        new(StandingsInfo.TimeRemaining, InfoPosition.Top), new(StandingsInfo.Lap, InfoPosition.Top),
        new(StandingsInfo.Incidents, InfoPosition.Top),
        new(StandingsInfo.Track, InfoPosition.Hidden), new(StandingsInfo.SessionType, InfoPosition.Hidden),
        new(StandingsInfo.LapsRemaining, InfoPosition.Hidden), new(StandingsInfo.TrackTemp, InfoPosition.Hidden),
        new(StandingsInfo.AirTemp, InfoPosition.Hidden), new(StandingsInfo.Wetness, InfoPosition.Hidden),
        new(StandingsInfo.TimeOfDay, InfoPosition.Hidden), new(StandingsInfo.Sof, InfoPosition.Hidden),
        new(StandingsInfo.MyIRating, InfoPosition.Hidden), new(StandingsInfo.PitProjection, InfoPosition.Hidden),
        new(StandingsInfo.Wind, InfoPosition.Hidden),
    ];

    /// <summary>
    /// Completo (decisões do Guilherme de 2026-11-16, L.16): topo = título, tempo restante, volta e incidentes; rodapé =
    /// voltas restantes e seu iR (em cima, numa corrida por voltas em espanhol, as voltas restantes alargavam a caixa).
    /// As temperaturas, a condição, o vento, o SOF, a pista e a hora ficam no Standings, sem repetir entre as duas
    /// barras.
    /// </summary>
    public static IReadOnlyList<InfoItem> Complete() =>
    [
        new(StandingsInfo.TimeRemaining, InfoPosition.Top), new(StandingsInfo.Lap, InfoPosition.Top),
        new(StandingsInfo.Incidents, InfoPosition.Top),
        new(StandingsInfo.LapsRemaining, InfoPosition.Bottom), new(StandingsInfo.MyIRating, InfoPosition.Bottom),
        new(StandingsInfo.Track, InfoPosition.Hidden), new(StandingsInfo.SessionType, InfoPosition.Hidden),
        new(StandingsInfo.TrackTemp, InfoPosition.Hidden), new(StandingsInfo.AirTemp, InfoPosition.Hidden),
        new(StandingsInfo.Wetness, InfoPosition.Hidden), new(StandingsInfo.Wind, InfoPosition.Hidden),
        new(StandingsInfo.TimeOfDay, InfoPosition.Hidden), new(StandingsInfo.Sof, InfoPosition.Hidden),
        new(StandingsInfo.PitProjection, InfoPosition.Hidden),
    ];
}
