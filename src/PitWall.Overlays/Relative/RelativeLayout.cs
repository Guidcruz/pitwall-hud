using PitWall.Core.Calc;
using PitWall.Overlays.Standings;
using PitWall.Settings;

namespace PitWall.Overlays.Relative;

/// <summary>
/// Colunas do Relative (docs/04 §2) na ordem salva, com as larguras do mockup Relative.dc.html. A faixa da cor da
/// classe fica sempre no início (fora da lista). O bloco iR/Lic usa a configuração do Standings.
/// </summary>
public sealed record RelativeLayout(IReadOnlyList<ColumnSpec> Columns, RelativeSettings Settings, StandingsSettings Rating)
{
    public const double StripeEm = 0.3;
    public const double GapEm = 0.5;
    public const double PaddingRightEm = 0.8;
    public const double RowHeightEm = 2.2;
    public const double PlayerRowHeightEm = 2.4;

    /// <summary>O gap em destaque (PAD-REL-2): 1,1 em, negrito, na fonte mono.</summary>
    public const double GapFontEm = 1.1;

    /// <summary>
    /// Coluna do gap com 1 casa (PAD-REL-3; era 4,4 em): cabe "−105,2" a 1,1 em, um gap de meia volta em Le Mans, também
    /// a 115 % (em 4,0 em passava 0,2 px). Os 3,6 em pedidos só cabiam até "−99,9".
    /// </summary>
    public const double GapWidthEm = 4.1;

    /// <summary>Com 3 casas: "−12,345" a 1,1 em.</summary>
    public const double GapWidthThreeDecimalsEm = 4.8;

    /// <param name="session">
    /// O que vale na sessão (<see cref="TableSessionRules"/>): sem ninguém com rating (contra a IA), a coluna da pílula
    /// some; em treino, classificação e warmup, a pílula fica sem o selo do ±iR. Nulo = tudo o que está ligado.
    /// </param>
    public static RelativeLayout Build(RelativeSettings r, StandingsSettings rating, bool trendAvailable, bool teamRace = false,
        TableSessionRules? session = null)
    {
        rating = StandingsLayout.ForSession(rating, session ?? TableSessionRules.All);
        var order = r.ColumnOrder.Where(RelativeColumn.DefaultOrder.Contains)
            .Concat(RelativeColumn.DefaultOrder.Where(k => !r.ColumnOrder.Contains(k)))
            .Distinct();
        var columns = new List<ColumnSpec>();
        foreach (var key in order)
        {
            switch (key)
            {
                case RelativeColumn.Position when r.Columns.Position:
                    columns.Add(new(key, 2.6, "Std.Col.Cl"));
                    break;
                case RelativeColumn.Number when r.Columns.Number:
                    columns.Add(new(key, 3, "Std.Col.Number"));
                    break;
                case RelativeColumn.Name:
                    columns.Add(new(key, StandingsLayout.NameWidth(r.Name switch
                    {
                        NameFormat.Full => 11.5,
                        NameFormat.Last => 8.5,
                        NameFormat.Abbreviation => 5.6,
                        _ => 10,
                    }, teamRace, rating.TeamName), "Std.Col.Driver"));
                    break;
                case RelativeColumn.Rating when r.Columns.Rating && RatingWidth(rating) is { } width:
                    columns.Add(new(key, width, "Std.Col.Rating"));
                    break;
                case RelativeColumn.Trend when r.Columns.Trend && trendAvailable:
                    columns.Add(new(key, 4.2, "Std.Col.Trend"));
                    break;
                case RelativeColumn.Gap when r.Columns.Gap:
                    columns.Add(new(key, r.GapDecimals >= 3 ? GapWidthThreeDecimalsEm : GapWidthEm, "Std.Col.Gap"));
                    break;
            }
        }
        return new RelativeLayout(columns, r, rating);
    }

    /// <summary>Mesma pílula do Standings; nulo se o Standings não mostra nenhum dos três itens.</summary>
    private static double? RatingWidth(StandingsSettings rating) =>
        StandingsLayout.Build(rating with { RatingGrouping = RatingGrouping.Combined }, false, false)
            .Columns.FirstOrDefault(c => c.Key == StandingsCell.RatingCombined)?.WidthEm;
}
