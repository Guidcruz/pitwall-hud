namespace PitWall.Core.Calc;

/// <summary>Chuva na tela (o Sessão e a condição da pista nas barras do Standings e do Relative).</summary>
public static class Precipitation
{
    /// <summary>
    /// A chuva só aparece acima de 0,5 %: com menos, o arredondado daria "0% chuva" ao lado de "Seca". Um valor só para
    /// o Sessão e as barras (L.16).
    /// </summary>
    public const double ShownAbovePct = 0.5;
}
