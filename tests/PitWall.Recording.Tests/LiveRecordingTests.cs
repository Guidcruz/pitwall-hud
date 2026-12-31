using PitWall.Core.Abstractions;
using PitWall.Core.Model;
using PitWall.Core.Telemetry;

namespace PitWall.Recording.Tests;

public class LiveRecordingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pitwall-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    /// <summary>Conector de teste: publica o que o teste mandar.</summary>
    private sealed class ManualConnector() : TelemetryConnectorBase(SystemClock.Instance)
    {
        public override string GameId => "iracing";
        public override string GameName => "iRacing";
        public override ConnectorCapabilities Capabilities => ConnectorCapabilities.IRating;
        public override void Start() => SetState(ConnectionState.Connected);
        public override void Stop() => SetState(ConnectionState.Stopped);
        public void Push(RaceSnapshot s) => Publish(s);
    }

    [Fact]
    public async Task Records_live_at_the_target_rate_and_replays_in_order()
    {
        var connector = new ManualConnector();
        var path = Path.Combine(_dir, "test.pwrec");
        var session = RecordingTests.Session();

        await using (var recorder = SnapshotRecorder.Start(connector, path, targetHz: 20))
        {
            // 1 s de dados a 60 Hz → ~20 frames gravados.
            for (var i = 0; i < 60; i++)
                connector.Push(RecordingTests.Snapshot(session, i, i / 60.0));
        }

        var sequences = new List<long>();
        using (var reader = RecordingReader.Open(path))
            while (reader.TryReadNext(out var s))
                sequences.Add(s.Sequence);
        sequences.Count.Should().BeInRange(19, 21);
        sequences.Should().BeInAscendingOrder();

        using var replay = new ReplayConnector(path) { Speed = 50, Loop = false };
        replay.GameName.Should().Be("iRacing");
        replay.Capabilities.Should().Be(ConnectorCapabilities.IRating);
        var replayed = new List<long>();
        var done = new TaskCompletionSource();
        replay.SnapshotReady += (_, s) => { lock (replayed) replayed.Add(s.Sequence); };
        replay.StateChanged += (_, state) => { if (state == ConnectionState.WaitingForGame) done.TrySetResult(); };
        replay.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10));

        lock (replayed)
            replayed.Should().Equal(sequences);
    }
}
