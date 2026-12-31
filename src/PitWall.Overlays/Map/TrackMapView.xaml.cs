using System.Windows.Controls;
using System.Windows.Media;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Map;

/// <summary>
/// Overlay Mapa. Desenha o próprio fundo (como o Radar): a forma redonda de próximas curvas precisa de um fundo em
/// círculo, e não da caixa retangular da janela.
/// </summary>
public partial class TrackMapView : UserControl, IOverlayContent, IOverlayOwnBackground
{
    private readonly TrackMapViewModel _viewModel;

    public TrackMapView(ITelemetrySource telemetry, Func<TrackMapSettings> settings)
    {
        InitializeComponent();
        _viewModel = new TrackMapViewModel(telemetry, settings);
        DataContext = _viewModel;
        MapCanvas.Attach(_viewModel);
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);

    public void SetBackground(Brush background) => _viewModel.Background = background;
}
