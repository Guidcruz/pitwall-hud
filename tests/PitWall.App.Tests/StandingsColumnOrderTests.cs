using PitWall.App.Pages.Config;
using PitWall.Settings;

namespace PitWall.App.Tests;

/// <summary>A lista "Ordem das colunas" do Standings (docs/04 §1).</summary>
public class StandingsColumnOrderTests
{
    [Fact]
    public void Best_lap_is_in_the_column_order_when_it_shows_in_practice_and_qualifying()
    {
        // Revisão da L.18, corrigido na L.19: com só a opção "Mostrar a melhor volta em treino e quali" ligada, a Melhor
        // aparece sozinha nessas sessões; a lista tem de mostrá-la para a pessoa mudar a posição dela.
        var onlyOutsideRace = new StandingsSettings { Columns = new StandingsColumns { Best = false }, BestOutsideRace = true };
        StandingsConfigViewModel.IsColumnListed(onlyOutsideRace, StandingsColumn.Best).Should().BeTrue();

        var never = onlyOutsideRace with { BestOutsideRace = false };
        StandingsConfigViewModel.IsColumnListed(never, StandingsColumn.Best).Should().BeFalse();

        var chosen = never with { Columns = new StandingsColumns { Best = true } };
        StandingsConfigViewModel.IsColumnListed(chosen, StandingsColumn.Best).Should().BeTrue();
        StandingsConfigViewModel.IsColumnListed(onlyOutsideRace, StandingsColumn.Gap)
            .Should().Be(onlyOutsideRace.Columns.Gap, "as outras colunas seguem só a escolha");
    }
}
