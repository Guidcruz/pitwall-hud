using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>
/// Percebe o fim de uma corrida para salvar o consumo daquela combinação de carro e pista (docs/05 §5.1.8): na
/// bandeirada, ou quando a sessão muda antes dela (saiu da corrida no meio). Uma vez por corrida. Roda na thread da
/// telemetria a cada frame; só aloca quando a corrida termina.
/// </summary>
public sealed class RaceFuelRecorder(Func<DateTime>? clockUtc = null)
{
    private readonly Func<DateTime> _clockUtc = clockUtc ?? (() => DateTime.UtcNow);
    private long _subSessionId = long.MinValue;
    private int _sessionNum = int.MinValue;
    private bool _isRace;
    private bool _done;
    private LapHistory _laps = LapHistory.Empty;
    private string? _car;
    private SessionInfo? _session;

    /// <summary>Devolve a corrida que acabou de terminar (uma vez), ou nulo.</summary>
    /// <param name="laps">As voltas do jogador nesta sessão (<see cref="PlayerLapTracker"/>).</param>
    public FinishedRace? Update(RaceSnapshot s, LapHistory laps)
    {
        FinishedRace? finished = null;
        if (s.Session.SubSessionId != _subSessionId || s.Session.SessionNum != _sessionNum)
        {
            // A sessão mudou antes da bandeirada: o que deu para medir ainda vale.
            if (_isRace && !_done)
                finished = Finish();
            _subSessionId = s.Session.SubSessionId;
            _sessionNum = s.Session.SessionNum;
            _isRace = s.Session.Kind == SessionKind.Race;
            _done = false;
            _laps = LapHistory.Empty;
            _car = null;
        }
        if (!_isRace || _done)
            return finished;

        _laps = laps;
        _session = s.Session;
        if (s.PlayerCar?.Driver.CarName is { Length: > 0 } car)
            _car = car;
        if (s.State.Phase is SessionPhase.Checkered or SessionPhase.CoolDown)
            finished = Finish();
        return finished;
    }

    private FinishedRace? Finish()
    {
        _done = true;
        if (_car is null || _session is null || FuelHistory.FromLaps(_laps, _clockUtc()) is not { } race)
            return null;
        return new FinishedRace(FuelHistory.KeyFor(_car, TrackMap.KeyFor(_session)), _car, TrackNames.Full(_session), race);
    }
}
