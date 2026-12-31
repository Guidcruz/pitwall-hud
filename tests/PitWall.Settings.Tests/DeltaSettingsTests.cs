using System.Text.Json;
using PitWall.Core.Tracking;

namespace PitWall.Settings.Tests;

/// <summary>
/// "Comparar com" do Delta (decisão de 2026-11-14): só as referências do jogo; um perfil salvo com uma referência que
/// deixou de existir abre em "Sua melhor na sessão", sem perder o resto do perfil.
/// </summary>
public class DeltaSettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-delta-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("ClassBest")]
    [InlineData("PersonalBest")]
    [InlineData("LastLap")]
    [InlineData("SessionBest")]
    [InlineData("qualquer")]
    public void Old_profile_opens_in_session_best(string saved)
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "Padrão.json");
        File.WriteAllText(file, $$"""
            {
              "schemaVersion": 2,
              "name": "Padrão",
              "delta": { "reference": "{{saved}}", "range": 2, "width": "Wide" },
              "fuel": { "marginLaps": 2 }
            }
            """);

        var profile = JsonStore.Load(file, () => new Profile { Name = "padrão do app" });

        profile.Name.Should().Be("Padrão", "o perfil não pode virar \".bad\" por causa de um nome antigo");
        profile.Delta.Reference.Should().Be(DeltaReference.SessionBest);
        profile.Delta.Range.Should().Be(2);
        profile.Delta.Width.Should().Be(DeltaWidth.Wide);
        profile.Fuel.MarginLaps.Should().Be(2);
        File.Exists(file + ".bad").Should().BeFalse();
    }

    [Theory]
    [InlineData("\"EventBest\"", DeltaReference.EventBest)]
    [InlineData("\"lastCleanLap\"", DeltaReference.LastCleanLap)]
    [InlineData("0", DeltaReference.SessionBest)]
    [InlineData("null", DeltaReference.SessionBest)]
    public void Reads_the_current_names_and_ignores_numbers(string json, DeltaReference expected) =>
        JsonSerializer.Deserialize<DeltaSettings>($$"""{ "reference": {{json}} }""", JsonStore.Options)!
            .Reference.Should().Be(expected);

    [Theory]
    [InlineData("{ \"kind\": \"ClassBest\", \"nested\": [1, 2] }")]
    [InlineData("[\"EventBest\", { \"a\": 1 }]")]
    public void Object_or_list_opens_in_session_best_and_the_rest_is_read(string json)
    {
        var settings = JsonSerializer.Deserialize<DeltaSettings>(
            $$"""{ "reference": {{json}}, "range": 2, "width": "Wide" }""", JsonStore.Options)!;
        settings.Reference.Should().Be(DeltaReference.SessionBest);
        settings.Range.Should().Be(2);
        settings.Width.Should().Be(DeltaWidth.Wide);
    }

    [Fact]
    public void Writes_the_name()
    {
        var json = JsonSerializer.Serialize(new DeltaSettings { Reference = DeltaReference.LastCleanLap }, JsonStore.Options);
        json.Should().Contain("\"reference\": \"LastCleanLap\"");
        JsonSerializer.Deserialize<DeltaSettings>(json, JsonStore.Options)!.Reference.Should().Be(DeltaReference.LastCleanLap);
    }
}
