namespace PitWall.Core.Formatting;

public enum TemperatureUnit
{
    Celsius,
    Fahrenheit,
}

public enum SpeedUnit
{
    Kmh,
    Mph,
}

public enum FuelUnit
{
    Liters,
    Gallons,
}

/// <summary>Conversões de unidade (docs/05 §5.18). Toda conta interna em SI; converter só na exibição.</summary>
public static class Units
{
    public const double KmhPerMph = 1.609;
    public const double LitersPerGallon = 3.785;

    /// <summary>°F = °C × 9/5 + 32.</summary>
    public static double Temperature(double celsius, TemperatureUnit unit) =>
        unit == TemperatureUnit.Fahrenheit ? celsius * 9 / 5 + 32 : celsius;

    /// <summary>Diferença de temperatura (tendência): só a escala, sem o +32.</summary>
    public static double TemperatureDelta(double celsius, TemperatureUnit unit) =>
        unit == TemperatureUnit.Fahrenheit ? celsius * 9 / 5 : celsius;

    /// <summary>m/s → km/h ou mph (mph = km/h ÷ 1,609).</summary>
    public static double Speed(double metersPerSecond, SpeedUnit unit)
    {
        var kmh = metersPerSecond * 3.6;
        return unit == SpeedUnit.Mph ? kmh / KmhPerMph : kmh;
    }

    /// <summary>Galões = L ÷ 3,785.</summary>
    public static double Fuel(double liters, FuelUnit unit) =>
        unit == FuelUnit.Gallons ? liters / LitersPerGallon : liters;

    public static string Symbol(TemperatureUnit unit) => unit == TemperatureUnit.Fahrenheit ? "°F" : "°C";

    public static string Symbol(SpeedUnit unit) => unit == SpeedUnit.Mph ? "mph" : "km/h";

    public static string Symbol(FuelUnit unit) => unit == FuelUnit.Gallons ? "gal" : "L";
}
