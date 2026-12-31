using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>Volante do Inputs (docs/04 §4, docs/05 §5.19): formato pelo carro, batente e graus.</summary>
public class SteeringWheelTests
{
    [Theory]
    [InlineData("Global Mazda MX-5 Cup", null, WheelKind.Round)]
    [InlineData("Ferrari 296 GT3", "GT3 Class", WheelKind.Round)]
    [InlineData("Porsche 911 GT3 R (992)", null, WheelKind.Round)]
    [InlineData("Skip Barber Formula 2000", null, WheelKind.Round)]
    [InlineData("Formula Vee", null, WheelKind.Round)]
    [InlineData("Ray FF1600", null, WheelKind.Round)]
    [InlineData("Lotus 79", null, WheelKind.Round)]
    [InlineData("Dallara F3", null, WheelKind.Formula)]
    [InlineData("FIA F4", null, WheelKind.Formula)]
    [InlineData("Formula iR-04", null, WheelKind.Formula)]
    [InlineData("Super Formula SF23 - Toyota", null, WheelKind.Formula)]
    [InlineData("Dallara IR18", null, WheelKind.Formula)]
    [InlineData("Mercedes-AMG W13 E Performance", null, WheelKind.Formula)]
    [InlineData("Williams-Toyota FW31", null, WheelKind.Formula)]
    [InlineData("Porsche 963 GTP", null, WheelKind.Prototype)]
    [InlineData("BMW M Hybrid V8", null, WheelKind.Prototype)]
    [InlineData("Cadillac V-Series.R GTP", null, WheelKind.Prototype)]
    [InlineData("Acura ARX-06 GTP", null, WheelKind.Prototype)]
    [InlineData("Dallara P217", null, WheelKind.Prototype)]
    [InlineData("Ligier JS P320", null, WheelKind.Prototype)]
    [InlineData("Carro Novo do Jogo", "LMP2", WheelKind.Prototype)]
    [InlineData("Carro Novo do Jogo", "GTP", WheelKind.Prototype)]
    [InlineData(null, null, WheelKind.Round)]
    public void Wheel_follows_the_car(string? car, string? cls, WheelKind expected) =>
        SteeringWheel.KindFor(car, cls).Should().Be(expected);

    [Fact]
    public void F1_is_a_whole_word_not_a_piece_of_another()
    {
        SteeringWheel.KindFor("Mercedes F1 W12").Should().Be(WheelKind.Formula);
        SteeringWheel.KindFor("Ford GT F150 Truck").Should().Be(WheelKind.Round);
    }

    [Theory]
    [InlineData(4.70, 4.71, true)]
    [InlineData(-4.65, 4.71, true)]
    [InlineData(4.50, 4.71, false)]
    [InlineData(4.70, null, false)]
    [InlineData(4.70, 0.0, false)]
    public void Lock_is_98_percent_of_the_car_maximum(double angle, double? max, bool expected) =>
        SteeringWheel.AtLock(angle, max).Should().Be(expected);

    [Fact]
    public void Degrees_are_positive_to_the_right()
    {
        // O jogo dá positivo para a esquerda (docs/06).
        SteeringWheel.Degrees(Math.PI / 2).Should().Be(-90);
        SteeringWheel.Degrees(-Math.PI / 4).Should().Be(45);
    }
}
