using System.Windows.Controls;
using System.Windows.Media;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Radar;

public partial class RadarView : UserControl, IOverlayContent, IOverlayOwnBackground
{
    private readonly RadarViewModel _viewModel;

    public RadarView(ITelemetrySource telemetry, Func<RadarSettings> settings, Func<RelativeSettings> relative)
    {
        InitializeComponent();
        _viewModel = new RadarViewModel(telemetry, settings, relative);
        DataContext = _viewModel;
        Circle.Attach(_viewModel);
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);

    public void SetBackground(Brush background) => _viewModel.Background = background;
}
