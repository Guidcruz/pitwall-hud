using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Delta;

public partial class DeltaView : UserControl, IOverlayContent
{
    private readonly DeltaViewModel _viewModel;

    public DeltaView(ITelemetrySource telemetry, Func<DeltaSettings> settings)
    {
        InitializeComponent();
        _viewModel = new DeltaViewModel(telemetry, settings);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
