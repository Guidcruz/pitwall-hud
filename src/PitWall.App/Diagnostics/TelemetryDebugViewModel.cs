using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PitWall.App.Services;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Recording;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Diagnostics;

/// <summary>Uma linha da tabela de carros do painel de debug (dados do jogo + cálculos da Etapa 2).</summary>
public sealed record CarRow(
    int Pos, int ClassPos, string Number, string Driver, string Class, string Rating, string IrDelta,
    string License, string Lap, string Pct, string Gap, string Interval, string Last, string Best, string Pit,
    string Stint, string Tire, string Gained, string Status, string Surface, bool IsPlayer, bool IsFastest);

/// <summary>
/// Linha atualizada no lugar: trocar a lista inteira a cada atualização fazia a tabela recriar todas as células
/// (70–78 MB/s alocados com o painel aberto, medido em 2026-10-09).
/// </summary>
public sealed partial class CarRowItem(CarRow row) : ObservableObject
{
    [ObservableProperty] private CarRow _row = row;
}

/// <summary>
/// Painel de diagnóstico da Etapa 1: mostra o que o conector está lendo (combustível, posição, carros) e permite
/// gravar a sessão ou reproduzir uma gravação. Atualiza a 5 Hz.
/// </summary>
public sealed partial class TelemetryDebugViewModel : ObservableObject, IDisposable
{
    private readonly TelemetryService _telemetry;
    private readonly AppPaths _paths;
    private readonly DispatcherTimer _timer;
    private long _lastSequence = -1;
    private long _lastCarsTicks;

    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private string _source = "";
    [ObservableProperty] private string _track = "";
    [ObservableProperty] private string _session = "";
    [ObservableProperty] private string _remaining = "";
    [ObservableProperty] private string _weather = "";
    [ObservableProperty] private string _sof = "";
    [ObservableProperty] private string _fuel = "";
    [ObservableProperty] private string _position = "";
    [ObservableProperty] private string _lap = "";
    [ObservableProperty] private string _lastBest = "";
    [ObservableProperty] private string _incidents = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _pitService = "";
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private string _recordingText = "";
    [ObservableProperty] private bool _isReplay;
    [ObservableProperty] private double _replaySpeed = 1;

    public TelemetryDebugViewModel(TelemetryService telemetry, AppPaths paths)
    {
        _telemetry = telemetry;
        _paths = paths;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Loc.Instance.PropertyChanged += OnLanguageChanged;
        Refresh();
    }

    public void Dispose()
    {
        _timer.Stop();
        Loc.Instance.PropertyChanged -= OnLanguageChanged;
    }

    /// <summary>Carros da tabela, atualizados no lugar.</summary>
    public ObservableCollection<CarRowItem> Cars { get; } = new();

    /// <summary>Janela minimizada: nada a mostrar, nada a atualizar.</summary>
    public bool Paused { get; set; }

    [RelayCommand]
    private async Task ToggleRecordingAsync()
    {
        if (_telemetry.Recorder is null)
            _telemetry.StartRecording();
        else
            await _telemetry.StopRecordingAsync();
        Refresh();
    }

    [RelayCommand]
    private async Task OpenRecordingAsync()
    {
        Directory.CreateDirectory(_paths.Recordings);
        var dialog = new OpenFileDialog
        {
            InitialDirectory = _paths.Recordings,
            Filter = $"{Loc.Instance["Debug.RecordingFilter"]} (*.pwrec)|*.pwrec",
        };
        if (dialog.ShowDialog() != true)
            return;
        await _telemetry.UseReplayAsync(dialog.FileName);
        ApplySpeed();
        _lastSequence = -1;
        Refresh();
    }

    [RelayCommand]
    private async Task UseLiveAsync()
    {
        await _telemetry.UseLiveAsync();
        _lastSequence = -1;
        Refresh();
    }

    [RelayCommand]
    private void OpenRecordingsFolder()
    {
        Directory.CreateDirectory(_paths.Recordings);
        Process.Start(new ProcessStartInfo(_paths.Recordings) { UseShellExecute = true });
    }

    partial void OnReplaySpeedChanged(double value) => ApplySpeed();

    private void ApplySpeed()
    {
        if (_telemetry.Current is ReplayConnector replay)
            replay.Speed = ReplaySpeed;
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        _lastSequence = -1;
        Refresh();
    }

    private void Refresh()
    {
        var connector = _telemetry.Current;
        var culture = Loc.Instance.Culture;
        IsReplay = _telemetry.IsReplay;
        Source = IsReplay
            ? Loc.Instance.Format("Game.Replay", Math.Round(connector.UpdateRateHz))
            : connector.State == Core.Abstractions.ConnectionState.Connected
                ? Loc.Instance.Format("Game.Connected", Math.Round(connector.UpdateRateHz))
                : Loc.Instance["Game.Waiting"];

        var recorder = _telemetry.Recorder;
        IsRecording = recorder is not null;
        RecordingText = recorder is null
            ? ""
            : Loc.Instance.Format("Debug.RecordingStatus", recorder.FramesWritten, Path.GetFileName(recorder.Path));

        if (Paused)
            return;
        var snap = connector.Latest;
        HasData = snap is not null && connector.State == Core.Abstractions.ConnectionState.Connected;
        if (snap is null || snap.Sequence == _lastSequence)
            return;
        _lastSequence = snap.Sequence;

        var s = snap.Session;
        Track = TrackNames.Display(s);
        Session = $"{s.SessionName} · {Loc.Instance["Session." + s.Kind]} · {snap.State.Phase}";
        Remaining = snap.State.TimeRemainingSec is { } t
            ? RaceFormat.Duration(t) + (snap.State.LapsRemaining is { } l ? $" · {l}" : "")
            : snap.State.LapsRemaining?.ToString(culture) ?? "—";
        Weather = Loc.Instance.Format("Debug.WeatherValue", snap.Weather.TrackTempC ?? double.NaN,
            snap.Weather.AirTempC ?? double.NaN);

        var p = snap.Player;
        var me = snap.PlayerCar;
        Fuel = Loc.Instance.Format("Debug.FuelValue", p.FuelLiters, p.FuelCapacityLiters, p.FuelMaxAllowedLiters);
        Position = me is null || me.Position <= 0
            ? "—"
            : Loc.Instance.Format("Debug.PositionValue", me.Position, me.ClassPosition);
        Lap = string.Format(culture, "{0} · {1:0.0}%", p.Lap, p.LapDistPct * 100);
        LastBest = $"{RaceFormat.LapTime(p.LastLapSec, culture)} / {RaceFormat.LapTime(p.BestLapSec, culture)}";
        Incidents = s.IncidentLimit is { } limit
            ? string.Format(culture, "{0} / {1}", p.IncidentCount, limit)
            : p.IncidentCount.ToString(culture);
        // A quantidade aparece mesmo sem "abastecer" marcado (o menu do jogo mostra "Add" sempre).
        // Sem as variáveis do menu de pit (simulador, outro jogo), "—".
        PitService = p.PitService is not { } pit ? "—"
            : string.Format(culture, "+{0:0.0} L · {1}", pit.FuelToAddLiters,
                pit.Flags == PitServiceFlags.None ? Loc.Instance["Debug.PitServiceNone"] : pit.Flags);
        Status = Loc.Instance[p.InGarage ? "Debug.InGarage" : p.IsOnTrack ? "Debug.OnTrack" : "Debug.OffCar"];

        // A tabela de carros é diagnóstico: 2 vezes por segundo bastam.
        var now = Environment.TickCount64;
        if (now - _lastCarsTicks < 500)
            return;
        _lastCarsTicks = now;

        // Mesma montagem que o overlay Standings vai usar: por classe, com gaps, ±iR e acompanhamento.
        var standings = StandingsBuilder.Build(snap, _telemetry.Tracker.Current);
        Sof = string.Join(" · ", standings.Classes.Select(c =>
            $"{c.Class.ShortName} {RaceFormat.Thousands(c.Sof, culture)}"));
        var rows = standings.Classes.SelectMany(c => c.Rows).ToList();
        while (Cars.Count > rows.Count)
            Cars.RemoveAt(Cars.Count - 1);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = ToRow(rows[i], snap.PlayerCarIdx, culture);
            if (i < Cars.Count)
                Cars[i].Row = row;
            else
                Cars.Add(new CarRowItem(row));
        }
    }

    private static CarRow ToRow(StandingsRow r, int playerCarIdx, CultureInfo culture)
    {
        var c = r.Car;
        var tr = r.Tracking;
        var loc = Loc.Instance;
        return new CarRow(
            c.Position,
            c.ClassPosition,
            c.Driver.Number,
            c.Driver.Name,
            c.Driver.Class.ShortName,
            c.Driver.IRating is { } ir ? RaceFormat.Thousands(ir, culture) : "—",
            r.IRatingDelta is { } d ? RaceFormat.Signed(d, culture) : "—",
            c.Driver.License?.Text ?? "—",
            c.Lap >= 0 ? c.Lap.ToString(culture) : "—",
            c.LapDistPct >= 0 ? (c.LapDistPct * 100).ToString("0.0", culture) : "—",
            r.Gap.IsLeader ? loc["Std.Leader"]
                : r.Gap.LapsBehind > 0 ? loc.Format("Std.LapsDown", r.Gap.LapsBehind)
                : RaceFormat.Gap(r.Gap.GapSec, 3, culture),
            r.Gap.IsLeader ? "—"
                : r.Gap.IntervalLaps > 0 ? loc.Format("Std.LapsDown", r.Gap.IntervalLaps)
                : RaceFormat.Gap(r.Gap.IntervalSec, 3, culture),
            RaceFormat.LapTime(c.LastLapSec, culture),
            RaceFormat.LapTime(c.BestLapSec, culture),
            tr is not { } t0 ? "—" : t0.InPitLane ? loc["Std.InPit"] : t0.PitStops.ToString(culture),
            tr is { } t1 ? loc.Format("Unit.LapsShort", t1.StintLaps) : "—",
            tr is { } t2 ? $"{loc.Format("Unit.LapsShort", t2.TireAgeLaps)} · {c.TireCompound}" : "—",
            tr?.PositionsGained switch { > 0 and var g => $"▲{g}", < 0 and var g => $"▼{-g}", 0 => "—", _ => "" },
            tr is { Status: not CarStatus.None } t3 ? loc["Status." + t3.Status] : "",
            c.Surface.ToString(),
            c.CarIdx == playerCarIdx,
            r.IsClassFastestLap);
    }
}
