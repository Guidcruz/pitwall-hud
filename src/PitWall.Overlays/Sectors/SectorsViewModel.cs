using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Formatting;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Sectors;

public sealed partial class SectorCellItem : ObservableObject
{
    [ObservableProperty] private string _text = "";
    [ObservableProperty] private Brush _foreground = Brushes.White;
    [ObservableProperty] private Brush _background = Brushes.Transparent;
}

public sealed partial class SectorHeaderItem : ObservableObject
{
    [ObservableProperty] private string _text = "";
}

public sealed partial class SectorsRowItem(string key) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty] private string _label = "";

    public ObservableCollection<SectorCellItem> Cells { get; } = new();

    public SectorCellItem Lap { get; } = new();
}

/// <summary>
/// Setores (docs/04 §9): tempos por setor da volta atual, da última, do seu melhor e do melhor da classe ou da sessão,
/// com roxo, verde e amarelo, e a volta ideal. Atualiza a 10 Hz (o setor em curso corre); textos só mudam quando o
/// número muda, e as células são reaproveitadas.
/// </summary>
public sealed partial class SectorsViewModel : ObservableObject
{
    private static readonly Brush TextPlain = StandingsCells.Brush(0xE8EAEE);
    private static readonly Brush TextMuted = StandingsCells.Brush(0x9AA1AD);
    private static readonly Brush TextRunning = StandingsCells.Brush(0xC9CED6);
    private static readonly Brush Purple = StandingsCells.Brush(0xC79BFF);
    private static readonly Brush Green = StandingsCells.Brush(0x3DD68C);
    private static readonly Brush Yellow = StandingsCells.Brush(0xE8C547);
    private static readonly Brush PurpleBack = StandingsCells.Brush(0xC79BFF, 0x2A);
    private static readonly Brush GreenBack = StandingsCells.Brush(0x3DD68C, 0x24);
    private static readonly Brush YellowBack = StandingsCells.Brush(0xE8C547, 0x1C);
    private static readonly Brush NoBack = Brushes.Transparent;

    // Melhor e Classe (PAD-SEC-2): a cor só no texto, no fundo neutro da coluna da volta.
    private static readonly Brush NeutralBack = StandingsCells.Brush(0xFFFFFF, 0x0F);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<SectorsSettings> _settings;
    private readonly DispatcherTimer _timer;

    [ObservableProperty] private bool _showLap = true;
    [ObservableProperty] private bool _showIdeal = true;
    [ObservableProperty] private string _idealText = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private bool _hasNote;

    public SectorsViewModel(ITelemetrySource telemetry, Func<SectorsSettings> settings)
    {
        _telemetry = telemetry;
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Sectors, refresh);
    }

    public ObservableCollection<SectorHeaderItem> Headers { get; } = new();

    public ObservableCollection<SectorsRowItem> Rows { get; } = new();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Sectors, Refresh);
        }
        else
        {
            _timer.Stop();
        }
    }

    private void Refresh()
    {
        var snap = _telemetry.Current.Latest;
        if (snap is null)
            return;
        var s = _settings();
        var t = _telemetry.SectorTimes;
        var loc = Loc.Instance;
        var culture = loc.Culture;

        var vertical = s.Layout == SectorsLayout.Vertical;
        // Na vertical a volta vira a última linha, não uma coluna.
        ShowLap = s.Items.LapColumn && !vertical;
        Note = t.FromGame ? "" : loc["Sec.Thirds"];
        HasNote = !t.FromGame;

        var byLap = SectorsPresenter.Rows(t, s, snap.SessionTime, snap.Player, culture);
        var rows = vertical ? SectorsPresenter.Vertical(byLap, t.Count, s.Items.LapColumn) : byLap;

        // Cabeçalho: S1…Sn na horizontal; Atual, Última, Melhor, Classe na vertical.
        var headers = vertical ? byLap.Count : t.Count;
        while (Headers.Count > headers)
            Headers.RemoveAt(Headers.Count - 1);
        while (Headers.Count < headers)
            Headers.Add(new SectorHeaderItem());
        for (var j = 0; j < Headers.Count; j++)
            Headers[j].Text = vertical ? LapLabel(byLap[j].Key, s) : loc.Format("Sec.Sector", j + 1);

        Common.CollectionSync.Apply(Rows, rows.Select(r => r.Key).ToList(), r => r.Key, key => new SectorsRowItem(key));
        for (var i = 0; i < rows.Count; i++)
        {
            var data = rows[i];
            var item = Rows[i];
            item.Label = !vertical ? LapLabel(data.Key, s)
                : data.Key == "lap" ? loc["Sec.Lap"]
                : loc.Format("Sec.Sector", int.Parse(data.Key.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) + 1);
            while (item.Cells.Count > data.Cells.Count)
                item.Cells.RemoveAt(item.Cells.Count - 1);
            while (item.Cells.Count < data.Cells.Count)
                item.Cells.Add(new SectorCellItem());
            for (var j = 0; j < data.Cells.Count; j++)
                Apply(item.Cells[j], data.Cells[j]);
            if (!vertical)
                Apply(item.Lap, data.Lap);
        }

        ShowIdeal = s.Items.Ideal;
        if (ShowIdeal)
        {
            var (ideal, vsBest) = SectorsPresenter.Ideal(t, snap.Player);
            IdealText = ideal is not { } i ? loc["Sec.IdealWaiting"]
                : vsBest is { } d && d < -0.0005 ? loc.Format("Sec.IdealGain", RaceFormat.LapTime(i, culture), RaceFormat.Gap(d, 3, culture))
                : loc.Format("Sec.Ideal", RaceFormat.LapTime(i, culture));
        }
    }

    /// <summary>Nome de uma volta da tabela: Atual, Última, Melhor e Classe ou Sessão.</summary>
    private static string LapLabel(string key, SectorsSettings s) => key == "fastest"
        ? Loc.Instance[s.Compare == SectorsCompare.Session ? "Sec.Row.Session" : "Sec.Row.Class"]
        : Loc.Instance["Sec.Row." + key];

    private static void Apply(SectorCellItem item, SectorCell cell)
    {
        item.Text = cell.Text;
        (item.Foreground, item.Background) = cell.Tone switch
        {
            SectorTone.Fastest => (Purple, cell.Fill ? PurpleBack : NeutralBack),
            SectorTone.Personal => (Green, cell.Fill ? GreenBack : NeutralBack),
            SectorTone.Slower => (Yellow, cell.Fill ? YellowBack : NeutralBack),
            SectorTone.Running => (TextRunning, NoBack),
            SectorTone.Missing => (TextMuted, NoBack),
            _ => (TextPlain, NoBack),
        };
    }
}
