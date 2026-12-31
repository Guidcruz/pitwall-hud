namespace PitWall.Core.Calc;

/// <summary>
/// Carro próximo no Mapa (docs/05 §5.15, opção "Perto de mim"): distância pela pista, contando a virada da linha de
/// chegada, até <see cref="NearPct"/> da volta.
/// </summary>
public static class MapProximity
{
    /// <summary>Até que fração da volta, para a frente ou para trás, um carro conta como próximo (borda incluída).</summary>
    public const double NearPct = 0.08;

    /// <summary>Distância pela pista entre duas posições (LapDistPct, 0–1), pelo lado mais curto: 0,97 e 0,02 dão 0,05.</summary>
    public static double Distance(double pct, double otherPct)
    {
        var d = Math.Abs(pct - otherPct);
        return Math.Min(d, 1 - d);
    }

    /// <summary>
    /// A mesma distância com sinal, em fração da volta: positiva com o carro à frente de <paramref name="otherPct"/>,
    /// negativa atrás, sempre pelo lado mais curto (entre −0,5 e 0,5): 0,02 visto de 0,97 dá +0,05; 0,97 visto de 0,02
    /// dá −0,05. Usada pelo Radar e pelo Mapa em próximas curvas.
    /// </summary>
    public static double SignedDistance(double pct, double otherPct)
    {
        var d = pct - otherPct;
        if (d > 0.5)
            d -= 1;
        else if (d <= -0.5)
            d += 1;
        return d;
    }

    /// <summary>
    /// O carro em <paramref name="pct"/> está a até <see cref="NearPct"/> de você (<paramref name="myPct"/>). Escrito
    /// como "não passa do limite", igual ao filtro antigo do Mapa: um valor inválido (NaN) conta como próximo.
    /// </summary>
    public static bool IsNear(double pct, double myPct) => !(Distance(pct, myPct) > NearPct);
}
