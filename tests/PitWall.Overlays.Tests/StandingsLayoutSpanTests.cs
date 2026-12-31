using PitWall.Overlays.Standings;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Onde fica cada coluna na linha do Standings (<see cref="StandingsLayout.Span"/>): a tela de configurar marca a coluna do
/// "?" aberto na prévia (docs/03 §9, L.22).
/// </summary>
public class StandingsLayoutSpanTests
{
    [Fact]
    public void Columns_start_after_the_margin_and_the_ones_before()
    {
        var layout = StandingsLayout.Build(new StandingsSettings(), hasCountry: true, trendAvailable: false);
        // "Cl" é sempre a primeira, logo depois da margem lateral de 0,8 em.
        layout.Span(StandingsCell.ClassPosition).Should().Be((StandingsLayout.PaddingEm, 2.4));
        // Cada coluna começa onde a anterior acaba mais o espaço de 0,5 em.
        var previous = layout.Columns.Zip(layout.Columns.Skip(1));
        foreach (var (before, after) in previous)
        {
            var a = layout.Span(before.Key)!.Value;
            var b = layout.Span(after.Key)!.Value;
            b.LeftEm.Should().BeApproximately(a.LeftEm + a.WidthEm + StandingsLayout.GapEm, 1e-9);
        }
        // A última termina na largura menos a margem.
        var last = layout.Span(layout.Columns[^1].Key)!.Value;
        (last.LeftEm + last.WidthEm + StandingsLayout.PaddingEm).Should().BeApproximately(layout.WidthEm, 1e-9);
    }

    [Fact]
    public void A_column_that_is_off_has_no_span()
    {
        var layout = StandingsLayout.Build(new StandingsSettings(), hasCountry: true, trendAvailable: false);
        layout.Span(StandingsColumn.Overall).Should().BeNull("a Posição geral nasce desligada");
        layout.Span(StandingsColumn.Stint)!.Value.WidthEm.Should().Be(3.4);
    }
}
