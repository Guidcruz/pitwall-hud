using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.Core.Telemetry;

/// <summary>Publicação comum a todos os conectores: último snapshot, taxa, estado e eventos.</summary>
public abstract class TelemetryConnectorBase : ITelemetryConnector
{
    private readonly RateMeter _rate = new();
    private volatile RaceSnapshot? _latest;
    private volatile int _state = (int)ConnectionState.Stopped;
    private double _rateHz;

    protected TelemetryConnectorBase(IClock clock)
    {
        Clock = clock;
    }

    protected IClock Clock { get; }

    public abstract string GameId { get; }
    public abstract string GameName { get; }
    public abstract ConnectorCapabilities Capabilities { get; }

    public ConnectionState State => (ConnectionState)_state;
    public RaceSnapshot? Latest => _latest;
    public double UpdateRateHz => Volatile.Read(ref _rateHz);

    public event EventHandler<RaceSnapshot>? SnapshotReady;
    public event EventHandler<ConnectionState>? StateChanged;

    public abstract void Start();
    public abstract void Stop();

    /// <inheritdoc cref="ITelemetryConnector.FindGameWindow"/>
    public virtual ScreenRect? FindGameWindow() => null;

    public virtual void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }

    protected void Publish(RaceSnapshot snapshot)
    {
        _latest = snapshot;
        _rate.Tick(Clock.MonotonicSeconds);
        Volatile.Write(ref _rateHz, _rate.RateHz);
        SnapshotReady?.Invoke(this, snapshot);
    }

    /// <summary>Chamar periodicamente quando não há dados, para a taxa cair.</summary>
    protected void UpdateRate()
    {
        _rate.Update(Clock.MonotonicSeconds);
        Volatile.Write(ref _rateHz, _rate.RateHz);
    }

    protected void SetState(ConnectionState state)
    {
        if ((int)state == _state)
            return;
        _state = (int)state;
        if (state != ConnectionState.Connected)
        {
            _rate.Reset();
            Volatile.Write(ref _rateHz, 0);
        }
        StateChanged?.Invoke(this, state);
    }
}
