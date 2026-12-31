using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.Recording;

/// <summary>
/// Grava ao vivo os snapshots de um conector num .pwrec. A thread de telemetria só enfileira; a escrita no disco
/// acontece numa tarefa à parte, para nunca atrasar a leitura do jogo.
/// </summary>
public sealed class SnapshotRecorder : IAsyncDisposable
{
    private readonly ITelemetryConnector _connector;
    private readonly ILogger _logger;
    private readonly double _intervalSec;
    private readonly Channel<RaceSnapshot> _queue = Channel.CreateBounded<RaceSnapshot>(
        new BoundedChannelOptions(600) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly RecordingWriter _writer;
    private readonly Task _writerTask;
    private DateTime _nextDueAt = DateTime.MinValue;

    private SnapshotRecorder(ITelemetryConnector connector, string path, double targetHz, string appVersion,
        ILogger logger)
    {
        _connector = connector;
        _logger = logger;
        Path = path;
        TargetHz = targetHz;
        _intervalSec = targetHz > 0 ? 1.0 / targetHz : 0;

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var header = new RecordingHeader(connector.GameId, connector.GameName, connector.Capabilities,
            DateTime.UtcNow, targetHz, appVersion);
        _writer = new RecordingWriter(new BufferedStream(File.Create(path), 1 << 16), header);
        _writerTask = Task.Run(WriteLoopAsync);
        connector.SnapshotReady += OnSnapshot;
        _logger.LogInformation("Gravando {Path} a {Hz} Hz", path, targetHz);
    }

    public string Path { get; }
    public double TargetHz { get; }
    public long FramesWritten => Interlocked.Read(ref _framesWritten);

    private long _framesWritten;

    /// <param name="targetHz">Frames por segundo gravados (10–60; docs/06). 0 = todos.</param>
    public static SnapshotRecorder Start(ITelemetryConnector connector, string path, double targetHz = 20,
        string appVersion = "", ILogger? logger = null) =>
        new(connector, path, targetHz, appVersion, logger ?? NullLogger.Instance);

    /// <summary>Nome sugerido: 20261008-143005-spa.pwrec.</summary>
    public static string SuggestFileName(DateTime localTime, string? trackName)
    {
        var track = string.Concat((trackName ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-'))
            .Trim().Replace(' ', '-').ToLowerInvariant();
        if (track.Length > 40)
            track = track[..40];
        return $"{localTime:yyyyMMdd-HHmmss}{(track.Length > 0 ? "-" + track : "")}.pwrec";
    }

    private void OnSnapshot(object? sender, RaceSnapshot snapshot)
    {
        // Agenda o próximo frame a gravar em vez de exigir um intervalo mínimo: com frames chegando em
        // intervalos irregulares a média continua na taxa pedida.
        var t = snapshot.CapturedAtUtc;
        if (t < _nextDueAt)
            return;
        var interval = TimeSpan.FromSeconds(_intervalSec);
        _nextDueAt = t - _nextDueAt > interval ? t + interval : _nextDueAt + interval;
        _queue.Writer.TryWrite(snapshot);
    }

    private async Task WriteLoopAsync()
    {
        var lastFlush = DateTime.UtcNow;
        try
        {
            await foreach (var snapshot in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                _writer.Write(snapshot);
                Interlocked.Increment(ref _framesWritten);
                if ((DateTime.UtcNow - lastFlush).TotalSeconds >= 2)
                {
                    _writer.Flush();
                    lastFlush = DateTime.UtcNow;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao gravar {Path}", Path);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _connector.SnapshotReady -= OnSnapshot;
        _queue.Writer.TryComplete();
        await _writerTask.ConfigureAwait(false);
        _writer.Dispose();
        _logger.LogInformation("Gravação encerrada: {Path} · {Frames} frames", Path, FramesWritten);
    }
}
