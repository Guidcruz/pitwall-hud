using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Formatting;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Delta;

public sealed partial class DeltaSectorItem : ObservableObject
{
    [ObservableProperty] private string _text = "";
    [ObservableProperty] private Brush _foreground = Brushes.Gray;
    [ObservableProperty] private Brush _background = Brushes.Transparent;
    [ObservableProperty] private double _opacity = 1;
}

/// <summary>
/// Delta (docs/04 §6): diferença para a volta de referência, barra a partir do centro, volta prevista e setores.
/// Atualiza a 30 Hz.
/// </summary>
public sealed partial class DeltaViewModel : ObservableObject
{
    private static readonly Brush GoodBack = StandingsCells.Brush(0x3DD68C, 0x2E);
    private static readonly Brush BadBack = StandingsCells.Brush(0xFF6B6B, 0x2E);
    private static readonly Brush BadText = StandingsCells.Brush(0xFF8F8F);
    private static readonly Brush MutedBack = StandingsCells.Brush(0xFFFFFF, 0x0F);
    private static readonly Brush MutedText = StandingsCells.Brush(0x9AA1AD);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<DeltaSettings> _settings;
    private readonly DispatcherTimer _timer;
    private long _lastSequence = -1;

    /// <summary>O número com 2 casas só vira string nova quando o valor mostrado muda (regra 6: atualiza a 30 Hz).</summary>
    private readonly DeltaNumberText _numberText = new();

    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private double _boxWidth = 286;
    [ObservableProperty] private bool _showReference;
    [ObservableProperty] private bool _showNumber;
    [ObservableProperty] private bool _showBar;
    [ObservableProperty] private bool _showPredicted;
    [ObservableProperty] private bool _showSectors;
    [ObservableProperty] private string _referenceText = "";
    [ObservableProperty] private string _number = "";
    [ObservableProperty] private Brush _numberBrush = Brushes.White;
    [ObservableProperty] private GridLength _leftRest = new(1, GridUnitType.Star);
    [ObservableProperty] private GridLength _leftFill = new(0, GridUnitType.Star);
    [ObservableProperty] private GridLength _rightFill = new(0, GridUnitType.Star);
    [ObservableProperty] private GridLength _rightRest = new(1, GridUnitType.Star);
    [ObservableProperty] private Brush _fillBrush = Brushes.Transparent;
    [ObservableProperty] private string _rangeMinus = "";
    [ObservableProperty] private string _rangePlus = "";
    [ObservableProperty] private string _predicted = "";

    public DeltaViewModel(ITelemetrySource telemetry, Func<DeltaSettings> settings)
    {
        _telemetry = telemetry;
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1.0 / 30) };
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Delta, refresh);
        Loc.Instance.PropertyChanged += (_, _) => _lastSequence = -1;
        for (var i = 0; i < DeltaSectors.Count; i++)
            Sectors.Add(new DeltaSectorItem());
    }

    public ObservableCollection<DeltaSectorItem> Sectors { get; } = new();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Delta, Refresh);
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
        var d = DeltaPresenter.Build(snap, _telemetry.DeltaReferenceTimes, _telemetry.DeltaSectors, s, Loc.Instance.Culture,
            _numberText);

        BoxWidth = s.Width switch { DeltaWidth.Narrow => 208, DeltaWidth.Wide => 390, _ => 286 };
        ShowReference = s.Items.Reference;
        ShowNumber = s.Items.Number;
        ShowBar = s.Items.Bar;
        ShowPredicted = s.Items.Predicted;
        ShowSectors = s.Items.Sectors;

        ReferenceText = d.ReferenceText;
        Number = d.Number;
        NumberBrush = ToneBrushes.Get(d.NumberTone);
        var fill = Math.Max(d.Fill, 0.0001);
        var rest = Math.Max(1 - d.Fill, 0.0001);
        LeftFill = new GridLength(d.Faster ? fill : 0.0001, GridUnitType.Star);
        LeftRest = new GridLength(d.Faster ? rest : 1, GridUnitType.Star);
        RightFill = new GridLength(d.Faster ? 0.0001 : fill, GridUnitType.Star);
        RightRest = new GridLength(d.Faster ? 1 : rest, GridUnitType.Star);
        FillBrush = ToneBrushes.Get(d.Faster ? Tone.Good : Tone.Bad);
        RangeMinus = "−" + d.RangeText;
        RangePlus = "+" + d.RangeText;
        Predicted = d.Predicted;

        for (var i = 0; i < d.Sectors.Count; i++)
        {
            var sector = d.Sectors[i];
            var item = Sectors[i];
            item.Text = sector.Text;
            item.Foreground = sector.Tone switch { Tone.Good => ToneBrushes.Get(Tone.Good), Tone.Bad => BadText, _ => MutedText };
            item.Background = sector.Tone switch { Tone.Good => GoodBack, Tone.Bad => BadBack, _ => MutedBack };
            item.Opacity = sector.Stale ? 0.5 : 1;
        }
    }
}
