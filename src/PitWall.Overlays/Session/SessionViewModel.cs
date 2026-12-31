using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Session;

public sealed partial class SessionTileItem(string key) : ObservableObject
{
    public string Key { get; } = key;
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _short = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private string _sub = "";
    [ObservableProperty] private bool _hasSub;
    [ObservableProperty] private Brush _valueBrush = Brushes.White;
    [ObservableProperty] private Brush _subBrush = Brushes.Gray;
    [ObservableProperty] private bool _isWind;
    [ObservableProperty] private double _windAngle;
}

/// <summary>
/// Sessão e clima (docs/04 §5): pista, sessão, tempo e voltas restantes, temperaturas com tendência, vento,
/// condição da pista, umidade, SOF e hora no jogo. Atualiza a 10 Hz (a seta do vento gira com o carro).
/// </summary>
public sealed partial class SessionViewModel : ObservableObject
{
    private readonly ITelemetrySource _telemetry;
    private readonly Func<SessionSettings> _settings;
    private readonly Func<UnitSettings> _units;
    private readonly DispatcherTimer _timer;
    private long _lastSequence = -1;
    private SessionInfo? _sofSession;
    private (double Sof, int Drivers) _sof;
    private readonly CachedText<(string Text, CultureInfo Culture)> _trackTitle = new();
    private readonly CachedText<(string Text, CultureInfo Culture)> _trackShortTitle = new();

    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private bool _isVertical = true;
    [ObservableProperty] private string _track = "";
    [ObservableProperty] private string _trackShort = "";
    [ObservableProperty] private string _sessionType = "";
    [ObservableProperty] private bool _hasHeader;

    public SessionViewModel(ITelemetrySource telemetry, Func<SessionSettings> settings, Func<UnitSettings> units)
    {
        _telemetry = telemetry;
        _settings = settings;
        _units = units;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Session, refresh);
        Loc.Instance.PropertyChanged += (_, _) => _lastSequence = -1;
    }

    public ObservableCollection<SessionTileItem> Tiles { get; } = new();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Session, Refresh);
        }
        else
        {
            _timer.Stop();
        }
    }

    private void Refresh()
    {
        var snap = _telemetry.Current.Latest;
        HasData = snap is not null;
        if (snap is null || snap.Sequence == _lastSequence)
            return;
        _lastSequence = snap.Sequence;

        var s = _settings();
        var culture = Loc.Instance.Culture;
        var refLap = _telemetry.PlayerLaps.AverageLapTime() ?? snap.Player.BestLapSec ?? snap.Session.PlayerCar.EstLapTimeSec;
        var timedLaps = snap.Session.Kind == SessionKind.Race && snap.Session.IsTimed
            ? LapsRemaining.TimedForPlayer(snap, _telemetry.Tracking, refLap)
            : null;
        var (sof, drivers) = Sof(snap.Session);
        var display = SessionPresenter.Build(new SessionContext(snap, _telemetry.TrackTempTrend, timedLaps, sof, drivers),
            s, _units(), culture);

        IsVertical = s.Layout == SessionLayout.Vertical;
        // O nome da pista é o título do Sessão (PAD-GER-1): em caixa alta, como os outros títulos; refeito só quando muda.
        Track = _trackTitle.Get((display.Track, culture), 0, 0, static (v, _) => v.Text.ToUpper(v.Culture));
        TrackShort = _trackShortTitle.Get((display.TrackShort, culture), 0, 0, static (v, _) => v.Text.ToUpper(v.Culture));
        SessionType = display.SessionType;
        HasHeader = display.Track.Length > 0 || display.SessionType.Length > 0;

        if (!Tiles.Select(t => t.Key).SequenceEqual(display.Tiles.Select(t => t.Key)))
        {
            Tiles.Clear();
            foreach (var tile in display.Tiles)
                Tiles.Add(new SessionTileItem(tile.Key));
        }
        for (var i = 0; i < display.Tiles.Count; i++)
        {
            var d = display.Tiles[i];
            var item = Tiles[i];
            item.Label = d.Label;
            item.Short = d.Short;
            item.Value = d.Value;
            item.Sub = d.Sub;
            item.HasSub = d.Sub.Length > 0;
            item.ValueBrush = ToneBrushes.Get(d.ValueTone);
            item.SubBrush = ToneBrushes.Get(d.SubTone);
            item.IsWind = d.WindDegrees is not null;
            item.WindAngle = d.WindDegrees ?? 0;
        }
    }

    /// <summary>SOF da sessão inteira e número de pilotos; refeito só quando o SessionInfo muda.</summary>
    private (double, int) Sof(SessionInfo session)
    {
        if (!ReferenceEquals(session, _sofSession))
        {
            _sofSession = session;
            var ratings = session.Drivers.Where(d => d.IRating is > 0).Select(d => (double)d.IRating!.Value).ToArray();
            _sof = (IRatingEstimator.StrengthOfField(ratings), session.Drivers.Count);
        }
        return _sof;
    }
}
