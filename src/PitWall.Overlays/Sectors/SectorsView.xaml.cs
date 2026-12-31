using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Sectors;

public partial class SectorsView : UserControl, IOverlayContent
{
    private readonly SectorsViewModel _viewModel;

    public SectorsView(ITelemetrySource telemetry, Func<SectorsSettings> settings)
    {
        InitializeComponent();
        _viewModel = new SectorsViewModel(telemetry, settings);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
