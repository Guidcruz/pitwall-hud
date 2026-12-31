using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.App.Services;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Map;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Mapa da pista (docs/04 §8, canvas Config-Mapa): seções Visão, Carros e marcas, Quando aparece e
/// Aparência. Tudo grátis. Só aparecem as opções da visão escolhida (docs/03 §9): em Próximas curvas, o Alcance, a Forma e
/// o Carro ao lado na borda; na Pista inteira, a Rotação (salva para a pista aberta agora; sem sessão, a geral), o
/// Destacar você e o "Perto de mim". As da outra visão ficam guardadas, e a seção Visão diz quais.
/// </summary>
public sealed class MapConfigViewModel : GenericConfigViewModel
{
    private readonly Func<RaceSnapshot?> _live;

    /// <param name="live">O que o jogo (ou o replay) mostra agora: a pista da rotação própria.</param>
    public MapConfigViewModel(SettingsService settings, OverlayManager overlays, Action back, Func<RaceSnapshot?> live)
        : base(OverlayIds.Map, "Map.Cfg.", settings, overlays, back, SampleRace.Map(SampleRace.MapScenarios[0]))
    {
        _live = live;
        var highlightMe = new OptionEntry("me", () => S.Items.HighlightMe,
            v => Update(s => s with { Items = s.Items with { HighlightMe = v } }), line: "map.items.highlightMe");
        OptionEntry[] items =
        [
            highlightMe,
            Item("classColors", i => i.ClassColors, (i, v) => i with { ClassColors = v }),
            Item("numbers", i => i.Numbers, (i, v) => i with { Numbers = v }),
            Item("pit", i => i.PitLane, (i, v) => i with { PitLane = v }),
            Item("sf", i => i.FinishLine, (i, v) => i with { FinishLine = v }),
            Item("sectors", i => i.Sectors, (i, v) => i with { Sectors = v }),
        ];

        // Visão: os dois cartões, depois só as opções da escolhida e a nota das guardadas.
        var nextTurnsRows = new object[]
        {
            PillRow.Of("Map.Cfg.Ahead", "Map.Cfg.Ahead.Desc", TrackMapSettings.AheadChoices.Select(m => (m, $"{m} m")),
                () => S.AheadOrDefault, v => Update(s => s with { AheadMeters = v }), line: "map.aheadMeters"),
            PillRow.Of("Map.Cfg.Shape", "Map.Cfg.Shape.Desc",
                [(MapShape.Round, "Map.Cfg.Round"), (MapShape.Rectangle, "Map.Cfg.Rectangle")],
                () => S.Shape, v => Update(s => s with { Shape = v }), line: "map.shape"),
            new SwitchEntry("sideBorder", () => S.SideBorder, v => Update(s => s with { SideBorder = v }), line: "map.sideBorder"),
        };
        var wholeTrackRows = new object[]
        {
            PillRow.Of("Map.Cfg.Rotation", "Map.Cfg.Rotation.Desc", [(0, "0°"), (90, "90°"), (180, "180°"), (270, "270°")],
                () => S.RotationFor(TrackKey), v => Update(s => s.WithRotation(TrackKey, v)),
                describe: () => (TrackName is { } track
                        ? Loc.Instance.Format("Map.Cfg.Rotation.Track", track)
                        : Loc.Instance["Map.Cfg.Rotation.Desc"])
                    // A linha conta também a rotação que a tela não mostra: com o "alterada", a frase diz por quê.
                    + RotationOutside(S, TrackKey).Sentences(),
                line: "map.rotation"),
        };
        // "Mostrar": em próximas curvas o "Perto de mim" não vale (o trecho já é o filtro) e conta como "Todos"; a linha
        // conta sem ele ("!Near", o "Perto de mim" está nas guardadas da Visão). Na Pista inteira, a linha conta inteira.
        var filterNextTurns = PillRow.Of("Map.Cfg.Filter", "Map.Cfg.Filter.NextTurns",
            [(MapFilter.All, "Map.Cfg.All"), (MapFilter.MyClass, "Map.Cfg.MyClass")],
            () => S.Filter == MapFilter.Near ? MapFilter.All : S.Filter, v => Update(s => s with { Filter = v }),
            line: "map.filter!Near");
        var filterWholeTrack = PillRow.Of("Map.Cfg.Filter", "Map.Cfg.Filter.Desc",
            [(MapFilter.All, "Map.Cfg.All"), (MapFilter.MyClass, "Map.Cfg.MyClass"), (MapFilter.Near, "Map.Cfg.Near")],
            () => S.Filter, v => Update(s => s with { Filter = v }), line: "map.filter");

        SetGroups(
        [
            new ConfigGroup("view", "Map.Cfg.View",
            [
                new MapViewCards(() => S.View, v => Update(s => s with { View = v }), () => Changes["map.view"]),
                new HeadingRow(() => Loc.Instance.Format("Map.Cfg.ViewOptions",
                    Loc.Instance[NextTurns ? "Map.Cfg.NextTurns" : "Map.Cfg.WholeTrack"])),
                .. nextTurnsRows,
                .. wholeTrackRows,
                new NoteRow(() => StoredText(S, S.RotationFor(TrackKey), Changes, TrackKey)),
            ], ViewSummary, visible: row => nextTurnsRows.Contains(row) ? NextTurns : !wholeTrackRows.Contains(row) || !NextTurns),
            new ConfigGroup("cars", "Map.Cfg.CarsMarks",
            [
                .. items,
                filterNextTurns,
                filterWholeTrack,
                PillRow.Of("Map.Cfg.Dots", null,
                    [(MapDotSize.Small, "Map.Cfg.DotSmall"), (MapDotSize.Medium, "Map.Cfg.DotMedium"), (MapDotSize.Large, "Map.Cfg.DotLarge")],
                    () => S.Dots, v => Update(s => s with { Dots = v }), line: "map.dots"),
            ], () => CarsSummary(items.Where(i => !NextTurns || i != highlightMe)),
                // Em próximas curvas você é sempre a seta: o Destacar você fica guardado.
                visible: row => row == highlightMe ? !NextTurns
                    : row == filterNextTurns ? NextTurns
                    : row != filterWholeTrack || !NextTurns),
            new ConfigGroup(OptionSections.Look, "Std.Cfg.TabLook",
            [
                PillRow.Of("Map.Cfg.Background", "Map.Cfg.Background.Desc",
                    [(true, "Map.Cfg.WithBackground"), (false, "Map.Cfg.NoBackground")],
                    () => S.Background, v => Update(s => s with { Background = v }), line: "map.background"),
                PillRow.Of("Map.Cfg.Size", null,
                    [(MapSize.Small, "Rad.Cfg.Small"), (MapSize.Medium, "Rad.Cfg.Medium"), (MapSize.Large, "Rad.Cfg.Large")],
                    () => S.Size, v => Update(s => s with { Size = v }), line: "map.size"),
                new InfoRow("Map.Cfg.Line", () => Loc.Instance["Map.Cfg.Line.Value"]),
            ]),
        ]);
        SetScenarios(SampleRace.MapScenarios, SampleRace.Map);
    }

    private TrackMapSettings S => Settings.Profile.Map;

    /// <summary>A visão escolhida é próximas curvas (o padrão).</summary>
    private bool NextTurns => S.View == MapView.NextTurns;

    /// <summary>Pista aberta agora no jogo (chave do traçado); nula sem sessão.</summary>
    private string? TrackKey => _live() is { } snap && !string.IsNullOrEmpty(snap.Session.TrackName)
        ? TrackMap.KeyFor(snap.Session)
        : null;

    private string? TrackName => _live() is { } snap && !string.IsNullOrEmpty(snap.Session.TrackName)
        ? TrackNames.Display(snap.Session)
        : null;

    /// <summary>"Próximas curvas · 400 m" ou "Pista inteira · 0°".</summary>
    private string ViewSummary()
    {
        var loc = Loc.Instance;
        return NextTurns
            ? loc["Map.Cfg.NextTurns"] + $" · {S.AheadOrDefault} m"
            : loc["Map.Cfg.WholeTrack"] + $" · {S.RotationFor(TrackKey)}°";
    }

    /// <summary>"3 de 5 itens": só os itens que valem na visão escolhida.</summary>
    private static string CarsSummary(IEnumerable<OptionEntry> items)
    {
        var list = items.ToList();
        return Loc.Instance.Format("Map.Cfg.Sum.Items", list.Count(i => i.IsChecked), list.Count);
    }

    /// <summary>
    /// As opções da outra visão, guardadas (docs/03 §9): em Próximas curvas, "**Guardadas para a Pista inteira:** Rotação
    /// (0°), Destacar você (ligado) e Mostrar › Perto de mim. Voltam quando você trocar de visão." (o "Perto de mim" só
    /// quando está escolhido); na Pista inteira, o Alcance, a Forma e o Carro ao lado na borda.
    /// </summary>
    /// <param name="rotation">A rotação que vale agora (a da pista aberta, ou a geral).</param>
    /// <param name="changes">
    /// As linhas alteradas (L.24): cada guardada diferente do padrão leva o "alterada" no acento ("Rotação (90°,
    /// alterada)"), para a soma dos "alterada" da Visão bater com o "N alteradas" dela. Nulo, sem marcas.
    /// </param>
    /// <param name="track">A pista aberta agora (nula sem sessão): a linha da rotação conta também a rotação que a tela não
    /// mostra, e a nota diz qual (<see cref="RotationOutside"/>), para o valor com a marca não parecer o padrão.</param>
    public static string StoredText(TrackMapSettings s, int rotation, ChangeSet? changes = null, string? track = null)
    {
        var loc = Loc.Instance;
        bool Changed(string line) => changes?[line] == true;
        string Mark() => PitWall.UI.Controls.Emphasis.Accent(loc[PitWall.UI.Controls.ChangedMark.TextKey]);
        string Item(string labelKey, string value, string line) => Changed(line)
            ? loc.Format("Map.Stored.ItemChanged", loc[labelKey], value, Mark())
            : loc.Format("Map.Stored.Item", loc[labelKey], value);
        string OnOff(bool on) => loc[on ? "Cfg.OnLower" : "Cfg.OffLower"];
        List<string> stored;
        string template;
        if (s.View == MapView.NextTurns)
        {
            template = "Map.Stored.WholeTrack";
            stored =
            [
                Item("Map.Cfg.Rotation", rotation + "°" + RotationOutside(s, track).Fragments(), "map.rotation"),
                Item("Map.Cfg.Item.me", OnOff(s.Items.HighlightMe), "map.items.highlightMe"),
            ];
            if (s.Filter == MapFilter.Near)
            {
                stored.Add(Changed("map.filter@Near")
                    ? loc.Format("Map.Stored.FilterChanged", loc["Map.Cfg.Filter"], loc["Map.Cfg.Near"], Mark())
                    : loc.Format("Map.Stored.Filter", loc["Map.Cfg.Filter"], loc["Map.Cfg.Near"]));
            }
        }
        else
        {
            template = "Map.Stored.NextTurns";
            stored =
            [
                Item("Map.Cfg.Ahead", $"{s.AheadOrDefault} m", "map.aheadMeters"),
                Item("Map.Cfg.Shape", loc["Map.Cfg." + s.Shape], "map.shape"),
                Item("Map.Cfg.sideBorder", OnOff(s.SideBorder), "map.sideBorder"),
            ];
        }
        return loc.Format(template, JoinList(stored));
    }

    /// <summary>
    /// A rotação que a linha conta e a tela não mostra (a linha conta <c>map.rotation</c> e <c>map.rotationByTrack</c>; a tela
    /// mostra a da pista aberta, ou a geral). Três motivos, que podem vir juntos: outra pista tem rotação própria guardada;
    /// a pista aberta tem a própria e a geral é outra (diferente de 0 e da própria: com as duas em 90°, dizer "a geral é 90°"
    /// ao lado do 90° não explicaria nada); ou só a pista aberta tem a própria, em 0, e nada mais explicaria o "alterada" ao
    /// lado do 0°. Sem rotação própria na pista aberta nem em outra, nenhum.
    /// </summary>
    public static RotationContext RotationOutside(TrackMapSettings s, string? track)
    {
        var ownValue = 0;
        var own = track is not null && s.RotationByTrack.TryGetValue(track, out ownValue);
        var others = s.RotationByTrack.Keys.Any(k => k != track);
        int? general = own && s.Rotation != 0 && s.Rotation != ownValue ? s.Rotation : null;
        return new RotationContext(others, general, own && !others && general is null && ownValue == 0);
    }

    /// <summary>"a, b e c" no idioma do app.</summary>
    public static string JoinList(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => Loc.Instance.Format("Common.ListAnd", string.Join(", ", items.Take(items.Count - 1)), items[^1]),
    };

    // A prévia é de outra pista (a de exemplo): mostra a rotação que está sendo escolhida.
    protected override FrameworkElement CreatePreview() => new TrackMapView(Preview,
        () => Settings.Profile.Map with { Rotation = Settings.Profile.Map.RotationFor(TrackKey), RotationByTrack = new() });

    private OptionEntry Item(string key, Func<MapItems, bool> get, Func<MapItems, bool, MapItems> set) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }),
            line: LineKeys.Of("map.items", get, set));

    private void Update(Func<TrackMapSettings, TrackMapSettings> change) =>
        Settings.UpdateProfile(p => p with { Map = change(p.Map) });
}

/// <summary>Um dos dois cartões da Visão (rádio com o desenho e a frase; canvas Config-Mapa).</summary>
public sealed partial class MapViewCard(MapView value, Action<MapView> select) : ObservableObject
{
    private bool _syncing;

    public MapView Value { get; } = value;
    public bool IsNextTurns => Value == MapView.NextTurns;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isSelected;

    /// <summary>O "alterada" da Visão, no cartão escolhido (a visão está diferente do padrão do pacote).</summary>
    [ObservableProperty] private bool _isChanged;

    internal void Sync(MapView current, bool changed)
    {
        _syncing = true;
        Label = Loc.Instance["Map.Cfg." + Value];
        Description = Loc.Instance[$"Map.Cfg.{Value}.Desc"];
        IsSelected = current == Value;
        IsChanged = IsSelected && changed;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            select(Value);
    }
}

/// <summary>Os cartões Próximas curvas · Pista inteira, lado a lado, no topo da seção Visão.</summary>
public sealed class MapViewCards : IRefreshRow
{
    private readonly Func<MapView> _get;
    private readonly Func<bool> _changed;

    /// <param name="changed">A visão está diferente do padrão (o "alterada" vai no cartão escolhido).</param>
    public MapViewCards(Func<MapView> get, Action<MapView> set, Func<bool> changed)
    {
        _get = get;
        _changed = changed;
        Cards = [new MapViewCard(MapView.NextTurns, set), new MapViewCard(MapView.WholeTrack, set)];
    }

    public IReadOnlyList<MapViewCard> Cards { get; }

    public void Refresh()
    {
        foreach (var card in Cards)
            card.Sync(_get(), _changed());
    }
}

/// <summary>
/// Por que a linha da rotação está alterada sem a tela mostrar (<see cref="MapConfigViewModel.RotationOutside"/>): outra pista
/// tem rotação própria; a geral é outra (<see cref="General"/>, com a pista aberta tendo a própria); ou só a pista aberta tem
/// a própria, em 0°.
/// </summary>
public readonly record struct RotationContext(bool OtherTracks, int? General, bool OwnOnly)
{
    /// <summary>Os trechos depois do valor, na nota das guardadas: ", outras pistas com rotação própria, a geral é 90°".</summary>
    public string Fragments()
    {
        var loc = Loc.Instance;
        var parts = new List<string>();
        if (OtherTracks)
            parts.Add(loc["Map.Stored.RotationOthers"]);
        if (General is { } general)
            parts.Add(loc.Format("Map.Stored.RotationGeneral", general));
        if (OwnOnly)
            parts.Add(loc["Map.Stored.RotationOwn"]);
        return parts.Count == 0 ? "" : ", " + string.Join(", ", parts);
    }

    /// <summary>As frases no fim da descrição da Rotação: " Outras pistas têm rotação própria guardada. A geral é 90°.".</summary>
    public string Sentences()
    {
        var loc = Loc.Instance;
        var text = "";
        if (OtherTracks)
            text += " " + loc["Map.Cfg.Rotation.Others"];
        if (General is { } general)
            text += " " + loc.Format("Map.Cfg.Rotation.General", general);
        if (OwnOnly)
            text += " " + loc["Map.Cfg.Rotation.Own"];
        return text;
    }
}
