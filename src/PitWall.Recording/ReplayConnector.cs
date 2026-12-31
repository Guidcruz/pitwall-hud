using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Core.Abstractions;
using PitWall.Core.Model;
using PitWall.Core.Telemetry;

namespace PitWall.Recording;

/// <summary>
/// Reproduz um .pwrec como se fosse o jogo: publica os snapshots no ritmo em que foram gravados.
/// Permite desenvolver e testar overlays sem o jogo aberto (docs/06 §Ferramenta de gravação).
/// </summary>
public sealed class ReplayConnector : TelemetryConnectorBase
{
    private readonly string _path;
    private readonly ILogger _logger;
    private readonly RecordingHeader _header;
    private Thread? _thread;
    private volatile bool _stopRequested;
    private double _speed = 1;
    private volatile bool _paused;

    public ReplayConnector(string path, ILogger? logger = null, IClock? clock = null)
        : base(clock ?? SystemClock.Instance)
    {
        _path = path;
        _logger = logger ?? NullLogger.Instance;
        using var reader = RecordingReader.Open(path);
        _header = reader.Header;
    }

    public override string GameId => "replay";

    /// <summary>Nome do jogo gravado.</summary>
    public override string GameName => _header.GameName;

    public override ConnectorCapabilities Capabilities => _header.Capabilities;

    public RecordingHeader Header => _header;

    public string FilePath => _path;

    /// <summary>Velocidade de reprodução (1 = tempo real).</summary>
    public double Speed
    {
        get => Volatile.Read(ref _speed);
        set => Volatile.Write(ref _speed, Math.Clamp(value, 0.1, 50));
    }

    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    /// <summary>Recomeça do início ao chegar ao fim.</summary>
    public bool Loop { get; set; } = true;

    public override void Start()
    {
        if (_thread is not null)
            return;
        _stopRequested = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "PitWall telemetry (replay)" };
        _thread.Start();
    }

    public override void Stop()
    {
        var thread = _thread;
        if (thread is null)
            return;
        _stopRequested = true;
        thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        SetState(ConnectionState.Stopped);
    }

    private void Run()
    {
        try
        {
            using var reader = RecordingReader.Open(_path);
            _logger.LogInformation("Reproduzindo {Path} ({Game})", _path, _header.GameName);
            SetState(ConnectionState.Connected);

            // Cada frame é agendado pelo horário absoluto da gravação (âncora), para os atrasos do
            // Thread.Sleep (~15 ms no Windows) não se acumularem e a taxa média bater com a gravada.
            DateTime? anchorCaptured = null;
            var anchorMono = 0.0;
            var anchorSpeed = Speed;
            while (!_stopRequested)
            {
                if (!reader.TryReadNext(out var snapshot))
                {
                    if (!Loop)
                        break;
                    reader.Rewind();
                    anchorCaptured = null;
                    continue;
                }

                while (_paused && !_stopRequested)
                {
                    Thread.Sleep(50);
                    anchorCaptured = null;
                }

                var now = Clock.MonotonicSeconds;
                if (anchorCaptured is { } anchor && anchorSpeed == Speed)
                {
                    var due = anchorMono + (snapshot.CapturedAtUtc - anchor).TotalSeconds / anchorSpeed;
                    if (due - now is > 1 or < -1)
                        anchorCaptured = null; // salto na gravação ou atraso grande: recomeça a âncora
                    else
                        WaitFor(due - now);
                }
                if (anchorCaptured is null || anchorSpeed != Speed)
                {
                    anchorCaptured = snapshot.CapturedAtUtc;
                    anchorMono = now;
                    anchorSpeed = Speed;
                }

                if (!_stopRequested)
                    Publish(snapshot);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao reproduzir {Path}", _path);
        }
        SetState(ConnectionState.WaitingForGame);
    }

    private void WaitFor(double seconds)
    {
        var until = Clock.MonotonicSeconds + seconds;
        while (!_stopRequested)
        {
            var left = until - Clock.MonotonicSeconds;
            if (left <= 0)
                return;
            Thread.Sleep(TimeSpan.FromSeconds(Math.Min(left, 0.05)));
        }
    }
}
