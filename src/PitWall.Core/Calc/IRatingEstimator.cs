namespace PitWall.Core.Calc;

/// <summary>
/// Estimativa de ganho de iRating (±iR) e SOF (docs/05 §5.7–5.8). Fórmula usada pela comunidade; é uma
/// aproximação do sistema do jogo e deve ser mostrada como estimativa. Calcular por classe.
/// </summary>
public static class IRatingEstimator
{
    /// <summary>BR1 = 1600 / ln 2.</summary>
    public static readonly double BR1 = 1600 / Math.Log(2);

    /// <summary>
    /// ±iR de cada piloto se a corrida terminasse agora.
    /// <paramref name="ratingsInOrder"/>[k] é o iRating de quem está na posição k+1 da classe; <paramref name="deltas"/>
    /// recebe o resultado na mesma ordem. Quem não largou ou desconectou deve vir no fim (perde como último).
    /// </summary>
    public static void Estimate(ReadOnlySpan<double> ratingsInOrder, Span<double> deltas)
    {
        var n = ratingsInOrder.Length;
        if (deltas.Length < n)
            throw new ArgumentException("deltas menor que ratingsInOrder", nameof(deltas));
        if (n == 0)
            return;

        // e^(−R/BR1) de cada piloto, calculado uma vez.
        Span<double> e = n <= 256 ? stackalloc double[n] : new double[n];
        for (var i = 0; i < n; i++)
            e[i] = Math.Exp(-ratingsInOrder[i] / BR1);

        for (var i = 0; i < n; i++)
        {
            // Soma inclui j = i (vale 0,5), por isso começa em −0,5.
            var expected = -0.5;
            for (var j = 0; j < n; j++)
            {
                var iBeatsJ = (1 - e[i]) * e[j];
                var jBeatsI = (1 - e[j]) * e[i];
                expected += iBeatsJ / (jBeatsI + iBeatsJ);
            }
            var position = i + 1;
            var fudge = (n / 2.0 - position) / 100;
            deltas[i] = (n - position - expected - fudge) * 200 / n;
        }
    }

    /// <summary>SOF = BR1 · ln(N / Σ e^(−R/BR1)). Zero se não houver pilotos.</summary>
    public static double StrengthOfField(ReadOnlySpan<double> ratings)
    {
        if (ratings.Length == 0)
            return 0;
        var sum = 0.0;
        foreach (var r in ratings)
            sum += Math.Exp(-r / BR1);
        return BR1 * Math.Log(ratings.Length / sum);
    }
}
