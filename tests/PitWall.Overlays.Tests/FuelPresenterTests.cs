using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Overlays.Common;
using PitWall.Overlays.Fuel;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Tests;

/// <summary>Textos dos 5 cenários do mockup Fuel.dc.html (docs/08 · Etapa 6 aceite).</summary>
[Collection("Loc")]
public class FuelPresenterTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly (int, double)[] Rivals =
        [(1, 0), (2, 1.902), (3, 5.33), (4, 8.019), (5, 11.204), (6, 13.381), (7, 19.77), (8, 55.115)];

    // "Na corrida": 90 voltas, volta 41 (40%), 61,4 L, média 2,84, tanque 100.
    private static readonly FuelContext Racing = new(SessionKind.Race, 61.4, 100, 100, 41, 0.4, 90, false,
        2.84, false, 2.91, null, false, (12.46, 6, Rivals));

    public FuelPresenterTests()
    {
        Loc.Instance.SetCulture(Pt);
    }

    /// <summary>
    /// O mockup com a grade inteira e a conta da parada: "Paradas" e "Esticar o stint" saíram do padrão em 2026-11-15, a
    /// conta em 2026-11-16 (PAD-FUEL-2).
    /// </summary>
    private static readonly FuelSettings Mockup = new() { Items = new FuelItems { Stops = true, Stretch = true, PitMath = true } };

    private static FuelDisplay Build(FuelContext c, FuelSettings? s = null) =>
        FuelPresenter.Build(c, s ?? Mockup, new PitLossParams(), Pt);

    [Fact]
    public void Default_grid_has_the_four_blocks()
    {
        // PAD-FUEL-1: as paradas já estão na linha da janela ("· 1 parada"), e esticar o stint é opção.
        var d = FuelPresenter.Build(Racing, new FuelSettings(), new PitLossParams(), Pt);
        d.Stats.Select(s => s.Key).Should().Equal("lapsTank", "avg", "last", "lapsLeft");
        d.WindowText.Should().Be("Janela: voltas 56–61 · 1 parada");
    }

    [Fact]
    public void Gallons_follow_the_units_setting()
    {
        var d = FuelPresenter.Build(Racing, new FuelSettings(), new PitLossParams(), Pt, PitWall.Core.Formatting.FuelUnit.Gallons);
        d.FuelText.Should().Be("16,2 gal");
        d.CapacityText.Should().Be("26 gal");
        d.AddText.Should().Be("Abastecer 21,7 gal");
        var stats = d.Stats.ToDictionary(x => x.Key);
        stats["avg"].Value.Should().Be("0,75 gal/v");
        stats["last"].Value.Should().Be("0,77 gal");
        stats["lapsTank"].Value.Should().Be("21,6"); // voltas não mudam com a unidade
    }

    [Fact]
    public void Racing_scenario()
    {
        var d = Build(Racing);
        d.LapLine.Should().Be("Volta 41/90");
        d.FuelText.Should().Be("61,4 L");
        d.CapacityText.Should().Be("100 L");
        d.PercentText.Should().Be("61%");
        d.PitHead.Should().Be("Próximo pit");
        d.AddText.Should().Be("Abastecer 82,3 L");
        d.WindowText.Should().Be("Janela: voltas 56–61 · 1 parada");
        d.ProjectionText.Should().Be("P9 (−3) da classe");
        d.ProjectionBreak.Should().Be("pit lane 18s + 82,3 L (~21s) + 4 pneus (~8s) = ~47s parado");
        d.ProjectionAlt.Should().Be("Sem trocar pneus: P8 (−2) · ~39s");
        d.BoxBanner.Should().BeFalse();
        d.Low.Should().BeFalse();

        var stats = d.Stats.ToDictionary(x => x.Key);
        stats["lapsTank"].Value.Should().Be("21,6");
        stats["avg"].Value.Should().Be("2,84 L/v");
        stats["avg"].Sub.Should().Be("últimas 5 voltas");
        stats["last"].Value.Should().Be("2,91 L");
        stats["last"].Sub.Should().Be("+0,07 vs média");
        stats["lapsLeft"].Value.Should().Be("49,6");
        stats["stops"].Value.Should().Be("1");
        stats["stretch"].Value.Should().Be("2,67 L/v");
        stats["stretch"].Sub.Should().Be("+2 voltas (−0,17 por volta)");
    }

    [Fact]
    public void Low_fuel_scenario()
    {
        var d = Build(Racing with { Lap = 59, FuelLiters = 5.2 });
        d.BoxBanner.Should().BeTrue();
        d.BoxText.Should().Be("ENTRE NO BOX NESTA VOLTA · 1,8 voltas no tanque");
        d.Low.Should().BeTrue();
        d.AddText.Should().Be("Abastecer 87,4 L");
        d.WindowText.Should().Be("Última volta possível: pare nesta volta (V59) · 1 parada");
        d.Alert.Should().BeTrue();
    }

    [Fact]
    public void Alert_for_the_sound_ignores_the_visual_options()
    {
        var quiet = new FuelSettings { RedBar = false, BoxBanner = false };
        var d = Build(Racing with { Lap = 59, FuelLiters = 5.2 }, quiet);
        d.Low.Should().BeFalse();
        d.BoxBanner.Should().BeFalse();
        d.Alert.Should().BeTrue();
        Build(Racing).Alert.Should().BeFalse();
    }

    [Fact]
    public void No_stop_scenario()
    {
        var d = Build(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2 });
        d.PitHead.Should().Be("Até a bandeirada");
        d.AddText.Should().Be("Sem parada necessária");
        d.WindowText.Should().Be("Sobra ~7,4 L na bandeirada (2,6 voltas de folga)");
        d.ShowProjection.Should().BeFalse();
        d.Stats.Single(s => s.Key == "stops").Sub.Should().Be("chega sem parar");
        d.Stats.Single(s => s.Key == "lapsTank").Sub.Should().Be("dá até a bandeirada");
        d.Compact.Last().Value.Should().Be("sobra 7,4 L");
    }

    [Fact]
    public void At_the_limit_scenario()
    {
        var d = Build(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0 });
        d.AddText.Should().Be("Dá para chegar poupando");
        d.WindowText.Should().Be("Meta: 2,74 L/v até o fim (−0,10 por volta) · ou parar para um splash de ~4,7 L");
        d.ShowProjection.Should().BeFalse();
        d.Stats.Single(s => s.Key == "stops").Sub.Should().Be("ou nenhuma, poupando");
    }

    [Fact]
    public void Mandatory_stop_scenario()
    {
        var d = Build(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2, MandatoryStop = true });
        d.PitHead.Should().Be("Próximo pit");
        d.AddText.Should().Be("Parada obrigatória · sem abastecer");
        d.WindowText.Should().Be("Pare quando quiser até a V29 · combustível já dá para chegar (sobra ~7,4 L)");
        d.ShowProjection.Should().BeTrue();
        d.ProjectionBreak.Should().StartWith("pit lane 18s + sem combustível + 4 pneus");
    }

    [Fact]
    public void Last_lap_equal_to_average_has_no_negative_zero()
    {
        var d = Build(Racing with { LastLapFuel = 2.84 - 1e-9 });
        d.Stats.Single(s => s.Key == "last").Sub.Should().Be("+0,00 vs média");
    }

    [Fact]
    public void Compact_line()
    {
        var d = Build(Racing);
        d.Compact.Select(c => $"{c.Label} {c.Value}").Should()
            .Equal("Tanque 61,4 L", "Voltas 21,6", "Média 2,84", "Abastecer +82,3 L");
    }

    [Fact]
    public void Practice_mode_shows_only_tank_average_last_lap_and_test_stint()
    {
        var d = Build(Racing with { Kind = SessionKind.Practice, TotalLaps = null, TestStintLaps = 7 });
        d.LapLine.Should().Be("Volta 41");
        d.Stats.Select(s => s.Key).Should().Equal("lapsTank", "avg", "last", "stint");
        d.Stats.Last().Value.Should().Be("7v");
        d.ShowPitBox.Should().BeFalse();
        d.Plan.Should().BeNull();
    }

    [Fact]
    public void Estimated_average_and_timed_race_are_marked()
    {
        var d = Build(Racing with { AverageEstimated = true, TotalLapsEstimated = true });
        d.LapLine.Should().Be("Volta 41/~90");
        d.Stats.Single(s => s.Key == "avg").Sub.Should().Be("estimado");
        d.Stats.Single(s => s.Key == "lapsLeft").Value.Should().Be("~49,6");
    }

    [Fact]
    public void Without_data_waits_for_the_first_lap()
    {
        var d = Build(Racing with { Average = null, LastLapFuel = null });
        d.Stats.Single(s => s.Key == "lapsTank").Value.Should().Be("—");
        d.Stats.Single(s => s.Key == "lapsTank").Sub.Should().Be("aguardando a 1ª volta");
        d.ShowPitBox.Should().BeFalse();
    }

    [Fact]
    public void The_number_is_split_out_to_be_big()
    {
        // A caixa de pit vem logo abaixo do cabeçalho com o número em 22 px (docs/04 §3, 2026-11-15).
        var d = Build(Racing);
        (d.AddBefore, d.AddValue, d.AddAfter).Should().Be(("Abastecer ", "82,3 L", ""));

        var multi = Build(Racing with { Lap = 1, LapPct = 0, FuelLiters = 50, Average = 2.84 });
        multi.Plan!.MultiStop.Should().BeTrue();
        multi.AddBefore.Should().Be("Encher o tanque (+");
        multi.AddAfter.Should().Be(")");

        var noStop = Build(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2 });
        (noStop.AddBefore, noStop.AddValue).Should().Be(("Sem parada necessária", ""), "sem número, a frase inteira");

        var off = Build(Racing, new FuelSettings { Items = new FuelItems { Add = false } });
        (off.AddBefore, off.AddValue, off.MenuText).Should().Be(("", "", ""));
    }

    [Fact]
    public void English_and_spanish_splits_keep_the_words_around_the_number()
    {
        FuelPresenter.AroundValue("Mandatory stop · {0} splash", "4,7 L").Should().Be(("Mandatory stop · ", "4,7 L", " splash"));
        FuelPresenter.AroundValue("Cargar {0}", "82,3 L").Should().Be(("Cargar ", "82,3 L", ""));
        FuelPresenter.AroundValue("Sem marcador", "1 L").Should().Be(("Sem marcador ", "1 L", ""));
    }

    [Fact]
    public void Pit_menu_short_is_red_next_to_the_number()
    {
        var menu = new PitServiceRequest(PitServiceFlags.AllTires | PitServiceFlags.Fuel, 60);
        var d = Build(Racing with { PitMenu = menu });
        d.MenuText.Should().Be("no menu: 60 L");
        d.MenuWarn.Should().BeTrue();

        var enough = Build(Racing with { PitMenu = menu with { FuelToAddLiters = 106 } });
        enough.MenuText.Should().Be("no menu: 106 L");
        enough.MenuWarn.Should().BeFalse();

        var gallons = FuelPresenter.Build(Racing with { PitMenu = menu }, new FuelSettings(), new PitLossParams(), Pt,
            PitWall.Core.Formatting.FuelUnit.Gallons);
        gallons.MenuText.Should().Be("no menu: 15,9 gal");

        // 82,1 L no menu para 82,3 L: em galões os dois aparecem como 21,7, e o menu não fica vermelho.
        var same = FuelPresenter.Build(Racing with { PitMenu = menu with { FuelToAddLiters = 82.1 } }, new FuelSettings(),
            new PitLossParams(), Pt, PitWall.Core.Formatting.FuelUnit.Gallons);
        same.AddValue.Should().Be("21,7 gal");
        same.MenuText.Should().Be("no menu: 21,7 gal");
        same.MenuWarn.Should().BeFalse();
    }

    [Fact]
    public void Pit_menu_without_fuel_checked_is_red()
    {
        var d = Build(Racing with { PitMenu = new PitServiceRequest(PitServiceFlags.AllTires, 106) });
        d.MenuText.Should().Be("no menu: sem abastecer");
        d.MenuWarn.Should().BeTrue();
    }

    [Fact]
    public void Pit_menu_shows_nothing_without_the_game_menu_or_without_a_refuel()
    {
        Build(Racing).MenuText.Should().BeEmpty("o jogo não informou o menu");
        var noStop = Build(Racing with
        {
            TotalLaps = 30,
            Lap = 12,
            FuelLiters = 60.2,
            PitMenu = new PitServiceRequest(PitServiceFlags.None, 0),
        });
        noStop.MenuText.Should().BeEmpty();
        noStop.MenuWarn.Should().BeFalse();
        Build(Racing with { Kind = SessionKind.Practice, TotalLaps = null, PitMenu = new PitServiceRequest(PitServiceFlags.None, 0) })
            .MenuText.Should().BeEmpty("treino não tem caixa de pit");
    }

    [Fact]
    public void Simultaneous_service_text()
    {
        var d = FuelPresenter.Build(Racing, new FuelSettings { Items = new FuelItems { PitMath = true } },
            new PitLossParams { Mode = PitServiceMode.Simultaneous }, Pt);
        d.ProjectionBreak.Should().Be("pit lane 18s + 82,3 L (~21s) com 4 pneus (~8s) ao mesmo tempo = ~39s parado");
        d.ProjectionText.Should().Be("P8 (−2) da classe");
    }

    [Fact]
    public void Pit_box_shows_only_where_you_rejoin_by_default()
    {
        // PAD-FUEL-2: no padrão, a caixa de pit fica com "Volta em P9 (−3) da classe"; o selo "cruzado com o Standings" e
        // as duas linhas da conta só com "Mostrar a conta" (ligado no Completo).
        new FuelItems().PitMath.Should().BeFalse();
        var d = FuelPresenter.Build(Racing, new FuelSettings(), new PitLossParams(), Pt);
        d.ShowProjection.Should().BeTrue();
        d.ProjectionText.Should().Be("P9 (−3) da classe");
        d.ShowPitMath.Should().BeFalse();
        d.ProjectionBreak.Should().BeEmpty();
        d.ProjectionAlt.Should().BeEmpty();

        var math = Build(Racing);
        math.ShowPitMath.Should().BeTrue();
        math.ProjectionText.Should().Be(d.ProjectionText, "a posição é a mesma com ou sem a conta");
        PackDefaults.Fuel(OverlayPack.Complete).Items.PitMath.Should().BeTrue();
        PackDefaults.Fuel(OverlayPack.Essential).Items.PitMath.Should().BeFalse();

        // Sem a posição após o pit, nem a conta.
        FuelPresenter.Build(Racing, new FuelSettings { Items = new FuelItems { PositionAfterPit = false, PitMath = true } },
            new PitLossParams(), Pt).ShowPitMath.Should().BeFalse();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Race_duration_comes_from_the_resx_and_reads_as_before(string culture)
    {
        // "min" e "h" eram fixos no código (auditoria de 2026-11-23, C11): os textos são os mesmos nos três idiomas, e o
        // planejador não muda de largura.
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        try
        {
            FuelPresenter.Duration(7200).Should().Be("2h");
            FuelPresenter.Duration(5400).Should().Be("1h30");
            FuelPresenter.Duration(3900).Should().Be("1h05");
            FuelPresenter.Duration(2700).Should().Be("45 min");
        }
        finally
        {
            Loc.Instance.SetCulture(Pt);
        }
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void The_pit_badge_text_comes_from_the_resx_and_is_the_same_width(string culture)
    {
        // "PIT" na coluna Pit do Standings e no painel de diagnóstico (C11): o mesmo texto nos três idiomas.
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        try
        {
            Loc.Instance["Std.InPit"].Should().Be("PIT");
        }
        finally
        {
            Loc.Instance.SetCulture(Pt);
        }
    }
}

[CollectionDefinition("Loc", DisableParallelization = true)]
public class LocCollection;
