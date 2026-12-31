namespace PitWall.Core.Calc;

/// <summary>
/// O tamanho da prévia nas telas de configurar (docs/03 §9, L.24: "Caber · 82%" / "Tamanho real" no Standings): em
/// "Caber", o overlay encolhe para caber inteiro na área da prévia, sem nunca crescer; a porcentagem é o tamanho na prévia
/// em relação ao de verdade na tela do jogo (com a escala do overlay já dentro do tamanho dele).
/// </summary>
public static class PreviewFit
{
    /// <summary>
    /// A escala que faz o overlay caber: a menor entre a largura e a altura, nunca acima de 1. Sem área ou sem tamanho
    /// ainda (o primeiro leiaute), 1.
    /// </summary>
    public static double Scale(double availableWidth, double availableHeight, double contentWidth, double contentHeight)
    {
        if (!(contentWidth > 0) || !(contentHeight > 0) || !(availableWidth > 0) || !(availableHeight > 0))
            return 1;
        return Math.Min(1, Math.Min(availableWidth / contentWidth, availableHeight / contentHeight));
    }

    /// <summary>
    /// A porcentagem do "Caber · N%", para baixo: 100 só quando o overlay cabe inteiro em tamanho real (82,9 % diz 82, para
    /// não prometer o tamanho real sem ele).
    /// </summary>
    public static int Percent(double availableWidth, double availableHeight, double contentWidth, double contentHeight) =>
        (int)Math.Floor(Scale(availableWidth, availableHeight, contentWidth, contentHeight) * 100 + 1e-9);
}
