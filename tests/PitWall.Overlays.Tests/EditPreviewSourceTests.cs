using PitWall.Core.Abstractions;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Preview;

namespace PitWall.Overlays.Tests;

/// <summary>Modo edição: o overlay mostra a cena de exemplo, com ou sem o jogo; fora do modo edição, o jogo.</summary>
public class EditPreviewSourceTests
{
    private sealed class Game : ITelemetryConnector
    {
        public string GameId => "game";
        public string GameName => "Game";
        public ConnectorCapabilities Capabilities => ConnectorCapabilities.None;
        public ConnectionState State { get; set; } = ConnectionState.WaitingForGame;
        public RaceSnapshot? Latest => null;
        public double UpdateRateHz => 0;
        public event EventHandler<RaceSnapshot>? SnapshotReady { add { } remove { } }
        public event EventHandler<ConnectionState>? StateChanged { add { } remove { } }
        public void Start() { }
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class Live(Game game) : ITelemetrySource
    {
        public ITelemetryConnector Current => game;
        public TrackingSnapshot Tracking => TrackingSnapshot.Empty;
        public LapHistory PlayerLaps => LapHistory.Empty;
        public TempTrend? TrackTempTrend => null;
        public double? FuelPerLapEstimate => null;
        public DeltaReferenceTimes DeltaReferenceTimes => DeltaReferenceTimes.Empty;
        public DeltaSectors DeltaSectors => DeltaSectors.Empty;
        public TrackMap? TrackMap => null;
        public SectorTimes SectorTimes => Core.Tracking.SectorTimes.Empty;
    }

    [Fact]
    public void Shows_the_sample_in_edit_mode_even_with_the_game()
    {
        var game = new Game();
        var editMode = false;
        var scenes = 0;
        var source = new EditPreviewSource(new Live(game), () => editMode, () =>
        {
            scenes++;
            return SampleRace.Race();
        });

        source.Current.Should().BeSameAs(game);

        editMode = true;
        source.Current.GameId.Should().Be("preview");
        source.Current.Latest!.Session.TrackName.Should().Be("Interlagos");
        source.Tracking.Should().NotBeSameAs(TrackingSnapshot.Empty);

        // Com o jogo aberto também: no modo edição vale o tamanho de corrida, não o da sessão atual.
        game.State = ConnectionState.Connected;
        source.Current.GameId.Should().Be("preview");

        editMode = false;
        source.Current.Should().BeSameAs(game);

        // Ao reabrir o modo edição, a cena é refeita (pega o nome atual da introdução).
        editMode = true;
        source.Current.GameId.Should().Be("preview");
        scenes.Should().Be(2);
    }
}
