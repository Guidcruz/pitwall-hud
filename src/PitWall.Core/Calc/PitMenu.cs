using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>O combustível do menu de pit comparado com o que o Combustível manda pôr (docs/05 §5.1.9).</summary>
public enum PitMenuFuelState
{
    /// <summary>Nada a comparar: não precisa abastecer, ou o jogo não informa o menu.</summary>
    None,

    /// <summary>O menu põe pelo menos o necessário.</summary>
    Enough,

    /// <summary>O menu põe menos que o necessário (em vermelho).</summary>
    Short,

    /// <summary>Precisa abastecer, mas o combustível está desmarcado no menu (em vermelho).</summary>
    Unchecked,
}

/// <param name="MenuLiters">Litros marcados no menu (também com o combustível desmarcado).</param>
public readonly record struct PitMenuFuel(PitMenuFuelState State, double MenuLiters)
{
    public static PitMenuFuel None { get; } = new(PitMenuFuelState.None, 0);

    /// <summary>Vermelho: o menu não põe o necessário.</summary>
    public bool Warn => State is PitMenuFuelState.Short or PitMenuFuelState.Unchecked;
}

/// <summary>
/// Compara o menu de pit com a caixa de pit do Combustível (docs/05 §5.1.9). Grátis, como tudo que serve para correr.
/// </summary>
public static class PitMenu
{
    /// <summary>
    /// O valor como a tela mostra, com 1 casa na unidade escolhida: 82,26 L → 82,3; 82,1 L em galões → 21,7. O menu e
    /// o necessário são comparados assim, para o que aparece igual não ficar vermelho (meia casa da unidade mostrada:
    /// 0,05 L em litros, 0,05 gal ≈ 0,19 L em galões).
    /// </summary>
    public static decimal Shown(double liters, double litersPerUnit = 1)
    {
        var value = liters / (litersPerUnit > 0 ? litersPerUnit : 1);
        return double.IsFinite(value) && Math.Abs(value) < 1e9
            ? Math.Round((decimal)value, 1, MidpointRounding.AwayFromZero)
            : 0;
    }

    /// <summary>
    /// Quanto a caixa de pit manda pôr: "Abastecer X", "Encher o tanque (+X)" ou o splash da parada obrigatória. Zero
    /// quando ela não manda abastecer (sem parada, "dá para chegar poupando", parada obrigatória sem abastecer).
    /// </summary>
    public static double Need(FuelPlan plan)
    {
        if (plan.Mandatory)
            return plan.NoStop ? 0 : Math.Max(0, plan.Add);
        if (plan.NoStop || plan.NeedSave)
            return 0;
        return Math.Max(0, plan.MultiStop ? plan.NextAdd : plan.Add);
    }

    /// <param name="needLiters">O que a caixa de pit manda pôr (<see cref="Need"/>).</param>
    /// <param name="menu">O menu de pit; nulo quando o jogo não informa.</param>
    /// <param name="litersPerUnit">Litros por unidade mostrada: 1 em litros, 3,785 em galões.</param>
    public static PitMenuFuel Compare(double needLiters, PitServiceRequest? menu, double litersPerUnit = 1)
    {
        if (menu is null || needLiters <= 0)
            return PitMenuFuel.None;
        var liters = menu.FuelToAddLiters;
        if ((menu.Flags & PitServiceFlags.Fuel) == 0)
            return new PitMenuFuel(PitMenuFuelState.Unchecked, liters);
        var shortOf = Shown(liters, litersPerUnit) < Shown(needLiters, litersPerUnit);
        return new PitMenuFuel(shortOf ? PitMenuFuelState.Short : PitMenuFuelState.Enough, liters);
    }
}
