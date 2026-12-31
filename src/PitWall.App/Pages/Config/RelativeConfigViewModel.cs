using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Relative;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using NameFmt = PitWall.Settings.NameFormat;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Relative (docs/04 §2, mockup Relative.dc.html): seções Carros exibidos, Colunas, Ordem das colunas,
/// Cores e avisos, Informações, Quando aparece e Aparência. iRating · ±iR · Licença segue o Standings. A configuração
/// própria e a tendência de ritmo ficam no roadmap, fora da tela (GR-020, decisão 3).
/// </summary>
public sealed partial class RelativeConfigViewModel : OverlayConfigViewModel
{
    [ObservableProperty] private string _carsSummary = "";
    [ObservableProperty] private string _columnsSummary = "";
    [ObservableProperty] private string _orderSummary = "";
    [ObservableProperty] private string _colorsSummary = "";
    [ObservableProperty] private string _infoSummary = "";

    public RelativeConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Relative, settings, overlays, back, SampleRace.Relative())
    {
        Ahead = new ChoiceGroup<int>([(2, "2"), (3, "3"), (4, "4")], () => S.Ahead, v => Update(s => s with { Ahead = v }), t => t);
        Behind = new ChoiceGroup<int>([(2, "2"), (3, "3"), (4, "4")], () => S.Behind, v => Update(s => s with { Behind = v }), t => t);
        // Com o seu nome (o da introdução), como no Standings e na prévia.
        NameChoices = new ChoiceGroup<NameFmt>(Enum.GetValues<NameFmt>().Select(f => (f, f.ToString())),
            () => S.Name, v => Update(s => s with { Name = v }),
            k => StandingsFormat.Name(SampleRace.PlayerDisplayName, Enum.Parse<NameFmt>(k)));
        WarnSeconds = new ChoiceGroup<int>([(2, "2 s"), (3, "3 s"), (5, "5 s")], () => S.FasterClassWarningSec,
            v => Update(s => s with { FasterClassWarningSec = v }), t => t);
        RateChoices = new ChoiceGroup<int>([(0, "Cfg.RateDefault"), (5, "5 Hz"), (10, "10 Hz"), (20, "20 Hz")],
            () => S.RefreshHz, v => Update(s => s with { RefreshHz = v }),
            k => k.StartsWith("Cfg.", StringComparison.Ordinal) ? Loc.Instance.Format(k, settings.Settings.Performance.TableRefreshHz) : k);

        CarSwitches =
        [
            new SwitchEntry("showPit", () => S.ShowPitCars, v => Update(s => s with { ShowPitCars = v }), line: "relative.showPitCars"),
            new SwitchEntry("hideOffline", () => S.HideDisconnected, v => Update(s => s with { HideDisconnected = v }),
                line: "relative.hideDisconnected"),
        ];
        ColumnNamesSwitch = new SwitchEntry("colNames", () => S.ColumnNames, v => Update(s => s with { ColumnNames = v }),
            line: "relative.columnNames");
        Columns =
        [
            Column("pos", c => c.Position, (c, v) => c with { Position = v }),
            Column("num", c => c.Number, (c, v) => c with { Number = v }),
            // O nome sempre aparece: a caixa fica marcada e apagada, com o formato no botão da linha (L.24, como o Standings).
            new OptionEntry("name", () => true, _ => { }, formats: NameChoices.Options, enabled: () => false, line: "relative.name"),
            Column("rating", c => c.Rating, (c, v) => c with { Rating = v }),
            Column("gap", c => c.Gap, (c, v) => c with { Gap = v }, GapFormats()),
        ];
        ColorSwitches =
        [
            new SwitchEntry("lapColors", () => S.LapColors, v => Update(s => s with { LapColors = v }), line: "relative.lapColors"),
            new SwitchEntry("fasterWarn", () => S.FasterClassWarning, v => Update(s => s with { FasterClassWarning = v }),
                line: "relative.fasterClassWarning"),
            new SwitchEntry("dimPit", () => S.DimPitCars, v => Update(s => s with { DimPitCars = v }), line: "relative.dimPitCars"),
        ];
        TitleSwitch = new SwitchEntry("title", () => S.Title, v => Update(s => s with { Title = v }), line: "relative.title");

        OrderEditor = new ColumnOrderEditor(RelativeColumn.DefaultOrder, () => S.ColumnOrder,
            order => Update(s => s with { ColumnOrder = order }), IsColumnVisible, "Rel.Cfg.Order.", "Rel.Cfg.Head.", firstNumber: 1);
        Info = new InfoEditor(() => S.Info, info => Update(s => s with { Info = info }));
        Help(Columns);
        Lines([.. CarSwitches, .. ColorSwitches, ColumnNamesSwitch, TitleSwitch]);
        SetSections(
            ("cars", "Rel.Cfg.Cars", () => CarsSummary),
            ("columns", "Rel.Cfg.Columns", () => ColumnsSummary),
            ("order", "Std.Cfg.GroupOrder", () => OrderSummary),
            ("colors", "Rel.Cfg.Colors", () => ColorsSummary),
            ("info", "Std.Cfg.TabInfo", () => InfoSummary));
        SetScenarios([]);
    }

    private RelativeSettings S => Settings.Profile.Relative;

    public ChoiceGroup<int> Ahead { get; }
    public ChoiceGroup<int> Behind { get; }
    public ChoiceGroup<NameFmt> NameChoices { get; }
    public ChoiceGroup<int> WarnSeconds { get; }
    public ChoiceGroup<int> RateChoices { get; }
    public IReadOnlyList<SwitchEntry> CarSwitches { get; }
    public SwitchEntry ColumnNamesSwitch { get; }
    public IReadOnlyList<OptionEntry> Columns { get; }
    public IReadOnlyList<SwitchEntry> ColorSwitches { get; }
    public SwitchEntry TitleSwitch { get; }
    public ColumnOrderEditor OrderEditor { get; }
    public InfoEditor Info { get; }

    protected override FrameworkElement CreatePreview() =>
        new RelativeView(Preview, () => Settings.Profile.Relative, () => Settings.Profile.Standings, () => Settings.Settings.Performance,
            Settings.BarOptions);

    [RelayCommand]
    private void ResetOrder() => OrderEditor.Reset();

    protected override void Refresh()
    {
        var loc = Loc.Instance;
        var s = S;
        Ahead.Sync();
        Behind.Sync();
        NameChoices.Sync();
        WarnSeconds.Sync();
        RateChoices.Sync();
        foreach (var gapFormat in _gapFormats)
            gapFormat();
        foreach (var w in CarSwitches.Concat(ColorSwitches).Append(ColumnNamesSwitch).Append(TitleSwitch))
        {
            w.Sync();
            w.Label = loc[$"Rel.Cfg.{w.Key}"];
            w.Description = loc[$"Rel.Cfg.{w.Key}.Desc"];
        }
        foreach (var c in Columns)
        {
            c.Sync();
            c.Label = loc[$"Rel.Cfg.Col.{c.Key}"];
            c.Description = loc[$"Rel.Cfg.Col.{c.Key}.Desc"];
            // O nome de exemplo já está no botão de formato da linha.
            c.Sample = c.Key == RelativeColumn.Name ? "" : loc[$"Rel.Cfg.Col.{c.Key}.Sample"];
        }
        OrderEditor.Refresh();
        Info.Refresh();

        CarsSummary = loc.Format("Rel.Cfg.CarsSummary", s.Ahead, s.Behind);
        ColumnsSummary = loc.Format("Cfg.Sum.ColumnsOn",
            new[] { s.Columns.Position, s.Columns.Number, s.Columns.Rating, s.Columns.Gap }.Count(x => x) + 1, 5);
        OrderSummary = loc[OrderEditor.IsCustom ? "Cfg.Sum.OrderCustom" : "Cfg.Sum.OrderDefault"];
        ColorsSummary = loc.Format("Settings.OnCount", ColorSwitches.Count(w => w.IsOn), ColorSwitches.Count);
        InfoSummary = loc.Format("Cfg.Sum.Info", Info.Top.Count, Info.Bottom.Count);
        PreviewCaption = loc["Rel.Cfg.PreviewCaption"];
    }

    private readonly List<Action> _gapFormats = new();

    private OptionEntry Column(string key, Func<RelativeColumns, bool> get, Func<RelativeColumns, bool, RelativeColumns> set,
        IReadOnlyList<ChoiceOption>? formats = null) =>
        new(key, () => get(S.Columns), v => Update(s => s with { Columns = set(s.Columns, v) }), formats: formats,
            line: LineKeys.Of("relative.columns", get, set));

    private IReadOnlyList<ChoiceOption> GapFormats()
    {
        var group = new ChoiceGroup<int>([(1, "Rel.Cfg.Gap1"), (3, "Rel.Cfg.Gap3")], () => S.GapDecimals,
            v => Update(s => s with { GapDecimals = v }), Tr);
        _gapFormats.Add(group.Sync);
        return group.Options;
    }

    private bool IsColumnVisible(string key)
    {
        var c = S.Columns;
        return key switch
        {
            RelativeColumn.Position => c.Position,
            RelativeColumn.Number => c.Number,
            RelativeColumn.Name => true,
            RelativeColumn.Rating => c.Rating,
            RelativeColumn.Gap => c.Gap,
            _ => false, // tendência de ritmo: ainda não existe
        };
    }

    private void Update(Func<RelativeSettings, RelativeSettings> change) =>
        Settings.UpdateProfile(p => p with { Relative = change(p.Relative) });

    private static string Tr(string key) => key.StartsWith("Rel.", StringComparison.Ordinal) ? Loc.Instance[key] : key;
}
