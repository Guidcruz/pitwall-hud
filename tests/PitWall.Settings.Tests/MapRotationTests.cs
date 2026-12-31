namespace PitWall.Settings.Tests;

/// <summary>O mapa do jogo gira cada pista do seu jeito: a rotação fica salva por pista (docs/04 §8).</summary>
public class MapRotationTests
{
    [Fact]
    public void Each_track_keeps_its_own_rotation()
    {
        var s = new TrackMapSettings { Rotation = 90 }
            .WithRotation("oulton-park-circuit-fosters", 270)
            .WithRotation("spa-francorchamps-grand-prix-pits", 0);
        s.RotationFor("oulton-park-circuit-fosters").Should().Be(270);
        s.RotationFor("spa-francorchamps-grand-prix-pits").Should().Be(0);
        s.RotationFor("interlagos-gp").Should().Be(90, "sem rotação própria, vale a geral");
        s.RotationFor(null).Should().Be(90);
    }

    [Fact]
    public void Without_a_track_it_changes_the_general_rotation()
    {
        var before = new TrackMapSettings().WithRotation("oulton-park-circuit-fosters", 270);
        var after = before.WithRotation(null, 180);
        after.Rotation.Should().Be(180);
        after.RotationFor("oulton-park-circuit-fosters").Should().Be(270);
        before.Rotation.Should().Be(0, "o registro antigo não muda");
    }
}
