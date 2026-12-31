using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Core.Tests;

/// <summary>
/// O combustível do menu de pit comparado com a caixa de pit (docs/05 §5.1.9, decisão de 2026-11-15), com o exemplo
/// "Na corrida" (abastecer 82,3 L) e o menu da corrida de conferência em Oulton Park (106 L, combustível marcado).
/// </summary>
public class PitMenuTests
{
    private static readonly FuelInputs Racing = new(61.4, 2.84, 41, 0.4, 90, 1, 100);
    private static readonly PitServiceFlags TiresAndFuel = PitServiceFlags.AllTires | PitServiceFlags.Fuel;

    private static FuelPlan Plan(FuelInputs i) => FuelCalculator.Compute(i)!;

    [Fact]
    public void Need_is_what_the_pit_box_says_to_add()
    {
        PitMenu.Need(Plan(Racing)).Should().BeApproximately(82.3, 0.05, "\"Abastecer 82,3 L\"");
        PitMenu.Need(Plan(Racing with { Lap = 59, FuelLiters = 5.2 })).Should().BeApproximately(87.4, 0.05);

        var multi = Plan(Racing with { Lap = 1, LapPct = 0, FuelLiters = 50 });
        multi.MultiStop.Should().BeTrue();
        PitMenu.Need(multi).Should().Be(multi.NextAdd, "várias paradas: \"Encher o tanque (+X)\"");
    }

    [Fact]
    public void Nothing_to_compare_without_a_stop_or_when_saving()
    {
        PitMenu.Need(Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2 })).Should().Be(0, "sem parada");
        PitMenu.Need(Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0 })).Should().Be(0,
            "\"dá para chegar poupando\": a caixa não manda abastecer");
    }

    [Fact]
    public void Mandatory_stop_compares_only_the_splash()
    {
        PitMenu.Need(Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2, MandatoryStop = true }))
            .Should().Be(0, "parada obrigatória sem abastecer");
        var splash = Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0, MandatoryStop = true });
        PitMenu.Need(splash).Should().Be(splash.Add).And.BePositive();
    }

    [Fact]
    public void Sixty_liters_in_the_menu_for_82_3_is_short()
    {
        var menu = PitMenu.Compare(82.3, new PitServiceRequest(TiresAndFuel, 60));
        menu.State.Should().Be(PitMenuFuelState.Short);
        menu.MenuLiters.Should().Be(60);
        menu.Warn.Should().BeTrue();
    }

    [Theory]
    [InlineData(106, PitMenuFuelState.Enough)]   // Oulton Park: o padrão do jogo é o tanque cheio
    [InlineData(82.3, PitMenuFuelState.Enough)]  // igual ao que a caixa mostra
    [InlineData(82.26, PitMenuFuelState.Enough)] // a caixa mostra 1 casa: 0,04 L a menos não é "menos"
    [InlineData(82.2, PitMenuFuelState.Short)]
    [InlineData(0, PitMenuFuelState.Short)]
    public void Liters_against_the_need(double menu, PitMenuFuelState expected) =>
        PitMenu.Compare(82.3, new PitServiceRequest(TiresAndFuel, menu)).State.Should().Be(expected);

    [Fact]
    public void In_gallons_what_shows_the_same_is_not_short()
    {
        // 82,1 L e 82,3 L aparecem os dois como "21,7 gal": não pode ficar vermelho (meia casa em galões ≈ 0,19 L).
        var menu = new PitServiceRequest(TiresAndFuel, 82.1);
        PitMenu.Compare(82.3, menu, Formatting.Units.LitersPerGallon).State.Should().Be(PitMenuFuelState.Enough);
        PitMenu.Compare(82.3, menu).State.Should().Be(PitMenuFuelState.Short, "em litros, 82,1 contra 82,3 é menos");

        // 81,9 L = 21,64 gal → "21,6" contra "21,7": menos.
        PitMenu.Compare(82.3, menu with { FuelToAddLiters = 81.9 }, Formatting.Units.LitersPerGallon).State
            .Should().Be(PitMenuFuelState.Short);
        PitMenu.Shown(82.1, Formatting.Units.LitersPerGallon).Should().Be(21.7m);
        PitMenu.Shown(82.26).Should().Be(82.3m);
    }

    [Fact]
    public void Fuel_unchecked_is_a_warning_and_keeps_the_liters()
    {
        // Oulton Park: depois do reabastecimento, o jogo tira a marca do combustível e mantém os 106 L.
        var menu = PitMenu.Compare(82.3, new PitServiceRequest(PitServiceFlags.AllTires | PitServiceFlags.FastRepair, 106));
        menu.State.Should().Be(PitMenuFuelState.Unchecked);
        menu.MenuLiters.Should().Be(106);
        menu.Warn.Should().BeTrue();
    }

    [Fact]
    public void No_menu_or_no_need_means_nothing_to_show()
    {
        PitMenu.Compare(82.3, null).Should().Be(PitMenuFuel.None, "o jogo não informa o menu");
        PitMenu.Compare(0, new PitServiceRequest(PitServiceFlags.None, 0)).State.Should().Be(PitMenuFuelState.None);
        PitMenu.Compare(0, new PitServiceRequest(TiresAndFuel, 60)).Warn.Should().BeFalse();
    }
}
