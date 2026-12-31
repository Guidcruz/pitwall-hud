using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Relative;

public partial class RelativeView : UserControl, IOverlayContent
{
    private readonly RelativeViewModel _viewModel;

    public RelativeView(ITelemetrySource telemetry, Func<RelativeSettings> settings, Func<StandingsSettings> ratingSettings,
        Func<PerformanceSettings> performance, Func<InfoBarOptions> barOptions)
    {
        InitializeComponent();
        _viewModel = new RelativeViewModel(telemetry, settings, ratingSettings, performance, barOptions);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
