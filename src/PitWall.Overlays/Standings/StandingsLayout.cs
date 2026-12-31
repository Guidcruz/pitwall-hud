using PitWall.Core.Calc;
using PitWall.Settings;

namespace PitWall.Overlays.Standings;

/// <summary>Chaves das células desenhadas (as do bloco de rating separado viram três).</summary>
public static class StandingsCell
{
    public const string ClassPosition = "cl";
    public const string RatingCombined = "rating";
    public const string IRating = "ir";
    public const string IRatingDelta = "irGain";
    public const string License = "lic";
}

/// <param name="WidthEm">Largura em em (base 13 px), igual ao mockup.</param>
/// <param name="HeaderKey">Chave do texto do cabeçalho (nulo = sem texto, ex.: status).</param>
public sealed record ColumnSpec(string Key, double WidthEm, string? HeaderKey);

/// <summary>
/// Colunas na ordem configurada, com larguras fixas: cabeçalho e linhas usam a mesma lista e ficam alinhados
/// (docs/04 · Ordem das colunas). "Cl" é sempre a primeira.
/// </summary>
public sealed record StandingsLayout(IReadOnlyList<ColumnSpec> Columns, StandingsSettings Settings)
{
    /// <summary>Espaço entre células e margem lateral da linha, em em.</summary>
    public const double GapEm = 0.5;
    public const double PaddingEm = 0.8;

    public double WidthEm => Columns.Sum(c => c.WidthEm) + GapEm * Math.Max(Columns.Count - 1, 0) + PaddingEm * 2;

    /// <summary>
    /// Onde fica uma célula na linha (em em, da borda esquerda do overlay): a margem lateral e, antes dela, as larguras e
    /// os espaços das outras. A tela de configurar marca a coluna do "?" aberto na prévia (docs/03 §9). Nulo quando a
    /// coluna não aparece agora.
    /// </summary>
    public (double LeftEm, double WidthEm)? Span(string key)
    {
        var left = PaddingEm;
        foreach (var column in Columns)
        {
            if (column.Key == key)
                return (left, column.WidthEm);
            left += column.WidthEm + GapEm;
        }
        return null;
    }

    /// <summary>Altura da linha: 2,3 em (compacta 1,85 em), docs/02.</summary>
    public double RowHeightEm => Settings.Density == Density.Compact ? 1.85 : 2.3;

    /// <param name="hasCountry">O jogo informa o país dos pilotos (sem isso a coluna some, docs/01 §Vários jogos).</param>
    /// <param name="trendAvailable">Tendência de ritmo pronta (cálculo 2.6).</param>
    /// <param name="teamRace">Corrida de equipe: a coluna Piloto alarga para o nome da equipe (docs/11).</param>
    /// <param name="session">
    /// O que vale na sessão (<see cref="TableSessionRules"/>): em treino, classificação e warmup saem posições ganhas,
    /// ±iR, intervalo e pit, e entra a melhor volta (com a opção ligada); sem ninguém com rating, sai o bloco
    /// Lic · iR · ±iR. Nulo = tudo o que está ligado.
    /// </param>
    public static StandingsLayout Build(StandingsSettings s, bool hasCountry, bool trendAvailable, bool teamRace = false,
        TableSessionRules? session = null)
    {
        s = ForSession(s, session ?? TableSessionRules.All);
        var columns = new List<ColumnSpec> { new(StandingsCell.ClassPosition, 2.4, "Std.Col.Cl") };
        var c = s.Columns;

        // Ordem salva + colunas novas (de versões futuras) no fim; chaves desconhecidas são ignoradas.
        var order = s.ColumnOrder.Where(StandingsColumn.DefaultOrder.Contains)
            .Concat(StandingsColumn.DefaultOrder.Where(k => !s.ColumnOrder.Contains(k)))
            .Distinct();

        foreach (var key in order)
        {
            switch (key)
            {
                case StandingsColumn.Status when c.Status:
                    columns.Add(new(key, 2.4, null));
                    break;
                case StandingsColumn.Overall when c.Overall:
                    columns.Add(new(key, 2.4, "Std.Col.Overall"));
                    break;
                case StandingsColumn.Number when c.Number:
                    columns.Add(new(key, 3.2, "Std.Col.Number"));
                    break;
                case StandingsColumn.Flag when c.Flag && hasCountry:
                    columns.Add(new(key, s.Flag == FlagFormat.Flag ? 1.9 : 2.6, null));
                    break;
                case StandingsColumn.Name:
                    columns.Add(new(key, NameWidth(s.Name switch
                    {
                        NameFormat.Full => 10.5,
                        NameFormat.Last => 7,
                        NameFormat.Abbreviation => 3.6,
                        _ => 8.8,
                    }, teamRace, s.TeamName), "Std.Col.Driver"));
                    break;
                case StandingsColumn.Car when c.Car:
                    columns.Add(new(key, s.Car switch
                    {
                        CarFormat.LogoModel => 11.2,
                        CarFormat.Model => 8.4,
                        CarFormat.Brand => 7.4,
                        CarFormat.Abbreviation => 3.4,
                        CarFormat.BrandModel => 12.4,
                        _ => 3.4,
                    }, "Std.Col.Car"));
                    break;
                case StandingsColumn.Rating:
                    AddRating(columns, s);
                    break;
                case StandingsColumn.Gained when c.Gained:
                    columns.Add(new(key, 2.8, "Std.Col.Gained"));
                    break;
                case StandingsColumn.Pit when c.Pit:
                    columns.Add(new(key, 3, "Std.Col.Pit"));
                    break;
                case StandingsColumn.Tire when c.Tire:
                    columns.Add(new(key, s.Tire switch
                    {
                        TireFormat.Icon => 2.6,
                        TireFormat.TextAge => 6.6,
                        TireFormat.AgeOnly => 3,
                        _ => 4.6,
                    }, "Std.Col.Tire"));
                    break;
                case StandingsColumn.Stint when c.Stint:
                    columns.Add(new(key, s.Stint switch { StintFormat.Time => 4.2, StintFormat.Both => 7.6, _ => 3.4 },
                        "Std.Col.Stint"));
                    break;
                case StandingsColumn.Last when c.Last:
                    columns.Add(new(key, 5.4, "Std.Col.Last"));
                    break;
                case StandingsColumn.Best when c.Best:
                    columns.Add(new(key, 5.4, "Std.Col.Best"));
                    break;
                case StandingsColumn.Gap when c.Gap:
                    columns.Add(new(key, OneDecimal(s) ? 4.2 : 5, "Std.Col.Gap"));
                    break;
                case StandingsColumn.Interval when c.Interval:
                    columns.Add(new(key, OneDecimal(s) ? 3.8 : 4.8, "Std.Col.Interval"));
                    break;
                case StandingsColumn.Trend when c.Trend && trendAvailable:
                    columns.Add(new(key, 4.6, "Std.Col.Trend"));
                    break;
            }
        }
        return new StandingsLayout(columns, s);
    }

    /// <summary>
    /// Gap e Intervalo com 1 casa (o padrão): as colunas ficam mais estreitas, 4,2 e 3,8 em (PAD-STD-4; "+125,4" e
    /// "Leader" cabem, conferido no StandingsFormatTests); com 3 casas, 5 e 4,8 em.
    /// </summary>
    private static bool OneDecimal(StandingsSettings s) => Core.Formatting.RaceFormat.TableGapDecimals(s.GapDecimals) == 1;

    /// <summary>
    /// iRating · ±iR · Licença: numa pílula só (padrão e gratuito: Lic · iR · ±iR na cor da licença) ou em colunas
    /// separadas. Largura da pílula estimada como no mockup (conteúdo mais longo de cada item).
    /// </summary>
    private static void AddRating(List<ColumnSpec> columns, StandingsSettings s)
    {
        var c = s.Columns;
        if (!c.License && !c.IRating && !c.IRatingDelta)
            return;

        var licLength = s.License switch { LicenseFormat.Letter => 1, LicenseFormat.SafetyRatingOnly => 4, _ => 6 };
        if (s.RatingGrouping == RatingGrouping.Separate)
        {
            if (c.License)
                columns.Add(new(StandingsCell.License, s.License switch
                {
                    LicenseFormat.Letter => 2.2,
                    LicenseFormat.SafetyRatingOnly => 3.2,
                    _ => 4.4,
                }, "Std.Col.License"));
            if (c.IRating)
                columns.Add(new(StandingsCell.IRating, s.IRating == IRatingFormat.Short ? 3.6 : 3.8, "Std.Col.IRating"));
            if (c.IRatingDelta)
                columns.Add(new(StandingsCell.IRatingDelta, 3.6, "Std.Col.IRatingDelta"));
            return;
        }

        var items = new List<int>();
        if (c.License) items.Add(licLength);
        if (c.IRating) items.Add(4);
        if (c.IRatingDelta) items.Add(3);
        var width = 0.9 + items.Sum(len => len * 0.62 * 0.85) + Math.Max(items.Count - 1, 0) * 1.0
                    + (c.IRatingDelta ? 0.5 : 0);
        columns.Add(new(StandingsCell.RatingCombined, Math.Round(Math.Max(width, 3) + 0.4, 2), "Std.Col.Rating"));
    }

    /// <summary>
    /// As colunas que a sessão não usa, desligadas numa cópia, e a melhor volta, ligada em treino e quali com a opção
    /// <see cref="StandingsSettings.BestOutsideRace"/> (a configuração salva não muda). A cópia fica no layout, e a pílula
    /// de rating é montada a partir dela: em treino, sem o selo do ±iR.
    /// </summary>
    public static StandingsSettings ForSession(StandingsSettings s, TableSessionRules session)
    {
        var c = s.Columns;
        var columns = c with
        {
            Gained = c.Gained && session.ShowPositionsGained,
            Pit = c.Pit && session.ShowPitStops,
            Interval = c.Interval && session.ShowInterval,
            IRating = c.IRating && session.ShowRating,
            License = c.License && session.ShowRating,
            IRatingDelta = c.IRatingDelta && session.ShowIRatingDelta,
            Best = session.BestLap(c.Best, s.BestOutsideRace),
        };
        return columns == c ? s : s with { Columns = columns };
    }

    /// <summary>Largura da coluna Piloto: com o nome da equipe ("Apex Endurance" ou "Apex Endurance · R. Almeida").</summary>
    public static double NameWidth(double driverWidth, bool teamRace, TeamNameMode mode) => !teamRace ? driverWidth : mode switch
    {
        TeamNameMode.Team => Math.Max(driverWidth, 9.5),
        TeamNameMode.Both => driverWidth + 8,
        _ => driverWidth,
    };
}
