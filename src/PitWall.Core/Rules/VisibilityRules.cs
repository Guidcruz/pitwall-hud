using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.Core.Rules;

/// <summary>
/// "Mostrar em" de cada overlay (docs/00, docs/03 §1): em quais sessões ele aparece, três marcações livres desde a L.19
/// (decisão do Guilherme de 2026-11-17). O warmup conta como treino; numa sessão que o app não reconhece, o overlay
/// aparece se houver alguma marcada (<see cref="VisibilityRules.InSession"/>). Até a versão 4 do perfil eram três
/// escolhas fixas ("Sempre no carro", "Quali e corrida", "Só em corrida"); o SettingsMigrator converte.
/// </summary>
[Flags]
public enum ShowIn
{
    /// <summary>Nenhuma marcada: o overlay não aparece em sessão nenhuma (a tela não deixa chegar aqui).</summary>
    None = 0,

    /// <summary>Treino (e warmup).</summary>
    Practice = 1,

    /// <summary>Quali.</summary>
    Qualify = 2,

    /// <summary>Corrida.</summary>
    Race = 4,

    /// <summary>As três: o padrão dos 9 overlays num perfil novo (decisão de 2026-11-17).</summary>
    All = Practice | Qualify | Race,
}

/// <summary>
/// "Aparecer" do Radar (docs/04 §7, docs/05 §5.16), dentro das sessões marcadas no "Mostrar em". Até a L.19 eram
/// escolhas do próprio "Mostrar em" do Radar.
/// </summary>
public enum RadarAppear
{
    /// <summary>Sempre (no carro, nas sessões marcadas).</summary>
    Always,

    /// <summary>Com carro ao lado: some 1 s depois que ninguém está ao lado (<see cref="VisibilityRules.NearbyHideDelaySec"/>).</summary>
    CarsNearby,

    /// <summary>
    /// Com carro chegando (o padrão desde a L.16): aparece com um carro a até a distância escolhida, à frente ou atrás,
    /// ou ao lado; sai só acima da distância mais a folga e some 2 s depois (<see cref="ApproachHold"/>).
    /// </summary>
    CarsApproaching,
}

/// <summary>
/// Regras automáticas globais (Overlays › Regras automáticas, docs/01). A antiga "Mostrar só em sessões de corrida" saiu
/// na L.19 (decisão do Guilherme de 2026-11-17): ficou duplicada com as marcações do "Mostrar em", e o perfil antigo
/// com ela ligada vira só "Corrida" nos 9 overlays (SettingsMigrator).
/// </summary>
public sealed record VisibilitySettings
{
    public bool HideOutOfCar { get; init; } = true;
    public bool HideInReplay { get; init; } = true;
    public bool HideWhenGameClosed { get; init; } = true;

    /// <summary>Usar o layout de VR quando o headset estiver ativo (futuro, docs/01).</summary>
    public bool UseVrLayout { get; init; }
}

public static class VisibilityRules
{
    /// <summary>Atraso para o Radar sumir depois que o carro ao lado sai (docs/05 §5.16).</summary>
    public const double NearbyHideDelaySec = 1;

    /// <summary>Atraso para o Radar sumir em "com carro chegando", depois que o último carro sai (docs/05 §5.16).</summary>
    public const double ApproachHideDelaySec = 2;

    /// <summary>
    /// Se um overlay ligado deve aparecer agora. Modo edição, "esconder todos" e o atraso e a folga do Radar
    /// (<see cref="HideDelay"/>, <see cref="ApproachHold"/>) são tratados por quem chama. Não aloca: roda a cada passo
    /// do gerenciador dos overlays, para cada janela.
    /// </summary>
    /// <param name="showIn">As sessões marcadas no "Mostrar em" (<see cref="InSession"/>).</param>
    /// <param name="requiresDriving">
    /// Inputs e Radar: só com você ao volante. Os outros também aparecem numa corrida de equipe enquanto você assiste
    /// o carro da equipe com outro piloto (docs/11 §Corridas de equipe).
    /// </param>
    /// <param name="appear">O "Aparecer" do Radar; os outros overlays ficam no <see cref="RadarAppear.Always"/>.</param>
    /// <param name="approachMeters">
    /// "Com carro chegando": até quantos metros pela pista um carro faz o Radar aparecer agora (a distância escolhida,
    /// ou ela mais a folga enquanto já há carro dentro, <see cref="ApproachHold.Threshold"/>).
    /// </param>
    public static bool ShouldShow(ShowIn showIn, VisibilitySettings rules, ConnectionState state, RaceSnapshot? s,
        bool requiresDriving = false, RadarAppear appear = RadarAppear.Always, double approachMeters = 0)
    {
        if (state != ConnectionState.Connected || s is null)
            return !rules.HideWhenGameClosed;

        var driving = s.Player.IsOnTrack && !s.Player.InGarage;
        var inCar = driving || (s.Session.IsTeamRace && s.Player.IsOnTrackCar && !s.Player.InGarage);
        if (rules.HideOutOfCar && !inCar)
            return false;
        if (requiresDriving && !driving)
            return false;
        if (rules.HideInReplay && s.State.IsReplay)
            return false;
        if (!InSession(showIn, s.Session.Kind))
            return false;

        return appear switch
        {
            RadarAppear.CarsNearby => inCar && IsAlongside(s.Player.NearbyCars),
            // Sem o comprimento da pista ou com você no pit lane, Radar.NearestMeters é infinito: vale só o "ao lado". A
            // borda conta (15 m entra), com 1 mm de folga para o arredondamento da fração da volta.
            RadarAppear.CarsApproaching => inCar
                && (IsAlongside(s.Player.NearbyCars) || Calc.Radar.NearestMeters(s) <= approachMeters + 0.001),
            _ => true,
        };
    }

    /// <summary>
    /// Se a sessão está entre as marcadas no "Mostrar em" (decisão de 2026-11-17): treino e warmup pela marcação Treino,
    /// quali pela Quali, corrida pela Corrida. Uma sessão que o app não reconhece mostra o overlay se qualquer marcação
    /// estiver ligada, para nada sumir por engano.
    /// </summary>
    public static bool InSession(ShowIn showIn, SessionKind kind) => kind switch
    {
        SessionKind.Practice or SessionKind.Warmup => (showIn & ShowIn.Practice) != 0,
        SessionKind.Qualify => (showIn & ShowIn.Qualify) != 0,
        SessionKind.Race => (showIn & ShowIn.Race) != 0,
        _ => (showIn & ShowIn.All) != 0,
    };

    private static bool IsAlongside(NearbyCars nearby) => nearby is NearbyCars.Left or NearbyCars.Right
        or NearbyCars.LeftAndRight or NearbyCars.TwoLeft or NearbyCars.TwoRight;
}
