using System.Windows.Controls;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Fuel;

public partial class FuelView : UserControl, IOverlayContent
{
    private readonly FuelViewModel _viewModel;

    /// <param name="savedFuel">Consumo salvo por carro e pista (data/fuel-history.json).</param>
    public FuelView(ITelemetrySource telemetry, Func<FuelSettings> settings, Func<UnitSettings> units,
        Func<string, SavedConsumption?> savedFuel)
    {
        InitializeComponent();
        _viewModel = new FuelViewModel(telemetry, settings, units, savedFuel);
        DataContext = _viewModel;
    }

    public void SetActive(bool active) => _viewModel.SetActive(active);
}
