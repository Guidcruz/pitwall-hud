using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Overlays.Preview;

namespace PitWall.Overlays.Tests;

/// <summary>
/// A prévia do Mapa e o modo edição (a corrida de exemplo) mostram o modo próximas curvas de forma coerente
/// (docs/04 §8): o seu carro na pista, o comprimento dela e carros dentro do trecho de 400 m.
/// </summary>
public class MapPreviewTests
{
    [Theory]
    [InlineData("race")]
    [InlineData("other")]
    [InlineData("side")]
    public void Every_map_scene_shows_next_turns_with_cars_in_the_stretch(string scenario)
    {
        var scene = SampleRace.Map(scenario);
        var snap = scene.Snapshot;
        scene.TrackMap.Should().NotBeNull();
        NextTurnsMap.Shows(true, snap).Should().BeTrue();

        var me = snap.PlayerCar!;
        var meters = snap.Session.TrackLengthKm * 1000;
        var stretch = NextTurnsMap.Stretch(400, meters);
        var inside = snap.Cars.Count(c => c.CarIdx != me.CarIdx
            && NextTurnsMap.TryOffset(c.LapDistPct, me.LapDistPct, meters, stretch, out _));
        inside.Should().BeGreaterThan(1, "a prévia precisa de carros em volta para mostrar o trecho");
    }

    [Fact]
    public void Side_scene_has_a_car_alongside_for_the_side_border()
    {
        var snap = SampleRace.Map("side").Snapshot;
        snap.Player.NearbyCars.Should().Be(NearbyCars.Left);
        Core.Calc.Radar.Alert(snap.Player.NearbyCars).Should().Be(RadarAlert.OneSide);
        SampleRace.MapScenarios.Should().Equal("race", "other", "side");
    }
}
