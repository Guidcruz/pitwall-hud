using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Relative;

/// <summary>
/// Relative (docs/04 §2): carros mais próximos pela posição física, gap em segundos, cores por volta, pit esmaecido
/// e aviso de classe mais rápida chegando. iR/Lic seguem o Standings. Atualiza na taxa configurada (padrão 10 Hz).
/// </summary>
public sealed partial class RelativeViewModel : ObservableObject
{
    private static readonly SolidColorBrush Text = StandingsCells.Brush(0xE8EAEE);
    private static readonly SolidColorBrush Muted = StandingsCells.Brush(0x9AA1AD);
    private static readonly SolidColorBrush LapsAheadColor = StandingsCells.Brush(0xFF8F8F);
    private static readonly SolidColorBrush LapsBehindColor = StandingsCells.Brush(0x8FC4FF);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<RelativeSettings> _settings;
    private readonly Func<StandingsSettings> _ratingSettings;
    private bool _teamRace;
    private bool _layoutTeamRace;
    private readonly Func<PerformanceSettings> _performance;
    private readonly Func<InfoBarOptions> _barOptions;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<uint, (Brush Bg, Brush Fg)> _classBrushes = new();
    private readonly Dictionary<int, RelativeRowItem> _rows = new();
    private readonly Dictionary<(Color, byte), Brush> _accentBrushes = new();
    // Reaproveitados a cada atualização (L.8).
    private readonly Dictionary<int, StandingsRow> _byCar = new();
    private readonly HashSet<int> _keyScratch = new();
    private readonly Func<int, RelativeRowItem> _createRow;
    private (RelativeSettings, StandingsSettings)? _layoutFor;
    private long _lastSequence = -1;

    /// <summary>Chaves das linhas vazias (as dos carros são o CarIdx, sempre ≥ 0).</summary>
    private const int EmptyAboveKey = -1;
    private const int EmptyBelowKey = -1001;

    private readonly TableSessionRulesCache _rules = new();
    private TableSessionRules _layoutRules = TableSessionRules.All;

    /// <summary>Muda quando o idioma muda: os textos guardados nas linhas são refeitos.</summary>
    private int _textGeneration;

    [ObservableProperty] private RelativeLayout? _layout;
    [ObservableProperty] private bool _showTitle;
    [ObservableProperty] private bool _showHeader;
    [ObservableProperty] private bool _hasTop;
    [ObservableProperty] private bool _hasBottom;
    [ObservableProperty] private string _fasterClass = "";
    [ObservableProperty] private bool _hasFasterClass;

    public RelativeViewModel(ITelemetrySource telemetry, Func<RelativeSettings> settings, Func<StandingsSettings> ratingSettings,
        Func<PerformanceSettings> performance, Func<InfoBarOptions> barOptions)
    {
        _performance = performance;
        _barOptions = barOptions;
        _telemetry = telemetry;
        _settings = settings;
        _ratingSettings = ratingSettings;
        _timer = new DispatcherTimer(DispatcherPriority.Render);
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Relative, refresh);
        _createRow = CreateRow;
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            _lastSequence = -1;
            _textGeneration++;
        };
    }

    private RelativeRowItem CreateRow(int carIdx)
    {
        if (!_rows.TryGetValue(carIdx, out var row))
            _rows[carIdx] = row = new RelativeRowItem(carIdx);
        return row;
    }

    public ObservableCollection<RelativeRowItem> Rows { get; } = new();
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
            OverlayGuard.Run(this, OverlayIds.Relative, Refresh);
        }
        else
        {
            _timer.Stop();
        }
    }

    /// <summary>Taxa da tabela: a própria ou a padrão de Configurações › Desempenho.</summary>
    private TimeSpan Interval() =>
        TimeSpan.FromSeconds(1.0 / Math.Clamp(_performance().TableHz(_settings().RefreshHz), 1, 30));

    private int _tick;
    private bool _refreshGaps = true;
    private readonly List<int> _wantedCars = new();

    private void Refresh()
    {
        var interval = Interval();
        if (_timer.Interval != interval)
            _timer.Interval = interval;
        var s = _settings();
        var rating = _ratingSettings();
        // O gap com 3 casas muda a cada quadro e cada texto novo custa um relayout do WPF: passa a mudar ~4 vezes por
        // segundo (com 1 casa quase não muda); o resto da linha segue a taxa da tabela.
        _tick++;
        _refreshGaps = _tick % Math.Max(1, (int)Math.Round(_performance().TableHz(s.RefreshHz) / 4.0)) == 0;
        var snap = _telemetry.Current.Latest;
        // Tipo de sessão e "alguém tem rating": refeitos só quando a sessão muda.
        var rules = _rules.Update(snap?.Session);
        var teamRace = snap?.Session.IsTeamRace == true;
        if (_layoutFor is not { } built || !ReferenceEquals(built.Item1, s) || !ReferenceEquals(built.Item2, rating)
            || teamRace != _layoutTeamRace || rules != _layoutRules)
        {
            Layout = RelativeLayout.Build(s, rating, trendAvailable: false, teamRace, rules);
            _layoutTeamRace = teamRace;
            _layoutRules = rules;
            _layoutFor = (s, rating);
            ShowTitle = s.Title;
            ShowHeader = s.ColumnNames;
            _lastSequence = -1;
        }

        _teamRace = teamRace;
        if (snap is null || snap.Sequence == _lastSequence)
            return;
        _lastSequence = snap.Sequence;

        var culture = Loc.Instance.Culture;
        var standings = StandingsBuilder.Build(snap, _telemetry.Tracking);
        _byCar.Clear();
        foreach (var cls in standings.Classes)
        {
            foreach (var row in cls.Rows)
                _byCar[row.Car.CarIdx] = row;
        }
        _byCar.TryGetValue(snap.PlayerCarIdx, out var me);
        (var hasTop, HasBottom) = InfoBar.Update(TopInfo, BottomInfo, s.Info, snap, standings, me,
            _telemetry.TrackTempTrend, _barOptions(), culture);
        HasTop = hasTop || s.Title;

        var result = RelativeCalculator.Compute(snap, new RelativeOptions
        {
            Ahead = s.Ahead,
            Behind = s.Behind,
            ShowPitCars = s.ShowPitCars,
            HideDisconnected = s.HideDisconnected,
            FasterClassWarningSec = s.FasterClassWarningSec,
        });

        // Carros que trocaram de lugar são movidos, não recriados (CollectionSync): limpar a lista fazia o WPF
        // reconstruir todas as células a cada ultrapassagem. Linhas vazias completam até à frente + você + atrás: a
        // caixa não muda de altura e a sua linha fica sempre no mesmo lugar (docs/04 §2).
        var entries = result.Entries;
        var (above, below) = RelativeCalculator.EmptySlots(entries, s.Ahead, s.Behind);
        _wantedCars.Clear();
        for (var i = 0; i < above; i++)
            _wantedCars.Add(EmptyAboveKey - i);
        for (var i = 0; i < entries.Count; i++)
            _wantedCars.Add(entries[i].Car.CarIdx);
        for (var i = 0; i < below; i++)
            _wantedCars.Add(EmptyBelowKey - i);
        Common.CollectionSync.Apply(Rows, _wantedCars, static r => r.CarIdx, _createRow, _keyScratch);
        for (var i = 0; i < above; i++)
            UpdateEmpty(Rows[i]);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            UpdateRow(Rows[above + i], entry, _byCar.GetValueOrDefault(entry.Car.CarIdx), s, rating, culture);
        }
        for (var i = 0; i < below; i++)
            UpdateEmpty(Rows[above + entries.Count + i]);

        UpdateFasterClass(result.FasterClass, s, culture);
    }

    private void UpdateRow(RelativeRowItem row, RelativeEntry e, StandingsRow? standing, RelativeSettings s,
        StandingsSettings rating, CultureInfo culture)
    {
        var c = e.Car;
        var d = c.Driver;
        var (bg, fg) = ClassBrushes(d.Class);
        // Cores por volta só em corrida (TableSessionRules): no treino de Winton todos os nomes ficaram vermelhos.
        var lapColor = !s.LapColors || e.IsPlayer ? null : e.LapColor(_rules.Current) switch
        {
            RelativeLapColor.LapsAhead => LapsAheadColor,
            RelativeLapColor.LapsBehind => LapsBehindColor,
            _ => null,
        };
        var textColor = e.IsPlayer ? InfoBar.Resource("AccHi") : lapColor ?? Text;

        row.Layout = Layout;
        row.RowHeight = (e.IsPlayer ? RelativeLayout.PlayerRowHeightEm : RelativeLayout.RowHeightEm) * StandingsCells.Em;
        row.RowOpacity = c.OnPitRoad && s.DimPitCars && !e.IsPlayer ? 0.5 : 1;
        row.RowBackground = e.IsPlayer ? AccentBrush(0x33) : Brushes.Transparent;
        row.RowBorder = e.IsPlayer ? AccentBrush(0x8C) : Brushes.Transparent;
        row.ClassColor = bg;
        row.TextColor = textColor;
        row.GapColor = e.IsPlayer ? Muted : textColor;

        var gen = _textGeneration;
        row.Position = row.PositionText.Get(c.ClassPosition, gen, 0, static (p, _) => p > 0 ? $"P{p}" : "—");
        row.Number = d.Number;
        row.NumberBackground = bg;
        row.NumberForeground = fg;
        // Equipe ou piloto segue o Standings, como iR e licença.
        row.Name = row.NameText.Get((d.Name, d.TeamName, _teamRace, s.Name, rating.TeamName), gen, d,
            static (raw, dr) => StandingsFormat.Driver(dr, raw.TeamRace, raw.Format, raw.Mode));
        row.InPit = c.OnPitRoad;
        // Carro à frente: "−" (tempo até você chegar nele); atrás: "+" (docs/05 §5.4).
        if (_refreshGaps || row.Gap.Length == 0 || e.IsPlayer)
            row.Gap = e.IsPlayer ? "—"
                : (e.GapSec > 0 ? "−" : "+") + Math.Abs(e.GapSec).ToString(s.GapDecimals >= 3 ? "0.000" : "0.0", culture);
        RatingCells.Fill(row, d, standing?.IRatingDelta, rating, culture, gen);
    }

    /// <summary>
    /// Linha vazia: só a altura de uma linha comum, sem layout (nenhuma célula é criada) e sem fundo.
    /// </summary>
    private static void UpdateEmpty(RelativeRowItem row) =>
        row.RowHeight = RelativeLayout.RowHeightEm * StandingsCells.Em;

    /// <summary>Faixa amarela: "GTP #01 chegando · 2,1s atrás · ganhando 2,9s/volta" (docs/09 Rel.FasterClass).</summary>
    private void UpdateFasterClass(FasterClassWarning? warning, RelativeSettings s, CultureInfo culture)
    {
        HasFasterClass = s.FasterClassWarning && warning is not null;
        if (!HasFasterClass || warning is null)
            return;
        var car = warning.Car;
        var gap = warning.GapSec.ToString("0.0", culture);
        FasterClass = warning.GainPerLapSec is { } gain and > 0
            ? Loc.Instance.Format("Rel.FasterClass", car.Driver.Class.ShortName, car.Driver.Number, gap, gain.ToString("0.0", culture))
            : Loc.Instance.Format("Rel.FasterClassShort", car.Driver.Class.ShortName, car.Driver.Number, gap);
    }

    private (Brush Bg, Brush Fg) ClassBrushes(CarClass cls)
    {
        var rgb = cls.Color ?? 0x9AA1AD;
        if (_classBrushes.TryGetValue(rgb, out var cached))
            return cached;
        var bg = StandingsCells.Brush(rgb);
        var luminance = (0.299 * bg.Color.R + 0.587 * bg.Color.G + 0.114 * bg.Color.B) / 255;
        var fg = luminance > 0.55 ? StandingsCells.Brush(0x14161A) : StandingsCells.Brush(0xFFFFFF);
        return _classBrushes[rgb] = (bg, fg);
    }

    /// <summary>
    /// Cor de destaque com transparência, guardada por cor e alfa (como no Standings): um pincel novo a cada
    /// atualização fazia o WPF redesenhar a sua linha toda vez.
    /// </summary>
    private Brush AccentBrush(byte alpha)
    {
        var acc = Application.Current.TryFindResource("AccColor") is Color c ? c : Color.FromRgb(0xFF, 0x6A, 0x2B);
        if (_accentBrushes.TryGetValue((acc, alpha), out var cached))
            return cached;
        var brush = new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B));
        brush.Freeze();
        return _accentBrushes[(acc, alpha)] = brush;
    }
}
