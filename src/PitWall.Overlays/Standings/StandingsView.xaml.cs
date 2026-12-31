using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Standings;

public partial class StandingsView : UserControl, IOverlayContent
{
    private readonly StandingsViewModel _viewModel;

    public StandingsView(ITelemetrySource telemetry, Func<StandingsSettings> settings, Func<PerformanceSettings> performance,
        Func<InfoBarOptions> barOptions)
    {
        InitializeComponent();
        _viewModel = new StandingsViewModel(telemetry, settings, performance, barOptions);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
