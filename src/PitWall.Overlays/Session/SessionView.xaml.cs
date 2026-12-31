using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Session;

public partial class SessionView : UserControl, IOverlayContent
{
    private readonly SessionViewModel _viewModel;

    public SessionView(ITelemetrySource telemetry, Func<SessionSettings> settings, Func<UnitSettings> units)
    {
        InitializeComponent();
        _viewModel = new SessionViewModel(telemetry, settings, units);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
