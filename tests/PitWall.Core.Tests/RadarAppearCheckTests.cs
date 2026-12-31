using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

/// <summary>
/// A sequência da prévia do Radar (docs/03 §9, L.24): "Corrida está marcada → Carro a 9 m, dentro dos 15 m → O Radar
/// aparece", com as distâncias do docs/05 §5.16 (2, 3 e 5 carros = 10, 15 e 25 m) e a mesma decisão do
/// <see cref="VisibilityRules.ShouldShow"/>. Pista de 5 km: 0,001 da volta = 5 m.
/// </summary>
public class RadarAppearCheckTests
{
    private static RaceSnapshot Snap(SessionKind kind, NearbyCars nearby, params CarState[] others)
    {
        var s = Snapshot(100, Session(kind) with { TrackLengthKm = 5 }, SessionPhase.Racing, [Car(0, pct: 0.5), .. others]);
        return s with { Player = s.Player with { NearbyCars = nearby } };
    }

    /// <summary>Um carro atrás de você, a tantos metros pela pista.</summary>
    private static CarState Behind(double meters) => Car(7, pct: 0.5 - meters / 5000);

    [Fact]
    public void The_example_of_the_spec_shows()
    {
        // "Corrida está marcada → Carro a 9 m, dentro dos 15 m → O Radar aparece"
        var check = RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsApproaching, 3, Snap(SessionKind.Race, NearbyCars.Clear, Behind(9)));
        check.SessionMarked.Should().BeTrue();
        check.Trigger.Should().Be(RadarAppearTrigger.Within);
        check.NearestMeters.Should().BeApproximately(9, 1e-6);
        check.LimitMeters.Should().Be(15);
        check.Shows.Should().BeTrue();
    }

    [Theory]
    [InlineData(2, 11, RadarAppearTrigger.Beyond)]
    [InlineData(3, 11, RadarAppearTrigger.Within)]
    [InlineData(3, 15, RadarAppearTrigger.Within)]
    [InlineData(3, 16, RadarAppearTrigger.Beyond)]
    [InlineData(5, 24, RadarAppearTrigger.Within)]
    public void The_distance_decides_when_approaching(int cars, double meters, RadarAppearTrigger expected)
    {
        // A borda conta: 15 m com 3 carros entra (docs/05 §5.16).
        var check = RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsApproaching, cars,
            Snap(SessionKind.Race, NearbyCars.Clear, Behind(meters)));
        check.Trigger.Should().Be(expected);
        check.LimitMeters.Should().Be(Radar.ApproachMeters(cars));
    }

    [Fact]
    public void A_session_that_is_not_marked_never_shows()
    {
        var check = RadarAppearCheck.For(ShowIn.Race, RadarAppear.Always, 3, Snap(SessionKind.Practice, NearbyCars.Left, Behind(5)));
        check.Session.Should().Be(SessionKind.Practice);
        check.SessionMarked.Should().BeFalse();
        check.Shows.Should().BeFalse();
    }

    [Fact]
    public void Each_mode_has_its_trigger()
    {
        var empty = Snap(SessionKind.Qualify, NearbyCars.Clear);
        var left = Snap(SessionKind.Qualify, NearbyCars.Left, Car(3, pct: 0.5004));
        RadarAppearCheck.For(ShowIn.All, RadarAppear.Always, 3, empty).Trigger.Should().Be(RadarAppearTrigger.Always);
        RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsNearby, 3, empty).Trigger.Should().Be(RadarAppearTrigger.NoneAlongside);
        RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsNearby, 3, left).Trigger.Should().Be(RadarAppearTrigger.Alongside);
        RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsApproaching, 3, left).Trigger.Should().Be(RadarAppearTrigger.Alongside);
        RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsApproaching, 3, empty).Trigger.Should().Be(RadarAppearTrigger.NoneNear);
        // Com carro ao lado, só quem está ao lado conta: um carro a 9 m atrás não basta.
        RadarAppearCheck.For(ShowIn.All, RadarAppear.CarsNearby, 3, Snap(SessionKind.Race, NearbyCars.Clear, Behind(9)))
            .Shows.Should().BeFalse();
    }

    [Fact]
    public void It_decides_like_the_overlay_manager()
    {
        // A prévia diz o que o Radar faria na pista: o mesmo ShouldShow, com as regras automáticas de fábrica.
        var scenes = new[]
        {
            Snap(SessionKind.Race, NearbyCars.Clear), Snap(SessionKind.Race, NearbyCars.Clear, Behind(9)),
            Snap(SessionKind.Race, NearbyCars.Clear, Behind(20)), Snap(SessionKind.Practice, NearbyCars.Right, Behind(3)),
            Snap(SessionKind.Qualify, NearbyCars.LeftAndRight), Snap(SessionKind.Warmup, NearbyCars.Clear, Behind(12)),
        };
        foreach (var snap in scenes)
        {
            foreach (var showIn in new[] { ShowIn.All, ShowIn.Race, ShowIn.Practice | ShowIn.Qualify })
            {
                foreach (var appear in Enum.GetValues<RadarAppear>())
                {
                    foreach (var cars in new[] { 2, 3, 5 })
                    {
                        var check = RadarAppearCheck.For(showIn, appear, cars, snap);
                        var shows = VisibilityRules.ShouldShow(showIn, new VisibilitySettings(), ConnectionState.Connected, snap,
                            requiresDriving: true, appear, Radar.ApproachMeters(cars));
                        check.Shows.Should().Be(shows, $"{snap.Session.Kind}, {showIn}, {appear}, {cars} carros");
                    }
                }
            }
        }
    }
}
