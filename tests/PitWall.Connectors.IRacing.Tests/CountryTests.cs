using PitWall.Connectors.IRacing.Session;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>País do piloto pelo "flair" do iRacing (docs/06 "verificar"); o clube antigo como reserva.</summary>
public class CountryTests
{
    /// <param name="extra">Campos a mais no piloto do carro 1, sem indentação.</param>
    private static string? CountryOf(params string[] extra)
    {
        var lines = SampleSessionInfo.Multiclass.Split('\n').ToList();
        var at = lines.FindIndex(l => l.TrimEnd().EndsWith("UserName: Max Okafor", StringComparison.Ordinal));
        var indent = lines[at][..(lines[at].Length - lines[at].TrimStart().Length)];
        lines.InsertRange(at + 1, extra.Select(l => indent + l));
        var s = SessionInfoParser.Build(SessionInfoParser.ParseDocument(string.Join('\n', lines)), version: 3, sessionNum: 1);
        return s.Drivers.Single(d => d.CarIdx == 1).CountryCode;
    }

    [Fact]
    public void Flair_gives_the_country()
    {
        CountryOf("FlairName: Brazil", "FlairID: 33").Should().Be("BRA");
        CountryOf("FlairName: United States").Should().Be("USA");
    }

    [Fact]
    public void Old_regional_club_only_when_it_is_a_country()
    {
        CountryOf("ClubName: Italy").Should().Be("ITA");
        CountryOf("ClubName: New England").Should().BeNull();
        CountryOf("FlairName: None").Should().BeNull();
        CountryOf().Should().BeNull();
    }
}
