using System.Globalization;

namespace PitWall.Core.Calc;

/// <summary>
/// Nível do controle de tração no Inputs (docs/04 §4, docs/05 §5.21). O jogo informa só a regulagem escolhida pelo
/// piloto, não quando o TC está agindo; a pílula mostra essa regulagem: "TC 3" em cor neutra com o TC ligado (sem
/// destaque: o destaque fica para a atuação), e a mesma pílula apagada, com um X no lugar do número, quando o carro
/// não tem TC ou ele está desligado (nível 0).
/// </summary>
public static class TractionControl
{
    /// <summary>O que aparece no lugar do número com a pílula apagada.</summary>
    public const string OffMark = "×";

    /// <summary>Maior nível aceito; acima disso o valor é tratado como este (nenhum carro chega perto).</summary>
    public const int MaxLevel = 99;

    /// <summary>
    /// Nível a partir da regulagem que o jogo manda (um número com casas decimais): arredondado para o inteiro mais
    /// próximo, com o meio para cima (2,5 vira 3). Nulo quando o carro não tem TC (a variável não existe) ou o valor
    /// não é um número; negativo vira 0 (desligado).
    /// </summary>
    public static int? Level(double? setting) =>
        setting is { } v && double.IsFinite(v)
            ? (int)Math.Round(Math.Clamp(v, 0, MaxLevel), MidpointRounding.AwayFromZero)
            : null;

    /// <summary>O TC está ligado (nível 1 ou mais): a pílula mostra o número, em cor neutra.</summary>
    public static bool IsOn(int? level) => level is >= 1;

    /// <summary>O que vai depois de "TC" na pílula: o número do nível, ou <see cref="OffMark"/> com ela apagada.</summary>
    public static string LevelText(int? level) =>
        level is { } n && IsOn(n) ? n.ToString(CultureInfo.InvariantCulture) : OffMark;
}
