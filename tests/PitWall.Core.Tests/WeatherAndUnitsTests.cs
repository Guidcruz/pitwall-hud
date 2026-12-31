using FluentAssertions;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using Xunit;

namespace PitWall.Core.Tests;

public class WeatherAndUnitsTests
{
    [Fact]
    public void Units_convert_as_docs_5_18()
    {
        Units.Temperature(38, TemperatureUnit.Fahrenheit).Should().BeApproximately(100.4, 1e-9);
        Units.Temperature(38, TemperatureUnit.Celsius).Should().Be(38);
        Units.TemperatureDelta(3, TemperatureUnit.Fahrenheit).Should().BeApproximately(5.4, 1e-9);
        Units.Speed(12 / 3.6, SpeedUnit.Kmh).Should().BeApproximately(12, 1e-9);
        Units.Speed(12 / 3.6, SpeedUnit.Mph).Should().BeApproximately(7.458, 0.001);
        Units.Fuel(82.3, FuelUnit.Gallons).Should().BeApproximately(21.74, 0.01);
    }

    [Theory]
    [InlineData(155, 90, 65)] // mockup Sessão e clima, seco
    [InlineData(230, 90, 140)] // mockup, começando a chover
    [InlineData(10, 90, 280)] // passa do zero
    public void Wind_relative_to_car_is_wind_minus_yaw(double windDeg, double yawDeg, double expected)
    {
        Wind.RelativeDegrees(Rad(windDeg), Rad(yawDeg)).Should().BeApproximately(expected, 1e-9);
        Wind.NorthDegrees(Rad(windDeg)).Should().BeApproximately(windDeg, 1e-9);
    }

    [Fact]
    public void Wind_without_car_heading_has_no_relative_angle()
    {
        Wind.RelativeDegrees(Rad(155), null).Should().BeNull();
        Wind.NorthDegrees(null).Should().BeNull();
    }

    [Theory]
    [InlineData(0, "↑")]
    [InlineData(22.4, "↑")]
    [InlineData(22.5, "↗")] // o meio do caminho vai para a seguinte
    [InlineData(65, "↗")] // mockup Sessão e clima, seco: 155° − 90°
    [InlineData(90, "→")]
    [InlineData(155, "↘")] // o mesmo vento ao norte
    [InlineData(180, "↓")]
    [InlineData(225, "↙")]
    [InlineData(270, "←")]
    [InlineData(315, "↖")]
    [InlineData(337.4, "↖")]
    [InlineData(337.5, "↑")]
    [InlineData(359.9, "↑")]
    [InlineData(-45, "↖")]
    [InlineData(405, "↗")]
    public void Wind_arrow_has_eight_directions(double degrees, string expected)
    {
        // docs/05 §5.14: a seta de texto das barras do Standings e do Relative ("↗ 12 km/h").
        Wind.Arrow(degrees).Should().Be(expected);
    }

    [Fact]
    public void Wind_arrow_follows_the_session_option()
    {
        // Ao meu carro: 155° − 90° = 65° (↗); ao norte: 155° (↘); ao carro sem a direção do carro, ao norte.
        Wind.ArrowDegrees(Rad(155), Rad(90), toCar: true).Should().BeApproximately(65, 1e-9);
        Wind.ArrowDegrees(Rad(155), Rad(90), toCar: false).Should().BeApproximately(155, 1e-9);
        Wind.ArrowDegrees(Rad(155), null, toCar: true).Should().BeApproximately(155, 1e-9);
        Wind.ArrowDegrees(null, Rad(90), toCar: true).Should().BeNull();
    }

    [Fact]
    public void Wind_arrow_does_not_allocate()
    {
        // A tabela atualiza até 20 vezes por segundo: a seta é uma das 8 strings guardadas.
        Wind.Arrow(65).Should().BeSameAs(Wind.Arrow(60));
        AllocationProbe.FewestBytes(() =>
        {
            Wind.Arrow(0);
            return () =>
            {
                for (var i = 0; i < 1000; i++)
                    Wind.Arrow(i);
            };
        }).Should().Be(0);
    }

    [Fact]
    public void Track_temperature_trend_compares_with_20_minutes_ago()
    {
        // Pista esquentando 3 °C a cada 20 min ("▲ +3° nos últimos 20 min").
        var tracker = new TrackTempTrendTracker();
        tracker.Update(Weather(0, 35));
        tracker.Current.Should().BeNull();

        for (var t = 1; t <= 600; t++)
            tracker.Update(Weather(t, 35 + t / 400.0));
        tracker.Current!.SpanMinutes.Should().BeApproximately(10, 0.01); // desde o início, menos de 20 min
        tracker.Current.DeltaC.Should().BeApproximately(1.5, 0.01);

        for (var t = 601; t <= 1800; t++)
            tracker.Update(Weather(t, 35 + t / 400.0));
        tracker.Current!.SpanMinutes.Should().BeApproximately(20, 0.05);
        tracker.Current.DeltaC.Should().BeApproximately(3, 0.01);
    }

    [Fact]
    public void Track_temperature_trend_restarts_with_the_session()
    {
        var tracker = new TrackTempTrendTracker();
        for (var t = 0; t <= 300; t++)
            tracker.Update(Weather(t, 30 + t / 100.0));
        tracker.Current.Should().NotBeNull();

        tracker.Update(Weather(301, 40, sessionNum: 2));
        tracker.Current.Should().BeNull();
    }

    private static double Rad(double degrees) => degrees * Math.PI / 180;

    private static RaceSnapshot Weather(double time, double trackTemp, int sessionNum = 1)
    {
        var snap = TestData.Snapshot(time, TestData.Session(sessionNum: sessionNum), SessionPhase.Racing);
        return snap with { Weather = snap.Weather with { TrackTempC = trackTemp } };
    }
}
