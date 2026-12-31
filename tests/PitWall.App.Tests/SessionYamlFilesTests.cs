using System.IO;
using PitWall.App.Services;
using PitWall.Core.Model;

namespace PitWall.App.Tests;

/// <summary>O YAML de cada sessão ao lado da gravação (<c>.sessionN.yaml</c>), a cada <see cref="SessionInfo"/> novo.</summary>
public class SessionYamlFilesTests
{
    private const string Recording = @"C:\gravacoes\20261114-222713-oulton-park-circuit.pwrec";

    private static string YamlFile(int session) =>
        Path.ChangeExtension(Recording, null) + $".session{session}.yaml";

    [Fact]
    public void Recording_from_practice_saves_the_yaml_of_all_three_sessions()
    {
        // Como o conector manda: a mesma instância enquanto o recorte do YAML não muda, uma nova a cada troca de
        // sessão, com a mesma Version (o recorte do YAML da quali e o da corrida em Oulton Park são iguais).
        var practice = SessionInfo.Empty with { Version = 1, SessionNum = 0 };
        var driverJoined = practice with { Version = 9 };
        var qualify = driverJoined with { SessionNum = 1 };
        var race = qualify with { SessionNum = 2 };
        var files = new SessionYamlFiles();

        var saved = new[] { practice, practice, driverJoined, driverJoined, qualify, qualify, race, race }
            .Select(s => files.PathFor(Recording, s))
            .ToList();

        saved.Should().Equal(YamlFile(0), null, YamlFile(0), null, YamlFile(1), null, YamlFile(2), null);
        saved.OfType<string>().Distinct().Should().HaveCount(3, "treino, quali e corrida");
    }

    [Fact]
    public void New_recording_saves_the_current_session_again()
    {
        var race = SessionInfo.Empty with { Version = 3, SessionNum = 2 };
        var files = new SessionYamlFiles();
        files.PathFor(Recording, race).Should().Be(YamlFile(2));
        files.PathFor(Recording, race).Should().BeNull();

        files.Reset();

        files.PathFor(Recording, race).Should().Be(YamlFile(2));
    }
}
