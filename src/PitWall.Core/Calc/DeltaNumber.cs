using System.Globalization;

namespace PitWall.Core.Calc;

/// <summary>
/// O número grande do Delta (docs/05 §5.12): 2 casas e "—" quando a volta deixou de fazer sentido (carro parado na
/// pista, reboque, passagem pelo box). Decisões de 2026-11-15.
/// </summary>
public static class DeltaNumber
{
    /// <summary>Casas do número: a 30 Hz, a 3ª casa virava borrão.</summary>
    public const int Decimals = 2;

    /// <summary>Teto em segundos: acima disso o delta não diz mais nada sobre a volta.</summary>
    public const double CeilingSec = 30;

    /// <summary>Teto como fração do tempo da referência (30 %): numa pista curta, vem antes dos 30 s.</summary>
    public const double CeilingShare = 0.30;

    /// <summary>
    /// O teto: o menor entre 30 s e 30 % do tempo da referência; sem a referência, 30 s. Referência de 103,434 s
    /// (Oulton Park) → 30 s; de 60 s → 18 s.
    /// </summary>
    public static double Ceiling(double? referenceSec) =>
        referenceSec is > 0 and var r ? Math.Min(CeilingSec, CeilingShare * r) : CeilingSec;

    /// <summary>
    /// O delta que vale mostrar: nulo sem o delta do jogo ou quando |delta| passa do teto (o overlay mostra "—", a
    /// barra vazia e a volta prevista com "—"). Exatamente no teto ainda mostra.
    /// </summary>
    public static double? Shown(double? delta, double? referenceSec) =>
        delta is { } d && !double.IsNaN(d) && Math.Abs(d) <= Ceiling(referenceSec) ? d : null;

    /// <summary>
    /// O delta arredondado em centésimos, o meio para longe do zero: −0,342 → −34; +0,215 → +22; −0,004 → 0. É o que
    /// decide se o texto muda (e a cor: 0 fica na cor normal). A conta passa por <see cref="decimal"/> para o meio
    /// arredondar como se lê (0,215 em <see cref="double"/> vale 0,21499…); fora da faixa, satura.
    /// </summary>
    public static int Hundredths(double delta)
    {
        if (double.IsNaN(delta))
            return 0;
        if (Math.Abs(delta) >= 1e6)
            return delta < 0 ? -100_000_000 : 100_000_000;
        return (int)Math.Round((decimal)delta * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>"−0,34" / "+0,22" / "+0,00" (sinal de menos tipográfico, como no mockup).</summary>
    public static string Text(int hundredths, CultureInfo culture) =>
        (hundredths < 0 ? "−" : "+") + (Math.Abs(hundredths) / 100.0).ToString("0.00", culture);
}
