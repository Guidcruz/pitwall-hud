using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Fuel;

/// <summary>Uma estatística da grade (rótulo, valor, linha de baixo).</summary>
public sealed partial class FuelStatItem(string key) : ObservableObject
{
    public string Key { get; } = key;
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private string _sub = "";
    [ObservableProperty] private Brush _valueBrush = Brushes.White;
    [ObservableProperty] private Brush _subBrush = Brushes.Gray;
}

public sealed partial class FuelCompactItem : ObservableObject
{
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private Brush _valueBrush = Brushes.White;
}

/// <summary>Um cartão da estratégia (parar cedo, parar tarde, poupar).</summary>
public sealed partial class FuelStrategyItem : ObservableObject
{
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _head = "";
    [ObservableProperty] private Brush _headBrush = Brushes.White;
    [ObservableProperty] private bool _highlight;
    [ObservableProperty] private string _line = "";
    [ObservableProperty] private string _note = "";
}

/// <summary>
/// Combustível (docs/04 §3): monta o <see cref="FuelContext"/> a partir do snapshot, do histórico de voltas e do
/// Standings (posição após o pit) e mostra o que o <see cref="FuelPresenter"/> decide. Atualiza a 5 Hz. Estratégia e
/// planejador pré-corrida são de todos (GR-020); o consumo salvo vem de data/fuel-history.json.
/// </summary>
public sealed partial class FuelViewModel : ObservableObject
{
    private readonly ITelemetrySource _telemetry;
    private readonly Func<FuelSettings> _settings;
    private readonly Func<UnitSettings> _units;
    private readonly Func<string, SavedConsumption?> _savedFuel;
    private readonly DispatcherTimer _timer;
    private readonly Beeper _beeper = new();
    private long _lastSequence = -1;
    private bool _warned;
    private SessionInfo? _comboSession;
    private string? _comboCar;
    private string? _comboKey;
    private string _carTrack = "";

    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private bool _showFull;
    [ObservableProperty] private bool _showCompact;
    [ObservableProperty] private bool _showBar;
    [ObservableProperty] private string _lapLine = "";
    [ObservableProperty] private bool _boxBanner;
    [ObservableProperty] private string _boxText = "";
    [ObservableProperty] private string _fuelText = "";
    [ObservableProperty] private string _capacityText = "";
    [ObservableProperty] private string _percentText = "";
    [ObservableProperty] private GridLength _fillLength = new(0, GridUnitType.Star);
    [ObservableProperty] private GridLength _restLength = new(1, GridUnitType.Star);
    [ObservableProperty] private bool _low;
    [ObservableProperty] private bool _showPitBox;
    [ObservableProperty] private string _pitHead = "";
    [ObservableProperty] private string _addText = "";
    [ObservableProperty] private string _addBefore = "";
    [ObservableProperty] private string _addValue = "";
    [ObservableProperty] private string _addAfter = "";
    [ObservableProperty] private bool _hasAddValue;
    [ObservableProperty] private string _menuText = "";
    [ObservableProperty] private bool _menuWarn;
    [ObservableProperty] private string _windowText = "";
    [ObservableProperty] private bool _showProjection;
    [ObservableProperty] private string _projectionText = "";
    [ObservableProperty] private string _projectionBreak = "";
    [ObservableProperty] private string _projectionAlt = "";
    [ObservableProperty] private bool _showPitMath;
    [ObservableProperty] private bool _showStrategy;
    [ObservableProperty] private bool _strategyBelow;
    [ObservableProperty] private int _strategyRow;
    [ObservableProperty] private int _strategyColumn = 1;
    [ObservableProperty] private string _strategyMessage = "";
    [ObservableProperty] private PlannerDisplay? _preRace;
    [ObservableProperty] private bool _showPlanner;
    [ObservableProperty] private bool _plannerNumbers;
    [ObservableProperty] private bool _plannerMessage;
    [ObservableProperty] private bool _hasStrategyMessage;

    /// <param name="savedFuel">Consumo salvo de uma combinação de carro e pista (<see cref="FuelHistory.KeyFor"/>).</param>
    public FuelViewModel(ITelemetrySource telemetry, Func<FuelSettings> settings, Func<UnitSettings> units,
        Func<string, SavedConsumption?> savedFuel)
    {
        _units = units;
        _savedFuel = savedFuel;
        _telemetry = telemetry;
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Render);
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Fuel, refresh);
        Loc.Instance.PropertyChanged += (_, _) => _lastSequence = -1;
    }

    public ObservableCollection<FuelStatItem> Stats { get; } = new();
    public ObservableCollection<FuelCompactItem> Compact { get; } = new();
    public ObservableCollection<FuelStrategyItem> Strategy { get; } = new();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(_settings().RefreshHz, 1, 30));
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Fuel, Refresh);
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
        var display = FuelPresenter.Build(BuildContext(snap, s), s,
            new PitLossParams { Mode = s.ServiceMode }, culture, _units().Fuel);

        // Aviso sonoro: um bipe quando o aviso de combustível baixo ou a faixa "entre no box" aparece.
        if (display.Alert && !_warned && s.Sound)
            _beeper.Beep();
        _warned = display.Alert;

        // Antes da largada, o planejador ocupa o lugar do overlay (mockup Fuel.dc.html, cenário "Antes da largada").
        PreRace = display.PreRace;
        ShowPlanner = display.PreRace is not null;
        PlannerNumbers = display.PreRace?.HasNumbers == true;
        PlannerMessage = display.PreRace?.HasNumbers == false;
        ShowFull = display.PreRace is null && s.Layout == FuelLayout.Full;
        ShowCompact = display.PreRace is null && s.Layout == FuelLayout.Compact;
        ShowBar = s.Items.Bar;
        LapLine = display.LapLine;
        BoxBanner = display.BoxBanner;
        BoxText = display.BoxText;
        FuelText = display.FuelText;
        CapacityText = "/ " + display.CapacityText;
        PercentText = display.PercentText;
        FillLength = new GridLength(Math.Max(display.Fill, 0.0001), GridUnitType.Star);
        RestLength = new GridLength(Math.Max(1 - display.Fill, 0.0001), GridUnitType.Star);
        Low = display.Low;
        ShowPitBox = display.ShowPitBox;
        PitHead = display.PitHead;
        AddText = display.AddText;
        AddBefore = display.AddBefore;
        AddValue = display.AddValue;
        AddAfter = display.AddAfter;
        HasAddValue = display.AddValue.Length > 0;
        // Com um espaço antes, para ficar ao lado do número quando cabe e quebrar para baixo quando não cabe.
        MenuText = display.MenuText.Length > 0 ? "   " + display.MenuText : "";
        MenuWarn = display.MenuWarn;
        WindowText = display.WindowText;
        ShowProjection = display.ShowProjection;
        ProjectionText = display.ProjectionText;
        ProjectionBreak = display.ProjectionBreak;
        ProjectionAlt = display.ProjectionAlt;
        ShowPitMath = display.ShowPitMath;
        ShowStrategy = display.ShowStrategy;
        StrategyBelow = display.StrategyBelow;
        StrategyRow = display.StrategyBelow ? 1 : 0;
        StrategyColumn = display.StrategyBelow ? 0 : 1;
        StrategyMessage = display.StrategyMessage;
        HasStrategyMessage = display.StrategyMessage.Length > 0;

        var cards = display.Strategy ?? [];
        while (Strategy.Count > cards.Count)
            Strategy.RemoveAt(Strategy.Count - 1);
        while (Strategy.Count < cards.Count)
            Strategy.Add(new FuelStrategyItem());
        for (var i = 0; i < cards.Count; i++)
        {
            var card = Strategy[i];
            card.Title = cards[i].Title;
            card.Head = cards[i].Head;
            card.HeadBrush = Brush(cards[i].HeadTone);
            card.Highlight = cards[i].Highlight;
            card.Line = cards[i].Line;
            card.Note = cards[i].Note;
        }

        if (!Stats.Select(x => x.Key).SequenceEqual(display.Stats.Select(x => x.Key)))
        {
            Stats.Clear();
            foreach (var stat in display.Stats)
                Stats.Add(new FuelStatItem(stat.Key));
        }
        for (var i = 0; i < display.Stats.Count; i++)
        {
            var d = display.Stats[i];
            var item = Stats[i];
            item.Label = d.Label;
            item.Value = d.Value;
            item.Sub = d.Sub;
            item.ValueBrush = Brush(d.ValueTone);
            item.SubBrush = Brush(d.SubTone);
        }

        while (Compact.Count > display.Compact.Count)
            Compact.RemoveAt(Compact.Count - 1);
        while (Compact.Count < display.Compact.Count)
            Compact.Add(new FuelCompactItem());
        for (var i = 0; i < display.Compact.Count; i++)
        {
            Compact[i].Label = display.Compact[i].Label;
            Compact[i].Value = display.Compact[i].Value;
            Compact[i].ValueBrush = Brush(display.Compact[i].Tone);
        }
    }

    private FuelContext BuildContext(RaceSnapshot snap, FuelSettings s)
    {
        var p = snap.Player;
        var session = snap.Session;
        var laps = _telemetry.PlayerLaps;
        var tracking = _telemetry.Tracking;
        var saved = SavedFor(snap);

        // Consumo: média das voltas válidas; sem elas, a das voltas medidas, o consumo salvo desta combinação ou a
        // estimativa pela volta atual (docs/05 §5.1.1, docs/11 · largada). As contas ficam no Core.
        var refLap = FuelCalculator.ReferenceLapTime(laps.AverageLapTime(), p.BestLapSec, p.LastLapSec, saved,
            session.PlayerCar.EstLapTimeSec);
        var consumption = FuelCalculator.Consumption(laps.AverageFuel(s.AverageLaps, s.IgnoreAtypicalLaps),
            laps.MeasuredAverageFuel(s.AverageLaps), saved, _telemetry.FuelPerLapEstimate);

        // Voltas da corrida: por voltas, o total; por tempo, a estimativa de 5.2 pelo ritmo do líder.
        var raceLaps = LapsRemaining.RaceLaps(snap, tracking, refLap);
        return new FuelContext(
            Kind: session.Kind,
            FuelLiters: p.FuelLiters,
            CapacityLiters: p.FuelCapacityLiters,
            UsableCapacity: FuelCalculator.UsableCapacity(p.FuelCapacityLiters, p.FuelMaxAllowedLiters),
            Lap: Math.Max(p.Lap, 1),
            LapPct: Math.Clamp(p.LapDistPct, 0, 1),
            TotalLaps: raceLaps?.Total,
            TotalLapsEstimated: raceLaps?.Estimated == true,
            Average: consumption?.PerLap,
            AverageEstimated: consumption?.Estimated == true,
            LastLapFuel: laps.LastLapFuel,
            TestStintLaps: tracking.Get(snap.PlayerCarIdx)?.StintLaps,
            MandatoryStop: s.MandatoryStopFor(session.SeriesId),
            Standing: s.Items.PositionAfterPit && session.Kind == SessionKind.Race ? Standing(snap) : null,
            ValidLaps: laps.ValidCount,
            // No grid e na volta de apresentação; some quando a corrida começa.
            Planner: session.Kind == SessionKind.Race && SessionClock.BeforeStart(snap.State.Phase)
                ? new PlannerContext(_carTrack, saved, session.IsTimed ? session.TotalTimeSec : null)
                : null,
            // Grátis (regra 4): o que está marcado no menu de pit, quando o jogo informa.
            PitMenu: p.PitService);
    }

    /// <summary>Consumo salvo do carro e da pista de agora (a chave só é refeita quando a sessão ou o carro mudam).</summary>
    private SavedConsumption? SavedFor(RaceSnapshot snap)
    {
        var car = snap.PlayerCar?.Driver.CarName;
        if (!ReferenceEquals(snap.Session, _comboSession) || car != _comboCar)
        {
            _comboSession = snap.Session;
            _comboCar = car;
            var session = snap.Session;
            var track = TrackNames.Full(session);
            _comboKey = string.IsNullOrEmpty(car) ? null : FuelHistory.KeyFor(car, TrackMap.KeyFor(session));
            _carTrack = string.IsNullOrEmpty(car) ? track : car + " · " + track;
        }
        return _comboKey is null ? null : _savedFuel(_comboKey);
    }

    /// <summary>Seu gap e posição na classe e os gaps dos outros carros da classe (mesmo cálculo do Standings).</summary>
    private (double, int, IReadOnlyList<(int, double)>)? Standing(RaceSnapshot snap) =>
        PitStopModel.ClassStanding(StandingsBuilder.Build(snap, _telemetry.Tracking), snap.PlayerCarIdx);

    private static Brush Brush(Tone tone) => ToneBrushes.Get(tone);
}
