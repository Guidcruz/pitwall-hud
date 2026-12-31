using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Tests;

/// <summary>A pista com a configuração num lugar só (auditoria de 2026-11-23, C13), com os textos de antes.</summary>
public class TrackNamesTests
{
    private static SessionInfo Track(string name, string? config) =>
        SessionInfo.Empty with { TrackName = name, TrackConfig = config };

    [Fact]
    public void Display_joins_the_config_with_a_dot()
    {
        TrackNames.Display(Track("Interlagos", "Grand Prix")).Should().Be("Interlagos · Grand Prix");
        TrackNames.Display(Track("Oulton Park Circuit", "International")).Should().Be("Oulton Park Circuit · International");
    }

    [Fact]
    public void Full_joins_the_config_with_a_space()
    {
        TrackNames.Full(Track("Interlagos", "Grand Prix")).Should().Be("Interlagos Grand Prix");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Without_a_config_only_the_track(string? config)
    {
        TrackNames.Display(Track("Spa", config)).Should().Be("Spa");
        TrackNames.Full(Track("Spa", config)).Should().Be("Spa");
    }

    [Fact]
    public void The_map_key_still_comes_from_the_full_name()
    {
        // A chave do traçado e do consumo salvo não muda: os arquivos gravados continuam sendo achados.
        TrackMap.KeyFor(Track("Interlagos", "Grand Prix")).Should().Be("interlagos-grand-prix");
        TrackMap.KeyFor(Track("Spa", "  ")).Should().Be("spa");
    }
}
