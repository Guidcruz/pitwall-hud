using System.Collections.ObjectModel;
using System.Globalization;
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
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Standings;

/// <summary>
/// Standings (docs/04 §1): informações no topo e no rodapé, cabeçalho de colunas, grupos por classe, Top N e ±N ao
/// seu redor, todas as colunas e formatos. Atualiza na taxa configurada (padrão 10 Hz) só quando há snapshot novo e
/// reaproveita as linhas. Ritmo e projeção após o pit entram com os cálculos 2.6/2.7.
/// </summary>
public sealed partial class StandingsViewModel : ObservableObject
{
    private static readonly SolidColorBrush Text = StandingsCells.Brush(0xE8EAEE);
    private static readonly SolidColorBrush Muted = StandingsCells.Brush(0x9AA1AD);
    private static readonly SolidColorBrush Secondary = StandingsCells.Brush(0xC9CED6);
    private static readonly SolidColorBrush WetTire = StandingsCells.Brush(0x4DA3FF);
    private static readonly SolidColorBrush OffTrackBg = StandingsCells.Brush(0xF5A524);
    private static readonly SolidColorBrush OffTrackFg = StandingsCells.Brush(0x1A1204);
    private static readonly SolidColorBrush TowedBg = StandingsCells.Brush(0x5A6170);
    private static readonly SolidColorBrush DisconnectedBg = StandingsCells.Brush(0x2C323D);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<StandingsSettings> _settings;
    private readonly Func<PerformanceSettings> _performance;
    private readonly Func<InfoBarOptions> _barOptions;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<uint, (Brush Bg, Brush Fg)> _classBrushes = new();
    private readonly Dictionary<(Color, byte), Brush> _accentBrushes = new();
    private StandingsSettings? _layoutSettings;
    private bool _layoutHasCountry;
    private bool _layoutTeamRace;
    private readonly TableSessionRulesCache _rules = new();
    private TableSessionRules _layoutRules = TableSessionRules.All;
    private long _lastSequence = -1;
    private int _tick;
    private bool _refreshGaps = true;

    // Reaproveitados a cada atualização (L.8): antes, uma lista de tuplas com duas closures por linha e as chaves
    // ("car-7") montadas de novo a cada vez.
    private readonly List<Wanted> _wanted = new();
    private readonly List<string> _wantedKeys = new();
    private readonly HashSet<string> _keyScratch = new();
    private readonly Dictionary<int, string> _carKeys = new();
    private readonly Dictionary<int, string> _classKeys = new();
    private readonly Dictionary<(int, int), string> _separatorKeys = new();
    private readonly Func<string, StandingsItem> _createItem;

    /// <summary>Muda quando o idioma muda: os textos guardados nas linhas são refeitos.</summary>
    private int _textGeneration;

    private enum WantedKind { Header, Separator, Row }

    /// <summary>Um item pedido para a lista: faixa da classe, "· · ·" ou linha de piloto.</summary>
    private readonly record struct Wanted(string Key, WantedKind Kind, ClassStandings Class, int Hidden, StandingsRow? Row);

    [ObservableProperty] private StandingsLayout? _layout;
    [ObservableProperty] private bool _hasTop;
    [ObservableProperty] private bool _hasBottom;

    /// <param name="barOptions">Unidade de velocidade e referência da seta do vento, para o item Vento das barras.</param>
    public StandingsViewModel(ITelemetrySource telemetry, Func<StandingsSettings> settings, Func<PerformanceSettings> performance,
        Func<InfoBarOptions> barOptions)
    {
        _telemetry = telemetry;
        _settings = settings;
        _performance = performance;
        _barOptions = barOptions;
        _timer = new DispatcherTimer(DispatcherPriority.Render);
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Standings, refresh);
        _createItem = CreateItem;
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            _lastSequence = -1;
            _textGeneration++;
        };
    }

    public ObservableCollection<StandingsItem> Items { get; } = new();
    public ObservableCollection<InfoEntry> TopInfo { get; } = new();
    public ObservableCollection<InfoEntry> BottomInfo { get; } = new();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Interval = Interval();
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Standings, Refresh);
        }
        else
        {
            _timer.Stop();
        }
    }

    /// <summary>Taxa da tabela: a própria ou a padrão de Configurações › Desempenho.</summary>
    private TimeSpan Interval() =>
        TimeSpan.FromSeconds(1.0 / Math.Clamp(_performance().TableHz(_settings().RefreshHz), 1, 30));

    private void Refresh()
    {
        var interval = Interval();
        if (_timer.Interval != interval)
            _timer.Interval = interval;
        var connector = _telemetry.Current;
        var snap = connector.Latest;
        var settings = _settings();
        // O jogo pode saber o país e o piloto não ter escolhido: sem ninguém com país, a coluna some.
        var hasCountry = (connector.Capabilities & ConnectorCapabilities.CountryCode) != 0
                         && snap?.Session.Drivers.Any(d => d.CountryCode is not null) == true;
        var teamRace = snap?.Session.IsTeamRace == true;
        // Tipo de sessão e "alguém tem rating": refeitos só quando a sessão muda.
        var rules = _rules.Update(snap?.Session);
        if (!ReferenceEquals(settings, _layoutSettings) || hasCountry != _layoutHasCountry || teamRace != _layoutTeamRace
            || rules != _layoutRules)
        {
            Layout = StandingsLayout.Build(settings, hasCountry, trendAvailable: false, teamRace, rules);
            _layoutSettings = settings;
            _layoutHasCountry = hasCountry;
            _layoutTeamRace = teamRace;
            _layoutRules = rules;
            _lastSequence = -1;
        }
        if (snap is null || snap.Sequence == _lastSequence)
            return;
        _lastSequence = snap.Sequence;
        // Gap e intervalo com 3 casas mudam a cada quadro, e cada texto novo custa um relayout do WPF (~14 KB): com
        // 32 carros eram ~9 MB/s de alocação. Eles passam a mudar ~2 vezes por segundo; o resto da linha segue a taxa.
        _tick++;
        _refreshGaps = _tick % Math.Max(1, (int)Math.Round(_performance().TableHz(settings.RefreshHz) / 2.0)) == 0;

        var culture = Loc.Instance.Culture;
        var standings = StandingsBuilder.Build(snap, _telemetry.Tracking);
        var playerRow = PlayerRow(standings, snap.PlayerCarIdx);
        (HasTop, HasBottom) = InfoBar.Update(TopInfo, BottomInfo, settings.Info, snap, standings, playerRow,
            _telemetry.TrackTempTrend, _barOptions(), culture);
        UpdateRows(snap, standings, settings, culture);
    }

    // ---- Linhas ----

    private static StandingsRow? PlayerRow(Core.Calc.Standings standings, int playerCarIdx)
    {
        foreach (var cls in standings.Classes)
        {
            foreach (var row in cls.Rows)
            {
                if (row.Car.CarIdx == playerCarIdx)
                    return row;
            }
        }
        return null;
    }

    private void UpdateRows(RaceSnapshot snap, Core.Calc.Standings standings, StandingsSettings s, CultureInfo culture)
    {
        var playerClassId = snap.PlayerCar?.Driver.Class.Id;
        var multiclass = standings.Classes.Count > 1;
        _wanted.Clear();

        foreach (var cls in standings.Classes)
        {
            var isMine = cls.Class.Id == playerClassId || (playerClassId is null && !multiclass);
            if (s.Mode == MulticlassMode.MyClassOnly && multiclass && !isMine)
                continue;
            var top = multiclass ? s.TopFor(cls.Class.Id, isMine) : Math.Max(s.MyClassTop, 0);
            var filtered = StandingsFilter.Select(cls, top, isMine ? s.Around : 0, snap.PlayerCarIdx);
            if (filtered.Rows.Count == 0)
                continue;

            if (multiclass)
                _wanted.Add(new Wanted(ClassKey(cls.Class.Id), WantedKind.Header, cls, filtered.HiddenCount, null));

            var separators = 0;
            foreach (var visible in filtered.Rows)
            {
                if (visible.IsSeparator)
                {
                    _wanted.Add(new Wanted(SeparatorKey(cls.Class.Id, separators++), WantedKind.Separator, cls, 0, null));
                    continue;
                }
                var row = visible.Row!;
                _wanted.Add(new Wanted(CarKey(row.Car.CarIdx), WantedKind.Row, cls, 0, row));
            }
        }

        // Linhas que trocaram de posição são movidas, não recriadas (CollectionSync): limpar a lista fazia o WPF
        // reconstruir todas as células a cada ultrapassagem.
        _wantedKeys.Clear();
        foreach (var w in _wanted)
            _wantedKeys.Add(w.Key);
        Common.CollectionSync.Apply(Items, _wantedKeys, static i => i.Key, _createItem, _keyScratch);
        for (var i = 0; i < _wanted.Count; i++)
        {
            var w = _wanted[i];
            switch (w.Kind)
            {
                case WantedKind.Header:
                    UpdateHeader((ClassHeaderItem)Items[i], w.Class, w.Hidden, culture);
                    break;
                case WantedKind.Row:
                    UpdateRow((RowItem)Items[i], w.Row!, snap, s, culture);
                    break;
            }
        }
    }

    /// <summary>Cria o item de uma chave nova (chamado pelo CollectionSync, com a lista pedida já montada).</summary>
    private StandingsItem CreateItem(string key) => _wanted[_wantedKeys.IndexOf(key)].Kind switch
    {
        WantedKind.Header => new ClassHeaderItem(key),
        WantedKind.Separator => new SeparatorItem(key),
        _ => new RowItem(key),
    };

    private string CarKey(int carIdx)
    {
        if (!_carKeys.TryGetValue(carIdx, out var key))
            _carKeys[carIdx] = key = $"car-{carIdx}";
        return key;
    }

    private string ClassKey(int classId)
    {
        if (!_classKeys.TryGetValue(classId, out var key))
            _classKeys[classId] = key = $"class-{classId}";
        return key;
    }

    private string SeparatorKey(int classId, int index)
    {
        if (!_separatorKeys.TryGetValue((classId, index), out var key))
            _separatorKeys[(classId, index)] = key = $"sep-{classId}-{index}";
        return key;
    }

    private void UpdateHeader(ClassHeaderItem item, ClassStandings cls, int hidden, CultureInfo culture)
    {
        var (bg, fg) = ClassBrushes(cls.Class);
        item.Name = cls.Class.ShortName;
        item.Background = bg;
        item.Foreground = fg;
        item.Summary = item.SummaryText.Get((cls.Rows.Count, cls.Sof, hidden), _textGeneration, culture, static (raw, c) =>
        {
            var parts = new List<string> { Loc.Instance.Format("Std.ClassCars", raw.Cars) };
            if (raw.Sof > 0)
                parts.Add("SOF " + RaceFormat.Thousands(raw.Sof, c));
            if (raw.Hidden > 0)
                parts.Add(Loc.Instance.Format("Std.ClassHidden", raw.Hidden));
            return string.Join(" · ", parts);
        });
    }

    private void UpdateRow(RowItem item, StandingsRow r, RaceSnapshot snap, StandingsSettings s, CultureInfo culture)
    {
        var c = r.Car;
        var d = c.Driver;
        var t = r.Tracking;
        var me = c.CarIdx == snap.PlayerCarIdx && s.HighlightMe;
        var inPit = t?.InPitLane ?? c.OnPitRoad;

        item.Layout = Layout;
        item.HighlightForeground = me ? Resource("AccHi") : Text;
        item.RowBackground = me ? AccentBrush(0x33) : Brushes.Transparent;
        item.RowBorder = me ? AccentBrush(0x8C) : Brushes.Transparent;

        var gen = _textGeneration;
        item.ClassPosition = item.ClassPositionText.Get(c.ClassPosition, gen, culture, static (p, cu) => p > 0 ? p.ToString(cu) : "—");
        item.Overall = item.OverallText.Get(c.Position, gen, culture, static (p, cu) => p > 0 ? p.ToString(cu) : "—");
        SetStatus(item, inPit ? CarStatus.None : t?.Status ?? CarStatus.None);

        var (bg, fg) = ClassBrushes(d.Class);
        item.Number = d.Number;
        item.NumberBackground = bg;
        item.NumberForeground = fg;
        item.Country = d.CountryCode ?? "";
        // Imagens embutidas (Assets): sem bandeira, o código; sem logo, as iniciais no quadrado tracejado.
        var flag = s.Flag == FlagFormat.Flag ? OverlayAssets.Flag(d.CountryCode) : null;
        item.Flag = flag;
        item.FlagVisibility = flag is null ? Visibility.Collapsed : Visibility.Visible;
        item.CountryVisibility = flag is null ? Visibility.Visible : Visibility.Collapsed;
        var logo = s.Car is CarFormat.Logo or CarFormat.LogoModel ? OverlayAssets.CarLogo(d.CarName) : null;
        item.CarLogo = logo;
        item.CarLogoVisibility = logo is null ? Visibility.Collapsed : Visibility.Visible;
        item.CarMonogramVisibility = logo is null ? Visibility.Visible : Visibility.Collapsed;
        var teamRace = snap.Session.IsTeamRace;
        item.Name = item.NameText.Get((d.Name, d.TeamName, teamRace, s.Name, s.TeamName), gen, d,
            static (raw, dr) => StandingsFormat.Driver(dr, raw.TeamRace, raw.Format, raw.Mode));
        item.CarText = item.CarTextCache.Get((d.CarName, d.CarNameShort, s.Car), gen, d,
            static (raw, dr) => StandingsFormat.CarText(dr, raw.Format));
        item.CarMonogram = item.MonogramText.Get((d.CarName, d.CarNameShort), gen, d, static (_, dr) => StandingsFormat.CarMonogram(dr));

        RatingCells.Fill(item, d, r.IRatingDelta, s, culture, gen);

        item.Gained = item.GainedText.Get(t?.PositionsGained, gen, 0,
            static (gained, _) => gained switch { > 0 and var g => $"▲{g}", < 0 and var g => $"▼{-g}", _ => "—" });
        item.GainedForeground = t?.PositionsGained switch { > 0 => Resource("RaceGain"), < 0 => Resource("RaceLoss"), _ => Muted };

        item.Pit = item.PitText.Get((inPit, t?.PitStops), gen, culture,
            static (raw, cu) => raw.InPit ? Loc.Instance["Std.InPit"] : raw.Stops is { } stops ? stops.ToString(cu) : "—");
        item.PitBackground = inPit ? Resource("Acc") : Brushes.Transparent;
        item.PitForeground = inPit ? Resource("AccOn") : Muted;

        // Carro que ainda não saiu do box nesta sessão: "—" no stint e no pneu (docs/05 §5.9, RaceTracker.IsOutOfPits).
        var leftPits = t?.HasLeftPits ?? true;
        var wet = c.TireCompound is > 0; // composto 0 = seco; outros = chuva (verificar com DriverTires do jogo)
        item.TireLetter = c.TireCompound is null ? "" : Loc.Instance[wet ? "Tire.WetLetter" : "Tire.DryLetter"];
        item.TireName = c.TireCompound is null ? "" : Loc.Instance[wet ? "Tire.Wet" : "Tire.Dry"];
        item.TireColor = wet ? WetTire : Text;
        item.TireIconVisibility = leftPits ? Visibility.Visible : Visibility.Collapsed;
        item.TireDashVisibility = leftPits ? Visibility.Collapsed : Visibility.Visible;
        var age = inPit ? 0 : t?.TireAgeLaps ?? 0;
        item.TireAge = leftPits ? item.TireAgeText.Get(age, gen, 0, static (a, _) => Loc.Instance.Format("Unit.LapsShort", a)) : "—";
        item.TireAgeForeground = leftPits && TireAge.IsOld(age) ? Resource("Acc") : Muted;

        // O texto só é refeito quando o que ele mostra muda: com o tempo, a cada segundo inteiro; só com voltas
        // (o padrão), a cada volta (StandingsFormat.StintSecondsKey).
        var stint = t is { } ts && leftPits
            ? (true, inPit ? 0 : ts.StintLaps, StandingsFormat.StintSecondsKey(inPit ? 0 : ts.StintSec, s.Stint), s.Stint)
            : (false, 0, 0.0, s.Stint);
        item.Stint = item.StintText.Get(stint, gen, 0,
            static (raw, _) => raw.Known ? StintText(raw.Laps, raw.Seconds, raw.Format) : "—");
        item.StintForeground = inPit ? Muted : Secondary;

        item.LastLap = item.LastLapText.Get(c.LastLapSec, gen, culture, static (v, cu) => RaceFormat.LapTime(v, cu));
        item.BestLap = item.BestLapText.Get(c.BestLapSec, gen, culture, static (v, cu) => RaceFormat.LapTime(v, cu));
        item.BestLapForeground = r.IsClassFastestLap && s.HighlightFastestLap ? Resource("RaceFastestLap") : Text;
        if (_refreshGaps || item.Gap.Length == 0 || r.Gap.IsLeader != item.IsLeader)
        {
            // 1 casa no padrão (+13,3), 3 casas como opção (+13,312), para o gap e o intervalo.
            var decimals = RaceFormat.TableGapDecimals(s.GapDecimals);
            item.IsLeader = r.Gap.IsLeader;
            item.Gap = r.Gap.IsLeader ? Loc.Instance["Std.Leader"]
                : r.Gap.LapsBehind > 0 ? Loc.Instance.Format("Std.LapsDown", r.Gap.LapsBehind)
                : RaceFormat.Gap(r.Gap.GapSec, decimals, culture);
            item.Interval = r.Gap.IsLeader ? "—"
                : r.Gap.IntervalLaps > 0 ? Loc.Instance.Format("Std.LapsDown", r.Gap.IntervalLaps)
                : RaceFormat.Gap(r.Gap.IntervalSec, decimals, culture);
        }
    }

    private static string StintText(int laps, double seconds, StintFormat format)
    {
        var lapsText = Loc.Instance.Format("Unit.LapsShort", laps);
        var time = RaceFormat.Duration(seconds);
        return format switch { StintFormat.Time => time, StintFormat.Both => $"{lapsText} · {time}", _ => lapsText };
    }

    /// <summary>OFF/REB/DC em selo (cores do mockup); preta, azul e meatball são ícones.</summary>
    private static void SetStatus(RowItem item, CarStatus status)
    {
        item.StatusKind = status;
        (item.StatusText, item.StatusBackground, item.StatusForeground) = status switch
        {
            CarStatus.OffTrack => (Loc.Instance["Status.OffTrack"], (Brush)OffTrackBg, (Brush)OffTrackFg),
            CarStatus.Towed => (Loc.Instance["Status.Towed"], TowedBg, Brushes.White),
            CarStatus.Disconnected => (Loc.Instance["Status.Disconnected"], DisconnectedBg, Muted),
            _ => ("", Brushes.Transparent, Brushes.Transparent),
        };
    }

    // ---- Cores ----

    private static Brush GainBrush(double value) => InfoBar.GainBrush(value);

    private (Brush Bg, Brush Fg) ClassBrushes(CarClass cls)
    {
        var rgb = cls.Color ?? 0x9AA1AD;
        if (_classBrushes.TryGetValue(rgb, out var cached))
            return cached;
        var bg = StandingsCells.Brush(rgb);
        // Texto escuro em cores claras, claro em cores escuras (as cores vêm do jogo).
        var luminance = (0.299 * bg.Color.R + 0.587 * bg.Color.G + 0.114 * bg.Color.B) / 255;
        var fg = luminance > 0.55 ? StandingsCells.Brush(0x14161A) : StandingsCells.Brush(0xFFFFFF);
        return _classBrushes[rgb] = (bg, fg);
    }

    /// <summary>Cor de destaque com transparência (sua linha: fundo 20%, contorno 55%, docs/02).</summary>
    private Brush AccentBrush(byte alpha)
    {
        var acc = Application.Current.TryFindResource("AccColor") is Color c ? c : Color.FromRgb(0xFF, 0x6A, 0x2B);
        if (_accentBrushes.TryGetValue((acc, alpha), out var brush))
            return brush;
        var created = new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B));
        created.Freeze();
        return _accentBrushes[(acc, alpha)] = created;
    }

    private static Brush Resource(string key) => InfoBar.Resource(key);
}
