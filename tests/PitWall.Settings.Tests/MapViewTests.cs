using System.Text.Json;

namespace PitWall.Settings.Tests;

/// <summary>Visão do Mapa (docs/04 §8): próximas curvas é o padrão, também para os perfis já salvos.</summary>
public class MapViewTests
{
    [Fact]
    public void New_profile_opens_in_next_turns_round_with_400_m_and_the_side_border()
    {
        var map = new Profile().Map;
        map.View.Should().Be(MapView.NextTurns);
        map.AheadMeters.Should().Be(400);
        map.Shape.Should().Be(MapShape.Round);
        map.SideBorder.Should().BeTrue();
        TrackMapSettings.AheadChoices.Should().Equal(200, 400, 800);
    }

    [Fact]
    public void Saved_profile_without_the_view_opens_in_next_turns_and_keeps_the_rest()
    {
        // Um perfil gravado antes da L.9: o Mapa sem "view", "aheadMeters", "shape" e "sideBorder".
        const string json = """
            {
              "schemaVersion": 2,
              "name": "Antigo",
              "map": {
                "items": { "highlightMe": false, "numbers": true },
                "filter": "Near",
                "rotation": 90,
                "rotationByTrack": { "oulton-park-circuit-fosters": 270 },
                "background": false
              }
            }
            """;
        var profile = SettingsMigrator.Migrate(JsonSerializer.Deserialize<Profile>(json, JsonStore.Options)!);
        var map = profile.Map;
        map.View.Should().Be(MapView.NextTurns);
        map.AheadMeters.Should().Be(400);
        map.Shape.Should().Be(MapShape.Round);
        map.SideBorder.Should().BeTrue();
        // O resto fica como estava e volta a valer na pista inteira.
        map.Items.HighlightMe.Should().BeFalse();
        map.Filter.Should().Be(MapFilter.Near);
        map.RotationFor("oulton-park-circuit-fosters").Should().Be(270);
        map.Background.Should().BeFalse();
    }

    [Fact]
    public void Choices_round_trip_through_the_profile_file()
    {
        var profile = new Profile { Map = new TrackMapSettings { View = MapView.WholeTrack, AheadMeters = 800, Shape = MapShape.Rectangle, SideBorder = false } };
        var json = JsonSerializer.Serialize(profile, JsonStore.Options);
        json.Should().Contain("\"view\": \"WholeTrack\"").And.Contain("\"aheadMeters\": 800").And.Contain("\"shape\": \"Rectangle\"").And.Contain("\"sideBorder\": false");
        var back = JsonSerializer.Deserialize<Profile>(json, JsonStore.Options)!.Map;
        back.View.Should().Be(MapView.WholeTrack);
        back.AheadMeters.Should().Be(800);
        back.Shape.Should().Be(MapShape.Rectangle);
        back.SideBorder.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, 200)]
    [InlineData(800, 800)]
    [InlineData(0, 400)]
    [InlineData(-50, 400)]
    [InlineData(1000, 400)]
    public void Reach_outside_the_choices_counts_as_the_default(int saved, int used) =>
        new TrackMapSettings { AheadMeters = saved }.AheadOrDefault.Should().Be(used);
}
