namespace PitWall.Core.Tracking;

/// <summary>
/// Encaixa um traçado gravado (norte para cima) no mapa oficial da pista, que vem girado como o mapa do jogo: a
/// rotação, a escala e a posição que melhor sobrepõem os pontos de mesma posição na volta (Procrustes), sem espelhar.
/// Assim o desenho não gira quando o gravado substitui o oficial. Conferido com Oulton Park e Lime Rock (erro de
/// 1–2% do tamanho da pista, linha de chegada no mesmo ponto). O oficial pode ter a linha de chegada em outro ponto
/// e até o sentido trocado (o desenho do jogo não diz o sentido): os dois são testados, com qualquer deslocamento.
/// </summary>
public static class TrackMapAlign
{
    /// <summary>Erro médio aceitável, em fração do tamanho da pista; acima disso não é a mesma configuração.</summary>
    public const double MaxError = 0.05;

    /// <summary>Como o gravado se encaixou (ou não) no oficial: para o log e para o diagnóstico.</summary>
    /// <param name="Error">Erro médio do melhor encaixe, em fração do tamanho da pista.</param>
    /// <param name="Shift">Deslocamento da linha de chegada do oficial em pontos (1 ponto = 0,5% da volta).</param>
    /// <param name="Reversed">O oficial está desenhado no sentido contrário ao da corrida.</param>
    public readonly record struct Alignment(double Error, int Shift, bool Reversed)
    {
        public bool Fits => Error <= MaxError;

        public static Alignment None => new(double.MaxValue, 0, false);
    }

    /// <summary>O gravado no sistema do oficial (com o pit lane); nulo se não encaixar.</summary>
    public static TrackMap? ToOfficial(TrackMap recorded, TrackMap official) => ToOfficial(recorded, official, out _);

    /// <summary>
    /// O gravado no sistema do oficial (com o pit lane); nulo se não encaixar. <paramref name="best"/> diz o erro do
    /// melhor encaixe mesmo quando não serve.
    /// </summary>
    public static TrackMap? ToOfficial(TrackMap recorded, TrackMap official, out Alignment best)
    {
        var a = official.Line;
        var b = recorded.Line;
        var n = a.Count;
        best = Alignment.None;
        if (n == 0 || b.Count != n)
            return null;

        Fit? bestFit = null;
        foreach (var reversed in new[] { false, true })
        {
            for (var shift = 0; shift < n; shift++)
            {
                var fit = Solve(a, b, shift, reversed);
                if (bestFit is null || fit.Error < bestFit.Value.Error)
                {
                    bestFit = fit;
                    best = new Alignment(fit.Error, shift, reversed);
                }
            }
        }
        if (bestFit is not { } f || f.Error > MaxError)
            return null;

        MapPoint Move(double x, double y)
        {
            var dx = x - f.Bx;
            var dy = y - f.By;
            return new MapPoint(f.Ax + f.Re * dx - f.Im * dy, f.Ay + f.Im * dx + f.Re * dy);
        }
        var line = b.Select(p => Move(p.X, p.Y)).ToArray();
        var pit = recorded.PitLane.Select(p =>
        {
            var m = Move(p.X, p.Y);
            return new PitPoint(m.X, m.Y, p.Pct);
        }).ToArray();
        var scale = Math.Sqrt(f.Re * f.Re + f.Im * f.Im);
        return new TrackMap(recorded.Key, line, pit, recorded.UnitsPerMeter * scale, Official: false, Aligned: true);
    }

    /// <param name="Re">Parte real de rotação × escala.</param>
    /// <param name="Im">Parte imaginária de rotação × escala.</param>
    private readonly record struct Fit(double Error, double Re, double Im, double Ax, double Ay, double Bx, double By);

    /// <summary>
    /// Melhor rotação + escala com o ponto i do gravado no lugar do ponto shift ± i do oficial (menos, se o oficial
    /// estiver no sentido contrário).
    /// </summary>
    private static Fit Solve(IReadOnlyList<MapPoint> a, IReadOnlyList<MapPoint> b, int shift, bool reversed)
    {
        var n = a.Count;
        var dir = reversed ? -1 : 1;
        MapPoint A(int i) => a[((shift + dir * i) % n + n) % n];
        double ax = 0, ay = 0, bx = 0, by = 0;
        for (var i = 0; i < n; i++)
        {
            ax += A(i).X;
            ay += A(i).Y;
            bx += b[i].X;
            by += b[i].Y;
        }
        ax /= n;
        ay /= n;
        bx /= n;
        by /= n;

        // z = Σ (a − ca)·conj(b − cb) / Σ |b − cb|², com números complexos (x + iy).
        double re = 0, im = 0, bb = 0, aa = 0;
        for (var i = 0; i < n; i++)
        {
            double pax = A(i).X - ax, pay = A(i).Y - ay, pbx = b[i].X - bx, pby = b[i].Y - by;
            re += pax * pbx + pay * pby;
            im += pay * pbx - pax * pby;
            bb += pbx * pbx + pby * pby;
            aa += pax * pax + pay * pay;
        }
        if (bb <= 0 || aa <= 0)
            return new Fit(double.MaxValue, 1, 0, ax, ay, bx, by);
        re /= bb;
        im /= bb;

        double err = 0;
        for (var i = 0; i < n; i++)
        {
            double pbx = b[i].X - bx, pby = b[i].Y - by;
            var ex = A(i).X - ax - (re * pbx - im * pby);
            var ey = A(i).Y - ay - (im * pbx + re * pby);
            err += ex * ex + ey * ey;
        }
        return new Fit(Math.Sqrt(err / aa), re, im, ax, ay, bx, by);
    }
}
