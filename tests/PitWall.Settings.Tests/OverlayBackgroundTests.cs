namespace PitWall.Settings.Tests;

public class OverlayBackgroundTests
{
    [Fact]
    public void Map_can_have_no_background_and_the_others_follow_the_opacity()
    {
        var settings = new AppSettings { OverlayOpacity = 0.7 };
        var profile = new Profile { Map = new TrackMapSettings { Background = false } };
        settings.BackgroundFor(profile, OverlayIds.Map).Should().Be(0);
        settings.BackgroundFor(profile, OverlayIds.Relative).Should().Be(settings.OpacityFor(profile.Overlay(OverlayIds.Relative)));
        settings.BackgroundFor(new Profile(), OverlayIds.Map).Should().Be(settings.OpacityFor(profile.Overlay(OverlayIds.Map)));
    }
}
