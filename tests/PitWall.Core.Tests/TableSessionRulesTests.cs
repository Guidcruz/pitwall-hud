using PitWall.Core.Calc;
using PitWall.Core.Model;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>
/// O que Standings e Relative mostram conforme a sessão (docs/04 §1 e §2, docs/11 §Tipos de sessão), da revisão dos
/// overlays de 2026-11-15: treino em Winton e corrida contra a IA em Oulton Park.
/// </summary>
public class TableSessionRulesTests
{
    /// <summary>Piloto da IA depois do conector: sem iRating e sem licença (o jogo manda 0 e "R 0.00").</summary>
    private static Driver Ai(int carIdx) => Driver(carIdx, iRating: null);

    [Theory]
    [InlineData(SessionKind.Practice, false)]
    [InlineData(SessionKind.Qualify, false)]
    [InlineData(SessionKind.Warmup, false)]
    [InlineData(SessionKind.Race, true)]
    [InlineData(SessionKind.Unknown, true)]
    public void Only_race_like_sessions_show_the_race_columns(SessionKind kind, bool race)
    {
        var rules = TableSessionRules.For(Session(kind, drivers: [Driver(1), Driver(2)]));

        rules.RaceSession.Should().Be(race);
        rules.ShowPositionsGained.Should().Be(race, "Pos (▲2) só em corrida");
        rules.ShowIRatingDelta.Should().Be(race, "±iR só em corrida");
        rules.ShowInterval.Should().Be(race, "Int só em corrida");
        rules.ShowPitStops.Should().Be(race, "Pit/paradas só em corrida");
        rules.LapColors.Should().Be(race, "cores por volta do Relative só em corrida");
        rules.ShowRating.Should().BeTrue("iR e licença valem em qualquer sessão com rating");
    }

    [Theory]
    [InlineData(SessionKind.Practice, true)]
    [InlineData(SessionKind.Qualify, true)]
    [InlineData(SessionKind.Warmup, true)]
    [InlineData(SessionKind.Race, false)]
    [InlineData(SessionKind.Unknown, false)]
    public void Best_lap_shows_by_itself_outside_the_race(SessionKind kind, bool added)
    {
        // L.18 (decisão do Guilherme de 2026-11-16): em treino, quali e warmup a tabela ordena pela melhor volta e não a
        // mostrava (PAD-STD-3). A regra só põe: com a coluna ligada, ela aparece em toda sessão.
        var rules = TableSessionRules.For(Session(kind, drivers: [Driver(1), Driver(2)]));

        rules.BestLap(chosen: false, outsideRace: true).Should().Be(added, "a opção ligada (o padrão) põe a coluna fora da corrida");
        rules.BestLap(chosen: false, outsideRace: false).Should().BeFalse("desligada, vale só a escolha da coluna");
        rules.BestLap(chosen: true, outsideRace: true).Should().BeTrue("a regra nunca tira a coluna");
        rules.BestLap(chosen: true, outsideRace: false).Should().BeTrue();
    }

    [Fact]
    public void Best_lap_does_not_depend_on_the_rating()
    {
        // Contra a IA (Oulton Park, sem ninguém com rating) o treino também ordena pela melhor volta.
        new TableSessionRules(RaceSession: false, HasRating: false).BestLap(false, true).Should().BeTrue();
        TableSessionRules.All.BestLap(false, true).Should().BeFalse("antes de saber a sessão, conta como corrida");
    }

    [Fact]
    public void Session_against_the_ai_has_no_rating()
    {
        // Oulton Park, 2026-11-14: 33 pilotos da IA e você numa sessão offline, ninguém com iR nem licença.
        var drivers = Enumerable.Range(0, 34).Select(Ai).ToArray();
        var rules = TableSessionRules.For(Session(SessionKind.Race, drivers: drivers));

        rules.HasRating.Should().BeFalse();
        rules.ShowRating.Should().BeFalse("sai o bloco Lic/iR/±iR");
        rules.ShowIRatingDelta.Should().BeFalse();
        rules.ShowPositionsGained.Should().BeTrue("é corrida: o resto continua");
        rules.ShowInterval.Should().BeTrue();
    }

    [Fact]
    public void One_rated_driver_is_enough_to_keep_the_rating()
    {
        TableSessionRules.AnyRated([Ai(1), Ai(2), Driver(3, iRating: 1350)]).Should().BeTrue();
        TableSessionRules.AnyRated([Ai(1), Ai(2) with { License = new License(LicenseClass.D, 2.5, "D 2.50") }])
            .Should().BeTrue("licença sem iRating (outro jogo) ainda é rating");
        TableSessionRules.AnyRated([Ai(1), Ai(2)]).Should().BeFalse();
    }

    [Fact]
    public void Nothing_hides_before_the_session_is_read()
    {
        TableSessionRules.AnyRated([]).Should().BeTrue("sem pilotos ainda não se sabe");
        TableSessionRules.For(SessionInfo.Empty).Should().Be(TableSessionRules.All);
    }

    [Fact]
    public void Cache_recomputes_only_when_the_session_changes()
    {
        var cache = new TableSessionRulesCache();
        var practice = Session(SessionKind.Practice, drivers: [Driver(1)]);
        var race = practice with { Kind = SessionKind.Race, SessionNum = 2 };

        cache.Update(null).Should().Be(TableSessionRules.All, "sem snapshot, tudo aparece");
        cache.Update(practice).RaceSession.Should().BeFalse();
        cache.Update(null).RaceSession.Should().BeFalse("sem snapshot novo, fica a sessão de antes");
        cache.Update(race).RaceSession.Should().BeTrue("da quali/treino para a corrida as colunas voltam sozinhas");
    }

    [Fact]
    public void Cache_does_not_allocate_per_table_update()
    {
        AllocationProbe.FewestBytes(() =>
        {
            var cache = new TableSessionRulesCache();
            var session = Session(SessionKind.Practice, drivers: Enumerable.Range(0, 32).Select(Ai).ToArray());
            cache.Update(session);
            var other = session with { SessionNum = 2 };
            return () =>
            {
                for (var i = 0; i < 10_000; i++)
                    // Muda de sessão de vez em quando: refaz sem alocar; a regra da melhor volta também não aloca.
                    _ = cache.Update(i % 1000 == 0 ? other : session).BestLap(chosen: false, outsideRace: true);
            };
        }).Should().Be(0);
    }
}
