using System.Text.Json;

namespace PitWall.Settings.Tests;

/// <summary>
/// Casas do gap e do intervalo do Standings (2026-11-15): 1 no padrão, 3 como opção. Um perfil salvo antes, sem o
/// campo, abre com 1 e sem perder nenhuma outra configuração do Standings nem do Relative.
/// </summary>
public class StandingsSettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-standings-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Old_profile_without_gap_decimals_opens_with_one_and_keeps_the_rest()
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "Padrão.json");
        // Como a versão de 2026-11-14 gravava: sem "gapDecimals" no Standings.
        File.WriteAllText(file, """
            {
              "schemaVersion": 2,
              "name": "Padrão",
              "standings": {
                "myClassTop": 5,
                "around": 2,
                "columns": { "gained": true, "interval": false, "best": true },
                "stint": "Both",
                "tire": "TextAge",
                "ratingGrouping": "Separate",
                "columnOrder": ["gap", "name", "num"],
                "density": "Compact"
              },
              "relative": { "ahead": 4, "behind": 2, "gapDecimals": 3 }
            }
            """);

        var profile = JsonStore.Load(file, () => new Profile { Name = "padrão do app" });

        profile.Name.Should().Be("Padrão");
        var s = profile.Standings;
        s.GapDecimals.Should().Be(1, "o padrão novo é 1 casa");
        s.BestOutsideRace.Should().BeTrue("perfil salvo antes da L.18 ganha a Melhor em treino e quali (proposta da implementação)");
        s.MyClassTop.Should().Be(5);
        s.Around.Should().Be(2);
        s.Columns.Gained.Should().BeTrue();
        s.Columns.Interval.Should().BeFalse();
        s.Columns.Best.Should().BeTrue();
        s.Columns.Gap.Should().BeTrue("campo que não estava no arquivo fica com o padrão");
        s.Stint.Should().Be(StintFormat.Both);
        s.Tire.Should().Be(TireFormat.TextAge);
        s.RatingGrouping.Should().Be(RatingGrouping.Separate);
        s.ColumnOrder.Should().Equal("gap", "name", "num");
        s.Density.Should().Be(Density.Compact);
        profile.Relative.Ahead.Should().Be(4);
        profile.Relative.Behind.Should().Be(2);
        profile.Relative.GapDecimals.Should().Be(3, "o do Relative é outro campo e não muda");
        File.Exists(file + ".bad").Should().BeFalse();
    }

    [Fact]
    public void Best_outside_race_off_survives_a_round_trip()
    {
        var json = JsonSerializer.Serialize(new StandingsSettings { BestOutsideRace = false }, JsonStore.Options);
        json.Should().Contain("\"bestOutsideRace\": false");
        var back = JsonSerializer.Deserialize<StandingsSettings>(json, JsonStore.Options)!;
        back.BestOutsideRace.Should().BeFalse();
        back.Columns.Best.Should().BeFalse();
    }

    [Fact]
    public void Three_decimals_survive_a_round_trip()
    {
        var json = JsonSerializer.Serialize(new StandingsSettings { GapDecimals = 3 }, JsonStore.Options);
        json.Should().Contain("\"gapDecimals\": 3");
        JsonSerializer.Deserialize<StandingsSettings>(json, JsonStore.Options)!.GapDecimals.Should().Be(3);
    }
}
