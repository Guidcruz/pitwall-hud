namespace PitWall.Core.Calc;

/// <summary>
/// Escala com que os overlays nascem num perfil novo e para onde volta o "Padrão" do modo edição (docs/05 §5.23), pela
/// altura da tela em pixels lógicos (a física dividida pela escala do Windows: um monitor que o Windows já aumenta não
/// ganha um segundo aumento, docs/11 §Monitores). Decisão do Guilherme de 2026-11-27 ("Não passar de 100%" e
/// "Fechado"), no lugar dos 115 % em telas altas de 2026-11-15:
/// <list type="bullet">
/// <item>a conta: 85 % × altura lógica ÷ 1080, no passo de 5 % mais perto (a escala do overlay anda em 5 %);</item>
/// <item>o piso: escala do overlay × escala do Windows ≥ 0,85, para o texto (base de 13 px) nunca ficar abaixo de uns
/// 11 pixels reais; se a conta der menos, sobe até o piso, no passo de 5 % de cima;</item>
/// <item>o teto: 100 %.</item>
/// </list>
/// Um perfil salvo mantém a escala que tem.
/// </summary>
public static class InitialOverlayScale
{
    /// <summary>A escala numa tela de 1080 px lógicos.</summary>
    public const double Base = 0.85;

    /// <summary>A altura lógica da conta, em pixels.</summary>
    public const double ReferenceHeight = 1080;

    /// <summary>O mínimo da escala do overlay vezes a do Windows (13 px × 0,85 ≈ 11 px reais).</summary>
    public const double MinRealScale = 0.85;

    /// <summary>O teto: nenhum perfil novo nasce acima de 100 %.</summary>
    public const double Max = 1.0;

    /// <summary>O passo da escala do overlay.</summary>
    public const double Step = 0.05;

    /// <summary>A escala com monitor desconhecido (altura zero ou escala do Windows inválida).</summary>
    public const double Normal = 1.0;

    /// <param name="heightPx">Altura do monitor em pixels físicos (o retângulo inteiro, com a barra de tarefas).</param>
    /// <param name="dpiScale">Escala do Windows naquele monitor: 1,0 = 100 %, 1,5 = 150 %.</param>
    public static double For(int heightPx, double dpiScale)
    {
        if (heightPx <= 0 || !double.IsFinite(dpiScale) || dpiScale <= 0)
            return Normal;
        var byHeight = Math.Round(Base * LogicalHeight(heightPx, dpiScale) / ReferenceHeight / Step,
            MidpointRounding.AwayFromZero) * Step;
        // A folga tira o erro da divisão (0,85 ÷ 1,0 ÷ 0,05 dá 17,000000000000004, que subiria para 18).
        var floor = Math.Ceiling(MinRealScale / dpiScale / Step - 1e-9) * Step;
        return Math.Round(Math.Min(Max, Math.Max(byHeight, floor)), 2);
    }

    /// <summary>As escalas fixas das pílulas, depois da da tela (decisão do Guilherme de 2026-11-27).</summary>
    public static readonly IReadOnlyList<int> FixedPills = [85, 100, 115];

    /// <summary>
    /// As pílulas de escala do modo edição e da Aparência da tela de configurar (D3 da L.34, decisão do Guilherme de
    /// 2026-11-27, "Recomendado"), em %: a primeira é a da tela onde o overlay está (<see cref="For"/>; "Tela · 70%"), e
    /// depois 85, 100 e 115, sem repetir a da tela (com a tela a 85 ou a 100, essa pílula já cobre o valor). Até ali, as
    /// pílulas eram 90, 100 e 115.
    /// </summary>
    public static IReadOnlyList<int> Pills(int screenPercent)
    {
        var pills = new List<int>(4) { screenPercent };
        foreach (var value in FixedPills)
        {
            if (value != screenPercent)
                pills.Add(value);
        }
        return pills;
    }

    /// <summary>
    /// A altura em pixels lógicos, a que decide a escala: a física dividida pela escala do Windows (1440 a 125 % dá 1152;
    /// 2160 a 150 % dá 1440). Sem altura, 0; com uma escala que o Windows não deu direito (zero, negativa, infinita ou
    /// NaN), a física, como a 100 %. Configurações › Tela dos overlays mostra esse número na faixa "Agora" (L.23).
    /// </summary>
    public static double LogicalHeight(int heightPx, double dpiScale)
    {
        if (heightPx <= 0)
            return 0;
        return double.IsFinite(dpiScale) && dpiScale > 0 ? heightPx / dpiScale : heightPx;
    }
}
