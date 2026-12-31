using System.Diagnostics;
using PitWall.Core.Abstractions;
using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Overlays.Preview;

/// <summary>Uma situação de corrida inventada para a prévia de um overlay (docs/03 §9).</summary>
/// <param name="Animate">Opcional: muda o snapshot com o tempo (segundos desde que a cena entrou), ex.: pedais do Inputs.</param>
public sealed record PreviewScene(
    RaceSnapshot Snapshot,
    TrackingSnapshot Tracking,
    LapHistory PlayerLaps,
    TempTrend? TrackTempTrend = null,
    DeltaReferenceTimes? DeltaReferenceTimes = null,
    DeltaSectors? DeltaSectors = null,
    TrackMap? TrackMap = null,
    Func<double, RaceSnapshot, RaceSnapshot>? Animate = null,
    SectorTimes? SectorTimes = null,
    double? FuelPerLapEstimate = null);

/// <summary>
/// Fonte de telemetria da prévia ao vivo das telas de configuração: os overlays de verdade, lendo uma cena de
/// exemplo em vez do jogo. Cada leitura devolve um Sequence novo, para o overlay redesenhar quando a configuração
/// muda (a prévia é pequena e só existe com a tela aberta).
/// </summary>
public sealed class PreviewSource : ITelemetrySource
{
    private readonly PreviewConnector _connector = new();
    private PreviewScene _scene;

    public PreviewSource(PreviewScene scene)
    {
        _scene = scene;
        _connector.Scene = scene;
    }

    public ITelemetryConnector Current => _connector;
    public TrackingSnapshot Tracking => _scene.Tracking;
    public LapHistory PlayerLaps => _scene.PlayerLaps;
    public TempTrend? TrackTempTrend => _scene.TrackTempTrend;
    public double? FuelPerLapEstimate => _scene.FuelPerLapEstimate;
    public DeltaReferenceTimes DeltaReferenceTimes => _scene.DeltaReferenceTimes ?? Core.Tracking.DeltaReferenceTimes.Empty;
    public DeltaSectors DeltaSectors => _scene.DeltaSectors ?? Core.Tracking.DeltaSectors.Empty;
    public TrackMap? TrackMap => _scene.TrackMap;
    public SectorTimes SectorTimes => _scene.SectorTimes ?? Core.Tracking.SectorTimes.Empty;

    public PreviewScene Scene
    {
        get => _scene;
        set
        {
            _scene = value;
            _connector.Scene = value;
        }
    }

    private sealed class PreviewConnector : ITelemetryConnector
    {
        private readonly Stopwatch _clock = new();
        private long _sequence;
        private PreviewScene _scene = null!;

        public PreviewScene Scene
        {
            get => _scene;
            set
            {
                _scene = value;
                _clock.Restart();
            }
        }

        public string GameId => "preview";
        public string GameName => "Preview";

        public ConnectorCapabilities Capabilities =>
            ConnectorCapabilities.IRating | ConnectorCapabilities.License | ConnectorCapabilities.TireCompound
            | ConnectorCapabilities.CarFlags | ConnectorCapabilities.CountryCode | ConnectorCapabilities.TrackWetness
            | ConnectorCapabilities.PitService;

        public ConnectionState State => ConnectionState.Connected;
        public RaceSnapshot? Latest
        {
            get
            {
                var scene = _scene;
                var snap = scene.Animate is { } animate ? animate(_clock.Elapsed.TotalSeconds, scene.Snapshot) : scene.Snapshot;
                return snap with { Sequence = Interlocked.Increment(ref _sequence) };
            }
        }
        public double UpdateRateHz => 60;

        public event EventHandler<RaceSnapshot>? SnapshotReady
        {
            add { }
            remove { }
        }

        public event EventHandler<ConnectionState>? StateChanged
        {
            add { }
            remove { }
        }

        public void Start()
        {
        }

        public void Stop()
        {
        }

        public void Dispose()
        {
        }
    }
}
