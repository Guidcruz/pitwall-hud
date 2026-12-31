using PitWall.Connectors.IRacing.Session;
using Xunit.Abstractions;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// O recorte do YAML antes do YamlDotNet (docs/01 §Desempenho, docs/06): a sessão lida do recorte é a mesma do YAML
/// inteiro, e o recorte só muda quando muda o que a sessão usa.
/// </summary>
public class SessionInfoYamlFilterTests(ITestOutputHelper output)
{
    private static SessionInfoDocument Legacy(string yaml) =>
        SessionInfoParser.ParseCropped(SessionYamlSamples.LegacySanitize(yaml));

    public static TheoryData<int, int> OultonSessions()
    {
        var data = new TheoryData<int, int>();
        for (var file = 0; file < 3; file++)
            for (var session = 0; session < 3; session++)
                data.Add(file, session);
        return data;
    }

    [Theory]
    [MemberData(nameof(OultonSessions))]
    public void Cropped_yaml_gives_the_same_session_as_the_whole_yaml(int file, int sessionNum)
    {
        var yaml = SessionYamlSamples.Oulton(file);

        var whole = SessionInfoParser.Build(Legacy(yaml), 7, sessionNum);
        var cropped = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 7, sessionNum);

        SessionYamlSamples.Fields(cropped).Should().Be(SessionYamlSamples.Fields(whole));
        // Sem isso a igualdade passaria com duas sessões vazias.
        whole.Drivers.Should().HaveCount(33, "33 carros fora o pace car");
        whole.TrackName.Should().Be("Oulton Park Circuit");
        whole.SessionNum.Should().Be(sessionNum);
        whole.SectorStarts.Should().HaveCount(7);
        whole.PlayerCar.FuelCapacityLiters.Should().Be(106);
        var player = whole.Drivers.Single(d => d.CarIdx == 0);
        player.Name.Should().Be("Jogador D'Teste");
        player.TeamName.Should().Be("Equipe: Teste #1");
    }

    [Fact]
    public void Cropped_yaml_gives_the_same_session_with_the_samples()
    {
        foreach (var yaml in new[] { SampleSessionInfo.Multiclass, SampleSessionInfo.Grid(32, 7) })
        {
            for (var sessionNum = 0; sessionNum < 2; sessionNum++)
            {
                var whole = SessionInfoParser.Build(Legacy(yaml), 1, sessionNum);
                var cropped = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, sessionNum);
                SessionYamlSamples.Fields(cropped).Should().Be(SessionYamlSamples.Fields(whole));
                whole.Drivers.Should().NotBeEmpty();
            }
        }
    }

    [Fact]
    public void Crop_keeps_only_what_the_session_reads()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var cropped = SessionInfoYamlFilter.Crop(yaml);

        output.WriteLine($"YAML {yaml.Length / 1024.0:0.0} KB → recorte {cropped.Length / 1024.0:0.0} KB");
        cropped.Should().NotContain("ResultsPositions").And.NotContain("CameraInfo").And.NotContain("CarSetup")
            .And.NotContain("RadioInfo").And.NotContain("CurDriverIncidentCount").And.NotContain("TrackSurfaceTemp")
            .And.NotContain("FastestTime").And.NotContain("DriverTires").And.NotContain("CarDesignStr");
        cropped.Should().Contain("IncidentLimit: unlimited").And.Contain("SectorStartPct: 0.137300")
            .And.Contain("UserName: 'Jogador D''Teste'").And.Contain("TeamName: 'Equipe: Teste #1'")
            .And.Contain("DriverCarFuelMaxLtr: 106.000");
        cropped.Length.Should().BeLessThan(yaml.Length / 2);
    }

    [Fact]
    public void Same_crop_when_only_results_camera_setup_and_counters_change()
    {
        // O que o jogo muda a cada ~5 s numa corrida (comparado entre os YAMLs da corrida em Oulton Park).
        var yaml = SessionYamlSamples.Oulton(2);
        var resent = SessionYamlSamples.ReplaceValues(yaml, "LapsDriven", n => $"{n + 7}.123");
        resent = SessionYamlSamples.ReplaceValues(resent, "LastTime", n => $"9{n}.4567");
        resent = SessionYamlSamples.ReplaceValues(resent, "Lap", n => $"{n % 9}");
        resent = SessionYamlSamples.ReplaceValues(resent, "UpdateCount", _ => "42");
        resent = SessionYamlSamples.ReplaceValues(resent, "CurDriverIncidentCount", n => $"{n % 5}");
        resent = SessionYamlSamples.ReplaceValues(resent, "TeamIncidentCount", n => $"{n % 5}");
        resent = SessionYamlSamples.ReplaceValues(resent, "DriverIncidentCount", _ => "20");
        resent = SessionYamlSamples.ReplaceValues(resent, "TrackSurfaceTemp", _ => "43.02 C");
        resent = SessionYamlSamples.ReplaceValues(resent, "SessionTrackRubberState", _ => "high usage");
        resent = SessionYamlSamples.ReplaceValues(resent, "TunedToFrequencyNum", _ => "3");
        resent = resent.Replace("   ResultsPositions:\n",
            "   ResultsPositions:\n   - Position: 40\n     ClassPosition: 39\n     CarIdx: 30\n     Lap: 3\n");
        resent = resent.Replace("CameraInfo:\n", "CameraInfo:\n Groups:\n - GroupNum: 99\n   GroupName: Nova: câmera #2\n");
        resent = resent.Replace("CarSetup:\n", "CarSetup:\n Tires:\n  LeftFront:\n   ColdPressure: 165 kPa\n");
        resent.Should().NotBe(yaml);

        SessionInfoYamlFilter.Crop(resent).Should().Be(SessionInfoYamlFilter.Crop(yaml));
    }

    [Theory]
    [InlineData("UserName", "Piloto Trocado")]
    [InlineData("TeamName", "Outra Equipe")]
    [InlineData("IRating", "2345")]
    [InlineData("LicString", "B 2.50")]
    [InlineData("CarNumber", "\"99\"")]
    [InlineData("CarIsPaceCar", "1")]
    [InlineData("SessionLaps", "25")]
    [InlineData("SessionType", "Lone Qualify")]
    [InlineData("SubSessionID", "81234567")]
    [InlineData("TeamRacing", "1")]
    [InlineData("IncidentLimit", "17")]
    [InlineData("SectorStartPct", "0.5")]
    [InlineData("DriverCarEstLapTime", "91.5")]
    public void Crop_changes_when_a_driver_or_the_session_changes(string key, string value)
    {
        var yaml = SessionYamlSamples.Oulton(2);
        // Uma ocorrência só: a quinta (um piloto, um setor) ou a última, se houver menos.
        var target = Math.Min(4, SessionYamlSamples.Count(yaml, key) - 1);
        var changed = SessionYamlSamples.ReplaceValues(yaml, key, n => n == target ? value : null);
        changed.Should().NotBe(yaml);

        SessionInfoYamlFilter.Crop(changed).Should().NotBe(SessionInfoYamlFilter.Crop(yaml));
    }

    [Fact]
    public void Crop_changes_when_a_driver_joins()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var joined = yaml.Replace(" Drivers:\n", " Drivers:\n - CarIdx: 40\n   UserName: Piloto Novo\n   CarClassID: 0\n");

        SessionInfoYamlFilter.Crop(joined).Should().NotBe(SessionInfoYamlFilter.Crop(yaml));
        SessionInfoParser.Build(SessionInfoParser.ParseDocument(joined), 1, 2).Drivers.Should().HaveCount(34);
    }

    [Fact]
    public void Crop_changes_when_the_qualify_result_changes()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var swapped = yaml.Replace("QualifyResultsInfo:\n Results:\n - Position: 0\n   ClassPosition: 0\n   CarIdx: 27\n",
            "QualifyResultsInfo:\n Results:\n - Position: 0\n   ClassPosition: 0\n   CarIdx: 25\n");
        swapped.Should().NotBe(yaml);

        SessionInfoYamlFilter.Crop(swapped).Should().NotBe(SessionInfoYamlFilter.Crop(yaml));
    }

    [Fact]
    public void Qualify_and_race_yamls_give_the_same_crop()
    {
        // O que muda entre eles (CurrentSessionNum, resultados) sai do recorte; a sessão vem do SessionNum da
        // telemetria. Por isso o gravador guarda o .sessionN.yaml a cada SessionInfo novo, não a cada Version.
        SessionInfoYamlFilter.Crop(SessionYamlSamples.Oulton(1)).Should().Be(SessionInfoYamlFilter.Crop(SessionYamlSamples.Oulton(2)));
    }

    [Fact]
    public void Line_without_a_key_at_column_zero_leaves_with_what_is_below_it()
    {
        var yaml = "Texto solto sem chave\n Filho: [quebrado\n  Neto: 1\n" + SampleSessionInfo.Multiclass;

        var cropped = SessionInfoYamlFilter.Crop(yaml);

        cropped.Should().NotContain("Texto solto").And.NotContain("Filho").And.NotContain("Neto");
        SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 1).Drivers.Should().HaveCount(3);
    }

    private sealed class DocWithNumber
    {
        public int? Count { get; set; }
    }

    private sealed class DocWithArray
    {
        public string[]? Names { get; set; }
    }

    private sealed class DocWithDictionary
    {
        public Dictionary<string, string>? Map { get; set; }
    }

    private sealed class DocWithTextList
    {
        public List<string>? Names { get; set; }
    }

    private sealed class DocWithNestedNumber
    {
        public List<DocWithNumber>? Items { get; set; }
    }

    [Theory]
    [InlineData(typeof(DocWithNumber))]
    [InlineData(typeof(DocWithArray))]
    [InlineData(typeof(DocWithDictionary))]
    [InlineData(typeof(DocWithTextList))]
    [InlineData(typeof(DocWithNestedNumber))]
    public void Key_tree_refuses_types_the_crop_does_not_understand(Type document)
    {
        var build = () => SessionInfoYamlFilter.Node.From(document);
        build.Should().Throw<NotSupportedException>().WithMessage("*só entende string, classe e List<classe>*");
    }

    [Fact]
    public void Key_tree_of_the_session_document_builds()
    {
        var build = () => SessionInfoYamlFilter.Node.From(typeof(SessionInfoDocument));
        build.Should().NotThrow();
    }

    [Fact]
    public void Crop_is_the_same_with_crlf_line_endings()
    {
        var yaml = SessionYamlSamples.Oulton(1);
        SessionInfoYamlFilter.Crop(yaml.ReplaceLineEndings("\r\n")).Should().Be(SessionInfoYamlFilter.Crop(yaml));
    }

    [Fact]
    public void List_item_starting_with_an_unread_key_stays_a_separate_item()
    {
        var yaml = """
            DriverInfo:
             Drivers:
             - EntryIdx: 0
               CarIdx: 1
               UserName: Ana
               CarClassID: 1
             - EntryIdx: 1
               Unused:
                Deep: 3
               CarIdx: 2
               UserName: Bia
               CarClassID: 1
            """;
        var cropped = SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 0);
        var whole = SessionInfoParser.Build(Legacy(yaml), 1, 0);

        cropped.Drivers.Select(d => d.Name).Should().Equal("Ana", "Bia");
        SessionYamlSamples.Fields(cropped).Should().Be(SessionYamlSamples.Fields(whole));
    }

    [Fact]
    public void Broken_text_in_a_section_we_do_not_read_no_longer_breaks_the_session()
    {
        // Antes do recorte, um texto assim fora das chaves que lemos derrubava o YAML inteiro.
        var yaml = SampleSessionInfo.Multiclass.Replace("DriverInfo:", "CameraInfo:\n Groups:\n - GroupName: [quebrado\nDriverInfo:");
        var whole = () => Legacy(yaml);
        whole.Should().Throw<Exception>();

        SessionInfoParser.Build(SessionInfoParser.ParseDocument(yaml), 1, 1).Drivers.Should().NotBeEmpty();
    }
}
