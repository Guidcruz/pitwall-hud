using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Fuel;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>Uma combinação de carro e pista na lista "Consumo salvo": excluir pede confirmação (como os perfis).</summary>
public sealed partial class SavedFuelRow(string key, Action<string> delete) : ObservableObject
{
    public string Key { get; } = key;
    [ObservableProperty] private string _combo = "";
    [ObservableProperty] private string _meta = "";
    [ObservableProperty] private string _consumption = "";
    [ObservableProperty] private bool _isCurrent;
    [ObservableProperty] private bool _isConfirmingDelete;

    [RelayCommand]
    private void Delete()
    {
        if (!IsConfirmingDelete)
        {
            IsConfirmingDelete = true;
            return;
        }
        delete(Key);
    }
}

/// <summary>
/// Configuração do Combustível (docs/04 §3, mockup Fuel.dc.html): seções Itens exibidos (com "?"), Cálculo, Estratégia,
/// Alertas, Planejador, Quando aparece e Aparência, com os 5 cenários de prévia. Estratégia e planejador são de todos
/// (GR-020). "Parada obrigatória nesta série" fica salva por série, então só dá para ligar com uma sessão aberta.
/// </summary>
public sealed partial class FuelConfigViewModel : OverlayConfigViewModel
{
    private readonly Func<RaceSnapshot?> _live;
    private readonly FuelHistoryStore _history;
    private FuelSettings _previewSettings = new();

    [ObservableProperty] private string _itemsSummary = "";
    [ObservableProperty] private string _calcSummary = "";
    [ObservableProperty] private string _strategySummary = "";
    [ObservableProperty] private string _alertsSummary = "";
    [ObservableProperty] private string _plannerSummary = "";
    [ObservableProperty] private bool _hasSaved;

    /// <param name="live">O que o jogo (ou o replay) mostra agora: a série, para a parada obrigatória, e o carro e a
    /// pista, para destacar a combinação atual no consumo salvo.</param>
    /// <param name="history">Consumo salvo por carro e pista (data/fuel-history.json).</param>
    public FuelConfigViewModel(SettingsService settings, OverlayManager overlays, Action back, Func<RaceSnapshot?> live,
        FuelHistoryStore history)
        : base(OverlayIds.Fuel, settings, overlays, back, SampleRace.Fuel(SampleRace.FuelScenarios[0]))
    {
        _live = live;
        _history = history;

        Items =
        [
            Item("bar", i => i.Bar, (i, v) => i with { Bar = v }),
            Item("lapsTank", i => i.LapsInTank, (i, v) => i with { LapsInTank = v }),
            Item("avg", i => i.Average, (i, v) => i with { Average = v }),
            Item("last", i => i.LastLap, (i, v) => i with { LastLap = v }),
            Item("lapsRace", i => i.LapsRemaining, (i, v) => i with { LapsRemaining = v }),
            Item("stops", i => i.Stops, (i, v) => i with { Stops = v }),
            Item("add", i => i.Add, (i, v) => i with { Add = v }),
            Item("window", i => i.Window, (i, v) => i with { Window = v }),
            Item("proj", i => i.PositionAfterPit, (i, v) => i with { PositionAfterPit = v }),
            // A conta é da posição após o pit: sem ela, não há o que detalhar.
            Item("pitMath", i => i.PitMath, (i, v) => i with { PitMath = v }, enabled: () => S.Items.PositionAfterPit),
            Item("target", i => i.Stretch, (i, v) => i with { Stretch = v }),
            Item("strategy", i => i.Strategy, (i, v) => i with { Strategy = v }),
        ];

        AverageChoices = new ChoiceGroup<int>([(3, "3"), (5, "5"), (10, "10"), (0, "Fuel.Cfg.WholeRace")],
            () => S.AverageLaps, v => Update(s => s with { AverageLaps = v }), Laps);
        MarginChoices = new ChoiceGroup<double>([(0.5, "0.5"), (1, "1"), (2, "2")],
            () => S.MarginLaps, v => Update(s => s with { MarginLaps = v }), Laps);
        ServiceChoices = new ChoiceGroup<PitServiceMode>(
            [(PitServiceMode.Sequential, "Fuel.Cfg.Sequential"), (PitServiceMode.Simultaneous, "Fuel.Cfg.Simultaneous")],
            () => S.ServiceMode, v => Update(s => s with { ServiceMode = v }), k => Loc.Instance[k]);
        CalcSwitches =
        [
            new SwitchEntry("mandatory", () => SeriesId is { } id && S.MandatoryStopFor(id), SetMandatory,
                enabled: () => SeriesId is not null),
            new SwitchEntry("ignoreSlow", () => S.IgnoreAtypicalLaps, v => Update(s => s with { IgnoreAtypicalLaps = v }),
                line: "fuel.ignoreAtypicalLaps"),
        ];

        WarnChoices = new ChoiceGroup<int>([(2, "2"), (3, "3"), (5, "5")],
            () => S.WarnLapsInTank, v => Update(s => s with { WarnLapsInTank = v }), Laps);
        AlertSwitches =
        [
            new SwitchEntry("flashBar", () => S.RedBar, v => Update(s => s with { RedBar = v }), line: "fuel.redBar"),
            new SwitchEntry("blinkPit", () => S.BoxBanner, v => Update(s => s with { BoxBanner = v }), line: "fuel.boxBanner"),
            new SwitchEntry("sound", () => S.Sound, v => Update(s => s with { Sound = v }), line: "fuel.sound"),
        ];

        LayoutChoices = new ChoiceGroup<FuelLayout>([(FuelLayout.Full, "Fuel.Cfg.Full"), (FuelLayout.Compact, "Fuel.Cfg.Compact")],
            () => S.Layout, v => Update(s => s with { Layout = v }), k => Loc.Instance[k]);

        StrategySwitches =
        [
            new SwitchEntry("autoHideStrat", () => S.HideStrategyWithoutStop, v => Update(s => s with { HideStrategyWithoutStop = v }),
                line: "fuel.hideStrategyWithoutStop"),
            new SwitchEntry("stEarly", () => S.StrategyEarly, v => Update(s => s with { StrategyEarly = v }), line: "fuel.strategyEarly"),
            new SwitchEntry("stLate", () => S.StrategyLate, v => Update(s => s with { StrategyLate = v }), line: "fuel.strategyLate"),
            new SwitchEntry("stSave", () => S.StrategySave, v => Update(s => s with { StrategySave = v }), line: "fuel.strategySave"),
        ];
        StrategyPosition = new ChoiceGroup<StrategyPlacement>(
            [(StrategyPlacement.Side, "Fuel.Cfg.Side"), (StrategyPlacement.Below, "Fuel.Cfg.Below")],
            () => S.StrategyPlacement, v => Update(s => s with { StrategyPlacement = v }), k => Loc.Instance[k]);
        SaveChoices = new ChoiceGroup<double>([(0.10, "0.10"), (0.15, "0.15"), (0.20, "0.20")],
            () => S.SaveLitersPerLap, v => Update(s => s with { SaveLitersPerLap = v }), PerLap);
        PlannerSwitches =
        [
            new SwitchEntry("planAuto", () => S.SaveConsumption, v => Update(s => s with { SaveConsumption = v }),
                line: "fuel.saveConsumption"),
            new SwitchEntry("planShow", () => S.ShowPlanner, v => Update(s => s with { ShowPlanner = v }), line: "fuel.showPlanner"),
        ];

        Help(Items);
        Lines([.. CalcSwitches, .. AlertSwitches, .. StrategySwitches, .. PlannerSwitches]);
        SetSections(
            ("items", "Fuel.Cfg.Items", () => ItemsSummary),
            ("calc", "Fuel.Cfg.Calc", () => CalcSummary),
            ("strategy", "Fuel.Cfg.Strategy", () => StrategySummary),
            ("alerts", "Fuel.Cfg.Alerts", () => AlertsSummary),
            ("planner", "Fuel.Cfg.PlannerShort", () => PlannerSummary));

        SetScenarios(SampleRace.FuelScenarios
            .Select(k => (k, $"Fuel.Cfg.Scenario.{k}", (Func<PreviewScene>)(() => SampleRace.Fuel(k))))
            .ToList());

        // Uma corrida terminou (thread da telemetria) ou uma combinação foi apagada: a lista acompanha.
        history.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(new Action(RefreshSaved));
        RefreshSaved();
    }

    private FuelSettings S => Settings.Profile.Fuel;

    private long? SeriesId => _live()?.Session.SeriesId;

    public IReadOnlyList<OptionEntry> Items { get; }
    public ChoiceGroup<int> AverageChoices { get; }
    public ChoiceGroup<double> MarginChoices { get; }
    public ChoiceGroup<PitServiceMode> ServiceChoices { get; }
    public IReadOnlyList<SwitchEntry> CalcSwitches { get; }
    public ChoiceGroup<int> WarnChoices { get; }
    public IReadOnlyList<SwitchEntry> AlertSwitches { get; }
    public ChoiceGroup<FuelLayout> LayoutChoices { get; }
    public IReadOnlyList<SwitchEntry> StrategySwitches { get; }
    public ChoiceGroup<StrategyPlacement> StrategyPosition { get; }
    public ChoiceGroup<double> SaveChoices { get; }
    public IReadOnlyList<SwitchEntry> PlannerSwitches { get; }

    /// <summary>"Consumo salvo" por carro e pista, da corrida mais recente para a mais antiga.</summary>
    public ObservableCollection<SavedFuelRow> Saved { get; } = new();

    // Antes da largada, a prévia usa o consumo salvo de exemplo do mockup (2,81 L/v em 4 corridas).
    protected override FrameworkElement CreatePreview() =>
        new FuelView(Preview, () => _previewSettings, () => Settings.Settings.Units, _ => SampleRace.SavedFuel);

    protected override void Refresh()
    {
        var loc = Loc.Instance;
        var s = S;
        foreach (var item in Items)
        {
            item.Sync();
            item.Label = loc[$"Fuel.Cfg.Item.{item.Key}"];
            item.Sample = loc[$"Fuel.Cfg.Item.{item.Key}.Sample"];
            item.Description = loc[$"Fuel.Cfg.Item.{item.Key}.Desc"];
        }
        AverageChoices.Sync();
        MarginChoices.Sync();
        ServiceChoices.Sync();
        WarnChoices.Sync();
        LayoutChoices.Sync();
        StrategyPosition.Sync();
        SaveChoices.Sync();
        foreach (var w in CalcSwitches.Concat(AlertSwitches).Concat(StrategySwitches).Concat(PlannerSwitches))
        {
            w.Sync();
            w.Label = loc[$"Fuel.Cfg.{w.Key}"];
            w.Description = loc[$"Fuel.Cfg.{w.Key}.Desc"];
        }
        // Parada obrigatória: explica de qual série é, ou por que não dá para mexer.
        CalcSwitches[0].Description = loc[SeriesId is null ? "Fuel.Cfg.mandatory.NoSession" : "Fuel.Cfg.mandatory.Desc"];

        // A prévia não é de nenhuma série: mostra a parada obrigatória como está na série aberta agora.
        var mandatory = SeriesId is { } id && s.MandatoryStopFor(id);
        var sampleSeries = Preview.Scene.Snapshot.Session.SeriesId;
        _previewSettings = s with { MandatoryStopBySeries = new Dictionary<long, bool> { [sampleSeries] = mandatory } };

        ItemsSummary = loc.Format("Settings.OnCount", Items.Count(i => i.IsChecked), Items.Count);
        // Numa linha do trilho: a média ("média de 5 voltas"); os cartões da estratégia ligados.
        CalcSummary = s.AverageLaps > 0 ? loc.Format("Fuel.Cfg.Sum.Avg", s.AverageLaps) : loc["Fuel.Cfg.Sum.AvgRace"];
        StrategySummary = loc.Format("Settings.OnCount", new[] { s.StrategyEarly, s.StrategyLate, s.StrategySave }.Count(on => on), 3);
        AlertsSummary = loc.Format("Fuel.Cfg.AlertSummary", s.WarnLapsInTank);
        PlannerSummary = loc[s.ShowPlanner ? "Fuel.Cfg.PlannerOn" : "Fuel.Cfg.PlannerOff"];
        PreviewCaption = "";
        ScenarioDescription = CurrentScenario is { } key ? loc[$"Fuel.Cfg.Scenario.{key}.Desc"] : "";
        RefreshSaved();
    }

    /// <summary>"Ferrari 296 GT3 · Interlagos GP" · "4 corridas · última há 3 dias" · "2,81 L/v".</summary>
    private void RefreshSaved()
    {
        var loc = Loc.Instance;
        var unit = Settings.Settings.Units.Fuel;
        var perLap = loc[unit == FuelUnit.Gallons ? "Unit.GallonsPerLap" : "Unit.LitersPerLap"];
        var combos = _history.All();
        var current = CurrentComboKey();
        if (!Saved.Select(r => r.Key).SequenceEqual(combos.Select(c => c.Key)))
        {
            Saved.Clear();
            foreach (var c in combos)
                Saved.Add(new SavedFuelRow(c.Key, _history.Remove));
        }
        for (var i = 0; i < combos.Count; i++)
        {
            var c = combos[i];
            var row = Saved[i];
            row.Combo = c.Car + " · " + c.Track;
            row.Meta = loc.Format("Fuel.Cfg.SavedMeta",
                c.Count == 1 ? loc["Fuel.Plan.OneRace"] : loc.Format("Fuel.Plan.Races", c.Count),
                RelativeTime.Since(c.LastRaceUtc, DateTime.UtcNow));
            row.Consumption = Units.Fuel(c.PerLap, unit).ToString("0.00", loc.Culture) + " " + perLap;
            row.IsCurrent = c.Key == current;
        }
        HasSaved = combos.Count > 0;
    }

    /// <summary>A combinação de carro e pista aberta agora no jogo, para destacar na lista.</summary>
    private string? CurrentComboKey() =>
        _live() is { } snap && snap.PlayerCar?.Driver.CarName is { Length: > 0 } car
            ? FuelHistory.KeyFor(car, TrackMap.KeyFor(snap.Session))
            : null;

    private void SetMandatory(bool on)
    {
        if (SeriesId is not { } id)
            return;
        Update(s => s with { MandatoryStopBySeries = new Dictionary<long, bool>(s.MandatoryStopBySeries) { [id] = on } });
    }

    private OptionEntry Item(string key, Func<FuelItems, bool> get, Func<FuelItems, bool, FuelItems> set,
        Func<bool>? enabled = null) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }), enabled: enabled,
            line: LineKeys.Of("fuel.items", get, set));

    private void Update(Func<FuelSettings, FuelSettings> change) =>
        Settings.UpdateProfile(p => p with { Fuel = change(p.Fuel) });

    /// <summary>"3 voltas", "½ volta", "Corrida toda".</summary>
    private static string Laps(string key)
    {
        var loc = Loc.Instance;
        if (key.StartsWith("Fuel.", StringComparison.Ordinal))
            return loc[key];
        var n = double.Parse(key, CultureInfo.InvariantCulture);
        return n == 1 ? loc["Fuel.Cfg.OneLap"] : loc.Format(n < 1 ? "Fuel.Cfg.LapFraction" : "Fuel.Cfg.NLaps", Half(n));
    }

    /// <summary>"0,15 L/v" na cultura e na unidade de consumo do app.</summary>
    private static string PerLap(string key) =>
        double.Parse(key, CultureInfo.InvariantCulture).ToString("0.00", Loc.Instance.Culture) + " " + Loc.Instance["Unit.LitersPerLap"];

    private static string Half(double laps) => laps == 0.5 ? "½" : laps.ToString("0.#", Loc.Instance.Culture);
}
