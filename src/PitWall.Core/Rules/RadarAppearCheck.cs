using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Core.Rules;

/// <summary>O que decide o passo do "Aparecer" na sequência da prévia do Radar (docs/03 §9, L.24).</summary>
public enum RadarAppearTrigger
{
    /// <summary>"Sempre": aparece em toda a sessão marcada.</summary>
    Always,

    /// <summary>Um carro ao seu lado (vale no "Com carro ao lado" e no "Com carro chegando").</summary>
    Alongside,

    /// <summary>"Com carro ao lado" e ninguém ao lado.</summary>
    NoneAlongside,

    /// <summary>"Com carro chegando": o mais perto está dentro da distância escolhida (a borda conta).</summary>
    Within,

    /// <summary>"Com carro chegando": o mais perto está além da distância escolhida.</summary>
    Beyond,

    /// <summary>"Com carro chegando": ninguém que conte (ou não dá para medir a distância).</summary>
    NoneNear,
}

/// <summary>
/// A sequência da prévia do Radar (docs/03 §9: "Corrida está marcada → Carro a 11 m, dentro dos 15 m → O Radar aparece"):
/// a sessão escolhida na prévia está ou não no passo 1 ("Mostrar em"); o passo 2 ("Aparecer") e a Distância decidem pela
/// cena. A mesma regra do <see cref="VisibilityRules.ShouldShow"/>, com a distância de entrada (a da escolha; a folga de
/// saída é do Radar já aberto, que a prévia parada não tem).
/// </summary>
/// <param name="Session">A sessão da prévia.</param>
/// <param name="SessionMarked">A sessão está marcada no "Mostrar em" (<see cref="VisibilityRules.InSession"/>).</param>
/// <param name="NearestMeters">O carro mais perto, pela pista (infinito sem nenhum).</param>
/// <param name="LimitMeters">A Distância escolhida em metros (<see cref="Radar.ApproachMeters"/>).</param>
public readonly record struct RadarAppearCheck(
    SessionKind Session,
    bool SessionMarked,
    RadarAppear Appear,
    RadarAppearTrigger Trigger,
    double NearestMeters,
    double LimitMeters)
{
    /// <summary>O Radar aparece: a sessão está marcada e o passo 2 deixa.</summary>
    public bool Shows => SessionMarked && Trigger is RadarAppearTrigger.Always or RadarAppearTrigger.Alongside
        or RadarAppearTrigger.Within;

    /// <summary>A decisão para a cena da prévia (você ao volante, fora do pit; as regras automáticas não entram).</summary>
    public static RadarAppearCheck For(ShowIn showIn, RadarAppear appear, int approachCars, RaceSnapshot snap)
    {
        var marked = VisibilityRules.InSession(showIn, snap.Session.Kind);
        var limit = Radar.ApproachMeters(approachCars);
        var nearest = Radar.NearestMeters(snap);
        var (left, right) = Radar.Sides(snap.Player.NearbyCars);
        var alongside = left + right > 0;
        var trigger = appear switch
        {
            RadarAppear.Always => RadarAppearTrigger.Always,
            RadarAppear.CarsNearby => alongside ? RadarAppearTrigger.Alongside : RadarAppearTrigger.NoneAlongside,
            _ when alongside => RadarAppearTrigger.Alongside,
            _ when double.IsPositiveInfinity(nearest) => RadarAppearTrigger.NoneNear,
            // A borda conta (15 m entra), com 1 mm de folga, como no VisibilityRules.
            _ => nearest <= limit + 0.001 ? RadarAppearTrigger.Within : RadarAppearTrigger.Beyond,
        };
        return new RadarAppearCheck(snap.Session.Kind, marked, appear, trigger, nearest, limit);
    }
}
