using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Overlays.Common;
using PitWall.Overlays.Fuel;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Tests;

/// <summary>Estratégia e planejador pré-corrida (docs/04 §3, docs/05 §5.1.7–5.1.8, docs/10).</summary>
[Collection("Loc")]
public class FuelStrategyPresenterTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly (int, double)[] Rivals =
        [(1, 0), (2, 1.902), (3, 5.33), (4, 8.019), (5, 11.204), (6, 13.381), (7, 19.77), (8, 55.115)];

    // "Na corrida": 90 voltas, volta 41 (40%), 61,4 L, média 2,84, tanque 100, 30 voltas válidas.
    private static readonly FuelContext Racing = new(SessionKind.Race, 61.4, 100, 100, 41, 0.4, 90, false,
        2.84, false, 2.91, null, false, (12.46, 6, Rivals), ValidLaps: 30);

    private static readonly FuelContext Tight = Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0, ValidLaps = 10 };
    private static readonly FuelContext Sprint = Tight with { FuelLiters = 60.2 };

    public FuelStrategyPresenterTests()
    {
        Loc.Instance.SetCulture(Pt);
    }

    private static FuelDisplay Build(FuelContext c, FuelSettings? s = null) =>
        FuelPresenter.Build(c, s ?? new FuelSettings(), new PitLossParams(), Pt);

    [Fact]
    public void Early_late_and_save_mid_race()
    {
        var d = Build(Racing);
        d.ShowStrategy.Should().BeTrue();
        d.Strategy.Should().HaveCount(3);
        var (early, late, save) = (d.Strategy![0], d.Strategy[1], d.Strategy[2]);

        early.Title.Should().Be("Parar cedo · V56");
        early.Head.Should().Be("P9 (−3)");
        early.Line.Should().Be("+82,3 L · ~47s parado · stint final de 34 voltas");
        early.Note.Should().StartWith("Vale se seus pneus estão gastos");

        late.Title.Should().Be("Parar tarde · V61");
        late.Line.Should().Be("+82,3 L · ~47s parado · stint final de 29 voltas");

        // docs/10: na corrida, X 0,15 → 3,0 L a menos · −0,75 s no pit · custo ~6 s → não compensa.
        save.Title.Should().Be("Poupar 0,15 L/v");
        save.Head.Should().Be("não compensa");
        save.HeadTone.Should().Be(Tone.Bad);
        save.Highlight.Should().BeFalse();
        save.Line.Should().Be("Meta 2,69 L/v até a V61 · 3,0 L a menos (−0,75s no pit)");
        save.Note.Should().Be("Custa ~6s na pista. Só vale para esticar o stint em +1 volta se a janela estiver apertada.");
    }

    [Fact]
    public void Saving_avoids_the_stop_at_the_limit()
    {
        // docs/10: no limite, X 0,15 → compensa · ganho ~22 s.
        var save = Build(Tight).Strategy!.Single(c => c.Title.StartsWith("Poupar"));
        save.Head.Should().Be("compensa");
        save.HeadTone.Should().Be(Tone.Good);
        save.Highlight.Should().BeTrue();
        save.Line.Should().Be("Meta 2,69 L/v até o fim · evita a parada (−~27s)");
        save.Note.Should().Be("Custa ~6s na pista tirando o pé antes das frenagens. Ganho estimado: ~22s.");
    }

    [Fact]
    public void Options_choose_the_cards_the_amount_and_the_place()
    {
        var s = new FuelSettings { StrategyEarly = false, SaveLitersPerLap = 0.20, StrategyPlacement = StrategyPlacement.Side };
        var d = Build(Racing, s);
        d.Strategy!.Select(c => c.Title).Should().Equal("Parar tarde · V61", "Poupar 0,20 L/v");
        d.StrategyBelow.Should().BeFalse();
        Build(Racing).StrategyBelow.Should().BeTrue("abaixo é o padrão: ao lado cobre o Relative na posição padrão");
    }

    [Fact]
    public void Strategy_and_planner_work_without_a_license()
    {
        // GR-020: antes a versão gratuita nunca via a estratégia nem o planejador; agora são de todos, com os padrões de
        // hoje (o FuelPresenter nem recebe mais a licença).
        var d = Build(Racing);
        d.ShowStrategy.Should().BeTrue();
        d.Strategy.Should().NotBeEmpty();
        Build(PreRace(Saved(2.81, 4))).PreRace.Should().NotBeNull();
    }

    [Fact]
    public void Hidden_item_compact_layout_or_alert_hide_the_strategy()
    {
        Build(Racing, new FuelSettings { Items = new FuelItems { Strategy = false } }).ShowStrategy.Should().BeFalse();
        Build(Racing, new FuelSettings { Layout = FuelLayout.Compact }).ShowStrategy.Should().BeFalse();
        // Combustível baixo / última volta para parar: só o alerta importa.
        Build(Racing with { Lap = 59, FuelLiters = 5.2 }).ShowStrategy.Should().BeFalse();
    }

    [Fact]
    public void Waits_for_two_valid_laps()
    {
        Build(Racing with { ValidLaps = 1 }).ShowStrategy.Should().BeFalse();
        var d = Build(Racing with { ValidLaps = 1 }, new FuelSettings { HideStrategyWithoutStop = false });
        d.ShowStrategy.Should().BeTrue();
        d.Strategy.Should().BeEmpty();
        d.StrategyMessage.Should().Be("Compara as opções depois de 2 voltas válidas.");
    }

    [Fact]
    public void No_stop_race_hides_it_unless_the_option_is_off()
    {
        Build(Sprint).ShowStrategy.Should().BeFalse();
        var d = Build(Sprint, new FuelSettings { HideStrategyWithoutStop = false });
        d.ShowStrategy.Should().BeTrue();
        d.StrategyMessage.Should().Be("Sem parada nesta corrida: nada a comparar.");
    }

    [Fact]
    public void Mandatory_stop_brings_it_back_without_saving()
    {
        // docs/05 §5.1.5: com parada obrigatória, a estratégia volta e "Poupar" some.
        var d = Build(Sprint with { MandatoryStop = true });
        d.ShowStrategy.Should().BeTrue();
        d.Strategy!.Select(c => c.Title).Should().Equal("Parar cedo · V13", "Parar tarde · V29");
        d.Strategy![0].Line.Should().StartWith("sem abastecer · ~26s parado");
    }

    [Fact]
    public void Planner_before_the_start()
    {
        // docs/10: 90 voltas, 2,81 L/v, margem 1, tanque 100 → 2 paradas · largar com 85,2 L.
        var p = Build(PreRace(Saved(2.81, 4))).PreRace!;
        p.CarTrack.Should().Be("Ferrari 296 GT3 · Interlagos GP");
        p.ConsumptionLabel.Should().Be("Consumo salvo");
        p.Consumption.Should().Be("2,81 L/v");
        p.ConsumptionSub.Should().Be("4 corridas");
        p.Race.Should().Be("90 voltas");
        p.RaceSub.Should().BeEmpty();
        p.Stops.Should().Be("2");
        p.StopsSub.Should().Be("tanque 100 L");
        p.Start.Should().Be("85,2 L");
        p.StartNote.Should().Be("divide igual entre 3 stints · margem de 1 volta");
    }

    [Fact]
    public void Planner_without_saved_consumption_explains_how_it_learns()
    {
        // docs/05 §5.1.8: o planejador usa o consumo salvo; o L/h do grid enganaria.
        var p = Build(PreRace(null) with { AverageEstimated = true }).PreRace!;
        p.HasNumbers.Should().BeFalse();
        p.CarTrack.Should().Be("Ferrari 296 GT3 · Interlagos GP");
        p.Message.Should().Be("Ainda sem consumo salvo deste carro nesta pista. O planejador aprende ao fim de cada corrida.");
    }

    [Fact]
    public void Planner_short_race_starts_with_what_it_needs()
    {
        var p = Build(PreRace(Saved(2.84, 2)) with { TotalLaps = 20 }).PreRace!;
        p.HasNumbers.Should().BeTrue();
        p.Stops.Should().Be("Nenhuma");
        p.Start.Should().Be("59,6 L");
        p.StartNote.Should().Be("dá a corrida toda, com margem de 1 volta");
    }

    [Fact]
    public void Planner_for_a_timed_race()
    {
        var c = PreRace(Saved(2.81, 1)) with
        {
            TotalLaps = 82,
            TotalLapsEstimated = true,
            Planner = new PlannerContext("Ferrari 296 GT3 · Interlagos GP", Saved(2.81, 1), 7200),
        };
        var p = Build(c).PreRace!;
        p.Race.Should().Be("~82 voltas");
        p.RaceSub.Should().Be("2h · estimado");
        p.ConsumptionSub.Should().Be("1 corrida");
    }

    [Fact]
    public void Planner_can_be_turned_off()
    {
        Build(PreRace(Saved(2.81, 4)), new FuelSettings { ShowPlanner = false }).PreRace.Should().BeNull();
        Build(Racing).PreRace.Should().BeNull("depois da largada, o planejador some");
    }

    private static FuelContext PreRace(SavedConsumption? saved) => Racing with
    {
        FuelLiters = 100,
        Lap = 1,
        LapPct = 0,
        ValidLaps = 0,
        Standing = null,
        Planner = new PlannerContext("Ferrari 296 GT3 · Interlagos GP", saved, null),
    };

    private static SavedConsumption Saved(double perLap, int count) =>
        new("ferrari-296-gt3@interlagos-grand-prix", "Ferrari 296 GT3", "Interlagos Grand Prix",
            [new FuelRace(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), perLap, 30, 87.8)], count);
}
