using PitWall.Core.Formatting;

namespace PitWall.Settings;

/// <summary>Configurações › Unidades (docs/03 §2.4). Toda conta é em SI; isto só muda a exibição.</summary>
public sealed record UnitSettings
{
    public TemperatureUnit Temperature { get; init; } = TemperatureUnit.Celsius;
    public SpeedUnit Speed { get; init; } = SpeedUnit.Kmh;
    public FuelUnit Fuel { get; init; } = FuelUnit.Liters;
}
