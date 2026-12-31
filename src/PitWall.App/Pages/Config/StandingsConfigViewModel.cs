using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using DensityMode = PitWall.Settings.Density;
using NameFmt = PitWall.Settings.NameFormat;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Standings (docs/04 §1, canvas Config-Standings): seções Classes, Colunas, Ordem das colunas,
/// Informações, Destaques e pit, Quando aparece e Aparência. O que ainda não existe no overlay (tendência de ritmo,
/// projeção após o pit, estilo Broadcast, montador da pílula) fica no roadmap, fora da tela (GR-020, decisão 3).
/// </summary>
public sealed partial class StandingsConfigViewModel : OverlayConfigViewModel
{
    private const int MaxTop = 10;

    // Colunas por grupo (seção Colunas), na ordem do canvas.
    private static readonly string[] PositionKeys = ["overall", "status", "gain"];
    private static readonly string[] DriverKeys = ["num", "flag", "car"];
    private static readonly string[] RatingKeys = ["ir", "irGain", "lic"];
    private static readonly string[] RaceKeys = ["pit", "tire", "stint"];
    private static readonly string[] TimeKeys = ["last", "best", "gap", "int"];

    [ObservableProperty] private string _classesSummary = "";
    [ObservableProperty] private string _columnsSummary = "";
    [ObservableProperty] private string _highlightsSummary = "";
    [ObservableProperty] private string _orderSummary = "";
    [ObservableProperty] private string _infoSummary = "";

    [ObservableProperty] private string _myClassTop = "";
    [ObservableProperty] private string _otherClassesTop = "";
    [ObservableProperty] private string _around = "";
    [ObservableProperty] private bool _isCombined;

    public StandingsConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Standings, settings, overlays, back, SampleRace.Race())
    {
        ModeChoices = new ChoiceGroup<MulticlassMode>(
            [(MulticlassMode.AllClasses, "Std.Cfg.ModeAll"), (MulticlassMode.MyClassOnly, "Std.Cfg.ModeMine")],
            () => S.Mode, v => Update(s => s with { Mode = v }), Tr);
        // Com o seu nome (o da introdução), como na prévia; refeito a cada vez que a tela abre.
        NameChoices = new ChoiceGroup<NameFmt>(Enum.GetValues<NameFmt>().Select(f => (f, f.ToString())),
            () => S.Name, v => Update(s => s with { Name = v }),
            k => StandingsFormat.Name(SampleRace.PlayerDisplayName, Enum.Parse<NameFmt>(k)));
        TeamNameChoices = new ChoiceGroup<TeamNameMode>(
            [(TeamNameMode.Team, "Std.Cfg.TeamName.Team"), (TeamNameMode.Driver, "Std.Cfg.TeamName.Driver"),
             (TeamNameMode.Both, "Std.Cfg.TeamName.Both")],
            () => S.TeamName, v => Update(s => s with { TeamName = v }), Tr);
        GroupingChoices = new ChoiceGroup<RatingGrouping>(
            [(RatingGrouping.Combined, "Std.Cfg.Combined"), (RatingGrouping.Separate, "Std.Cfg.Separate")],
            () => S.RatingGrouping, v => Update(s => s with { RatingGrouping = v }), Tr);
        DensityChoices = new ChoiceGroup<DensityMode>([(DensityMode.Normal, "Std.Cfg.Normal"), (DensityMode.Compact, "Std.Cfg.Compact")],
            () => S.Density, v => Update(s => s with { Density = v }), Tr);

        Highlights =
        [
            new SwitchEntry("highlightMe", () => S.HighlightMe, v => Update(s => s with { HighlightMe = v }),
                line: "standings.highlightMe"),
            new SwitchEntry("fastestLap", () => S.HighlightFastestLap, v => Update(s => s with { HighlightFastestLap = v }),
                line: "standings.highlightFastestLap"),
        ];

        Columns = new Dictionary<string, OptionEntry>
        {
            ["overall"] = Column("overall", c => c.Overall, (c, v) => c with { Overall = v }),
            ["status"] = Column("status", c => c.Status, (c, v) => c with { Status = v }),
            ["gain"] = Column("gain", c => c.Gained, (c, v) => c with { Gained = v }),
            ["num"] = Column("num", c => c.Number, (c, v) => c with { Number = v }),
            ["flag"] = Column("flag", c => c.Flag, (c, v) => c with { Flag = v }, Formats(
                [(FlagFormat.Flag, "Std.Cfg.FlagFlag"), (FlagFormat.Code, "Std.Cfg.FlagCode")],
                () => S.Flag, v => Update(s => s with { Flag = v }))),
            ["car"] = Column("car", c => c.Car, (c, v) => c with { Car = v }, Formats(
                [(CarFormat.Logo, "Std.Cfg.CarLogo"), (CarFormat.LogoModel, "Std.Cfg.CarLogoModel"), (CarFormat.Model, "296 GT3"),
                 (CarFormat.Brand, "Ferrari"), (CarFormat.BrandModel, "Ferrari 296 GT3"), (CarFormat.Abbreviation, "FER")],
                () => S.Car, v => Update(s => s with { Car = v }))),
            ["ir"] = Column("ir", c => c.IRating, (c, v) => c with { IRating = v }, Formats(
                [(IRatingFormat.Short, "2.4k"), (IRatingFormat.Full, "2412")],
                () => S.IRating, v => Update(s => s with { IRating = v }))),
            ["irGain"] = Column("irGain", c => c.IRatingDelta, (c, v) => c with { IRatingDelta = v }),
            ["lic"] = Column("lic", c => c.License, (c, v) => c with { License = v }, Formats(
                [(LicenseFormat.Full, "B 3.21"), (LicenseFormat.Letter, "B"), (LicenseFormat.SafetyRatingOnly, "Std.Cfg.SrOnly")],
                () => S.License, v => Update(s => s with { License = v }))),
            ["pit"] = Column("pit", c => c.Pit, (c, v) => c with { Pit = v }),
            ["tire"] = Column("tire", c => c.Tire, (c, v) => c with { Tire = v }, Formats(
                [(TireFormat.Icon, "Std.Cfg.TireIcon"), (TireFormat.IconAge, "Std.Cfg.TireIconAge"),
                 (TireFormat.TextAge, "Std.Cfg.TireTextAge"), (TireFormat.AgeOnly, "Std.Cfg.TireAgeOnly")],
                () => S.Tire, v => Update(s => s with { Tire = v }))),
            ["stint"] = Column("stint", c => c.Stint, (c, v) => c with { Stint = v }, Formats(
                [(StintFormat.Laps, "Std.Cfg.StintLaps"), (StintFormat.Time, "Std.Cfg.StintTime"), (StintFormat.Both, "Std.Cfg.StintBoth")],
                () => S.Stint, v => Update(s => s with { Stint = v }))),
            ["last"] = Column("last", c => c.Last, (c, v) => c with { Last = v }),
            ["best"] = Column("best", c => c.Best, (c, v) => c with { Best = v }),
            // As casas valem para o gap e o intervalo (docs/04 §1).
            ["gap"] = Column("gap", c => c.Gap, (c, v) => c with { Gap = v }, Formats(
                [(1, "Std.Cfg.Gap1"), (3, "Std.Cfg.Gap3")],
                () => S.GapDecimals, v => Update(s => s with { GapDecimals = v }))),
            ["int"] = Column("int", c => c.Interval, (c, v) => c with { Interval = v }),
        };
        // Não é coluna: a regra que põe a Melhor volta em treino e quali (L.18). Fica logo abaixo dela e fora da contagem
        // de colunas ativas do grupo.
        BestOutsideRace = new OptionEntry("bestOutsideRace", () => S.BestOutsideRace,
            v => Update(s => s with { BestOutsideRace = v }), line: "standings.bestOutsideRace");
        // O nome sempre aparece (docs/04 §1): a caixa fica marcada e apagada, com o formato no botão da linha (canvas, L.24).
        // Fora da contagem das colunas ligadas, como antes.
        NameEntry = new OptionEntry(StandingsColumn.Name, () => true, _ => { }, formats: NameChoices.Options,
            enabled: () => false, line: "standings.name");

        OrderEditor = new ColumnOrderEditor(StandingsColumn.DefaultOrder, () => S.ColumnOrder,
            order => Update(s => s with { ColumnOrder = order }), IsColumnVisible, "Std.Cfg.Order.", "Std.Cfg.Head.", firstNumber: 2);
        Info = new InfoEditor(() => S.Info, info => Update(s => s with { Info = info }));
        Help(Columns.Values.Append(BestOutsideRace).Append(NameEntry));
        Lines(Highlights);
        SetSections(
            ("classes", "Std.Cfg.TabClasses", () => ClassesSummary),
            ("columns", "Std.Cfg.TabColumns", () => ColumnsSummary),
            ("order", "Std.Cfg.GroupOrder", () => OrderSummary),
            ("info", "Std.Cfg.TabInfo", () => InfoSummary),
            ("highlights", "Std.Cfg.Highlights", () => HighlightsSummary));
        SetScenarios([]);
    }

    private StandingsSettings S => Settings.Profile.Standings;

    public ChoiceGroup<MulticlassMode> ModeChoices { get; }
    public ChoiceGroup<NameFmt> NameChoices { get; }

    /// <summary>Corrida de equipe: vale também para o Relative.</summary>
    public ChoiceGroup<TeamNameMode> TeamNameChoices { get; }
    public ChoiceGroup<RatingGrouping> GroupingChoices { get; }
    public ChoiceGroup<DensityMode> DensityChoices { get; }
    public IReadOnlyList<SwitchEntry> Highlights { get; }
    public IReadOnlyDictionary<string, OptionEntry> Columns { get; }

    public IEnumerable<OptionEntry> PositionColumns => PositionKeys.Select(k => Columns[k]);

    /// <summary>Número, Bandeira, Nome (sempre ligado, com o formato) e Carro, como no canvas.</summary>
    public IEnumerable<OptionEntry> DriverColumns =>
        DriverKeys.SelectMany(k => k == StandingsColumn.Car ? new[] { NameEntry, Columns[k] } : [Columns[k]]);

    /// <summary>A linha do Nome: sempre visível, só o formato muda (<see cref="StandingsSettings.Name"/>).</summary>
    public OptionEntry NameEntry { get; }

    /// <summary>A tabela do Standings não cabe na prévia em tamanho real: "Caber · N%" e "Tamanho real" (docs/03 §9).</summary>
    public override bool HasSizeChoice => true;
    public IEnumerable<OptionEntry> RatingColumns => RatingKeys.Select(k => Columns[k]);
    public IEnumerable<OptionEntry> RaceColumns => RaceKeys.Select(k => Columns[k]);
    /// <summary>As colunas de tempo, com a opção da Melhor volta em treino e quali logo abaixo dela.</summary>
    public IEnumerable<OptionEntry> TimeColumns =>
        TimeKeys.SelectMany(k => k == StandingsColumn.Best ? new[] { Columns[k], BestOutsideRace } : [Columns[k]]);

    /// <summary>"Mostrar a melhor volta em treino e quali" (<see cref="StandingsSettings.BestOutsideRace"/>).</summary>
    public OptionEntry BestOutsideRace { get; }

    public ColumnOrderEditor OrderEditor { get; }
    public InfoEditor Info { get; }

    protected override FrameworkElement CreatePreview()
    {
        var view = new StandingsView(Preview, () => Settings.Profile.Standings, () => Settings.Settings.Performance, Settings.BarOptions);
        // A prévia refaz as colunas no próximo quadro dela: a faixa do "?" acompanha (outra ordem, outra coluna ligada).
        if (view.DataContext is StandingsViewModel preview)
        {
            preview.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(StandingsViewModel.Layout))
                    PreviewPartsChanged();
            };
        }
        return view;
    }

    // ----- Comandos -----

    [RelayCommand]
    private void MyClassMore() => Update(s => s with { MyClassTop = Step(s.MyClassTop, +1, min: 0) });

    [RelayCommand]
    private void MyClassLess() => Update(s => s with { MyClassTop = Step(s.MyClassTop, -1, min: 0) });

    [RelayCommand]
    private void OtherClassesMore() => Update(s => s with { OtherClassesTop = Step(s.OtherClassesTop, +1, min: 0) });

    [RelayCommand]
    private void OtherClassesLess() => Update(s => s with { OtherClassesTop = Step(s.OtherClassesTop, -1, min: 0) });

    [RelayCommand]
    private void AroundMore() => Update(s => s with { Around = Math.Min(4, s.Around + 1) });

    [RelayCommand]
    private void AroundLess() => Update(s => s with { Around = Math.Max(0, s.Around - 1) });

    /// <summary>Atalhos grátis do bloco de rating: quais itens aparecem.</summary>
    [RelayCommand]
    private void RatingPreset(string preset) => Update(s => s with
    {
        Columns = preset switch
        {
            "ir" => s.Columns with { IRating = true, IRatingDelta = false, License = false },
            "lic" => s.Columns with { IRating = false, IRatingDelta = false, License = true },
            "gain" => s.Columns with { IRating = false, IRatingDelta = true, License = false },
            "irGain" => s.Columns with { IRating = true, IRatingDelta = true, License = false },
            _ => s.Columns with { IRating = true, IRatingDelta = true, License = true },
        },
        RatingGrouping = preset == "all" ? RatingGrouping.Combined : s.RatingGrouping,
    });

    [RelayCommand]
    private void ResetOrder() => OrderEditor.Reset();

    // ----- Atualização -----

    protected override void Refresh()
    {
        var loc = Loc.Instance;
        var s = S;
        ModeChoices.Sync();
        NameChoices.Sync();
        TeamNameChoices.Sync();
        GroupingChoices.Sync();
        DensityChoices.Sync();
        foreach (var h in Highlights)
        {
            h.Sync();
            h.Label = loc[$"Std.Cfg.{h.Key}"];
            h.Description = loc[$"Std.Cfg.{h.Key}.Desc"];
        }
        foreach (var (key, entry) in Columns)
        {
            entry.Sync();
            entry.Label = loc[$"Std.Cfg.Col.{key}"];
            entry.Description = loc[$"Std.Cfg.Col.{key}.Desc"];
            entry.Sample = loc[$"Std.Cfg.Col.{key}.Sample"];
        }
        BestOutsideRace.Sync();
        BestOutsideRace.Label = loc["Std.Cfg.BestOutsideRace"];
        BestOutsideRace.Description = loc["Std.Cfg.BestOutsideRace.Desc"];
        NameEntry.Sync();
        NameEntry.Label = loc["Std.Cfg.Col.name"];
        NameEntry.Description = loc["Std.Cfg.Col.name.Desc"];
        foreach (var g in _formatGroups)
            g();

        MyClassTop = TopText(s.MyClassTop, mine: true);
        OtherClassesTop = TopText(s.OtherClassesTop, mine: false);
        Around = s.Around == 0 ? loc["Std.Cfg.AroundNone"] : "± " + s.Around;
        IsCombined = s.RatingGrouping == RatingGrouping.Combined;

        // Os resumos do trilho (docs/03 §9): "Todas · sua classe Top 3 ± 1 · outras Top 1", "13 de 17 ligadas"…
        ClassesSummary = loc[s.Mode == MulticlassMode.AllClasses ? "Std.Cfg.Sum.All" : "Std.Cfg.Sum.Mine"] + " · " + MyClassTop
                         + (s.Around > 0 ? " ±" + s.Around : "");
        ColumnsSummary = loc.Format("Cfg.Sum.ColumnsOn", Columns.Values.Count(c => c.IsChecked), Columns.Count);
        HighlightsSummary = loc.Format("Settings.OnCount", Highlights.Count(h => h.IsOn), Highlights.Count);

        OrderEditor.Refresh();
        OrderSummary = loc[OrderEditor.IsCustom ? "Cfg.Sum.OrderCustom" : "Cfg.Sum.OrderDefault"];
        Info.Refresh();
        InfoSummary = loc.Format("Cfg.Sum.Info", Info.Top.Count, Info.Bottom.Count);
        PreviewCaption = loc["Std.Cfg.PreviewCaption"];
    }

    /// <summary>
    /// A coluna do "?" aberto na prévia, pela ordem e pelas larguras que o overlay usa agora (<see cref="StandingsLayout"/>).
    /// iRating, ±iR e Licença na pílula marcam a pílula; a opção da Melhor volta em treino e quali marca a Melhor.
    /// </summary>
    protected override (double Left, double Width)? PreviewSpan(string key)
    {
        if ((PreviewContent as FrameworkElement)?.DataContext is not StandingsViewModel { Layout: { } layout })
            return null;
        var cell = key switch
        {
            "ir" or "irGain" or "lic" when layout.Span(StandingsCell.RatingCombined) is not null => StandingsCell.RatingCombined,
            "bestOutsideRace" => StandingsColumn.Best,
            _ => key,
        };
        return layout.Span(cell) is { } span ? (span.LeftEm * OverlayBase, span.WidthEm * OverlayBase) : null;
    }

    /// <summary>A base dos overlays: 1 em = 13 px a 100 % (docs/02).</summary>
    private const double OverlayBase = 13;



    // ----- Ajudantes -----

    private readonly List<Action> _formatGroups = new();

    private OptionEntry Column(string key, Func<StandingsColumns, bool> get, Func<StandingsColumns, bool, StandingsColumns> set,
        IReadOnlyList<ChoiceOption>? formats = null) =>
        new(key, () => get(S.Columns), v => Update(s => s with { Columns = set(s.Columns, v) }), formats: formats,
            line: LineKeys.Of("standings.columns", get, set));

    private IReadOnlyList<ChoiceOption> Formats<T>(IEnumerable<(T, string)> options, Func<T> get, Action<T> set) where T : notnull
    {
        var group = new ChoiceGroup<T>(options, get, set,
            k => k.StartsWith("Std.", StringComparison.Ordinal) ? Loc.Instance[k] : k);
        _formatGroups.Add(group.Sync);
        return group.Options;
    }

    private void Update(Func<StandingsSettings, StandingsSettings> change) =>
        Settings.UpdateProfile(p => p with { Standings = change(p.Standings) });

    private static string Tr(string key) => Loc.Instance[key];

    private static int Step(int value, int delta, int min)
    {
        if (delta > 0)
            return value >= MaxTop ? int.MaxValue : value + 1;
        return value == int.MaxValue ? MaxTop : Math.Max(min, value - 1);
    }

    private static string TopText(int top, bool mine)
    {
        var loc = Loc.Instance;
        return top switch
        {
            0 => loc[mine ? "Std.Cfg.OnlyAround" : "Std.Cfg.HideClass"],
            int.MaxValue => loc["Std.Cfg.All"],
            _ => loc.Format("Std.Cfg.TopN", top),
        };
    }

    private bool IsColumnVisible(string key) => IsColumnListed(S, key);

    /// <summary>
    /// Se a coluna entra na lista "Ordem das colunas". A Melhor entra também quando só a opção "Mostrar a melhor volta em
    /// treino e quali" está ligada (L.19, achado da revisão da L.18): ela aparece sozinha nessas sessões, e a pessoa
    /// precisa achá-la na lista para mudar a posição dela.
    /// </summary>
    public static bool IsColumnListed(StandingsSettings settings, string key)
    {
        var c = settings.Columns;
        return key switch
        {
            StandingsColumn.Status => c.Status,
            StandingsColumn.Overall => c.Overall,
            StandingsColumn.Number => c.Number,
            StandingsColumn.Flag => c.Flag,
            StandingsColumn.Name => true,
            StandingsColumn.Car => c.Car,
            StandingsColumn.Rating => c.IRating || c.IRatingDelta || c.License,
            StandingsColumn.Gained => c.Gained,
            StandingsColumn.Pit => c.Pit,
            StandingsColumn.Tire => c.Tire,
            StandingsColumn.Stint => c.Stint,
            StandingsColumn.Last => c.Last,
            StandingsColumn.Best => c.Best || settings.BestOutsideRace,
            StandingsColumn.Gap => c.Gap,
            StandingsColumn.Interval => c.Interval,
            _ => false, // tendência de ritmo: ainda não existe
        };
    }
}
