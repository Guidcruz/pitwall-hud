using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>
/// Consumo por volta e tempo de volta de referência (docs/05 §5.1.1), com os exemplos aprovados e os números da
/// corrida de conferência em Oulton Park (2026-11-14).
/// </summary>
public class FuelConsumptionTests
{
    private static SavedConsumption Saved(double perLap, double? lapTime = 87.8) =>
        new("ferrari-296-gt3@spa", "Ferrari 296 GT3", "Spa",
            [new FuelRace(new DateTime(2026, 10, 1, 20, 0, 0, DateTimeKind.Utc), perLap, 20, lapTime)], 1);

    [Fact]
    public void Valid_laps_average_wins_and_is_not_estimated()
    {
        var c = FuelCalculator.Consumption(2.858, 2.863, Saved(2.80), 2.777)!.Value;
        c.PerLap.Should().BeApproximately(2.858, 1e-9);
        c.Estimated.Should().BeFalse();
    }

    [Fact]
    public void Measured_laps_come_before_the_saved_consumption()
    {
        // Nenhuma volta válida; as cinco medidas de Oulton dão 2,863 → "estimado", antes do salvo de 2,80.
        var c = FuelCalculator.Consumption(null, 2.863, Saved(2.80), 2.777)!.Value;
        c.PerLap.Should().BeApproximately(2.863, 1e-9);
        c.Estimated.Should().BeTrue();
    }

    [Fact]
    public void Saved_consumption_comes_before_the_current_lap_estimate()
    {
        // 0 voltas válidas e medidas e consumo salvo de 2,80 L/volta → 2,80, "estimado".
        var c = FuelCalculator.Consumption(null, null, Saved(2.80), 2.777)!.Value;
        c.PerLap.Should().BeApproximately(2.80, 1e-9);
        c.Estimated.Should().BeTrue();
    }

    [Fact]
    public void Current_lap_estimate_is_the_last_step()
    {
        var c = FuelCalculator.Consumption(null, null, null, 2.777)!.Value;
        c.PerLap.Should().BeApproximately(2.777, 1e-9);
        c.Estimated.Should().BeTrue();
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(null)]
    public void No_consumption_without_any_source(double? estimate) =>
        FuelCalculator.Consumption(null, null, null, estimate).Should().BeNull();

    [Fact]
    public void Current_lap_estimate_extends_what_the_lap_used_so_far()
    {
        // Volta 4 de Oulton, começou com 100,30 L: aos 25,21 % tinha 99,600 → 2,777; aos 50,10 %, 98,912 → 2,770.
        FuelCalculator.LapEstimate(100.30, 99.600, 0.2521, lapCounts: true).Should().BeApproximately(2.777, 0.001);
        FuelCalculator.LapEstimate(100.30, 98.912, 0.5010, lapCounts: true).Should().BeApproximately(2.770, 0.001);
    }

    [Theory]
    [InlineData(99.97, 0.12, true)]      // antes dos 25 %
    [InlineData(97.40, 0.995, true)]     // no fim da volta (o contador pode virar antes da posição)
    [InlineData(99.60, 0.2521, false)]   // volta parcial, pelo pit lane, com reabastecimento ou de formação
    [InlineData(100.40, 0.5, true)]      // subiu: não gastou
    [InlineData(99.60, double.NaN, true)]
    public void No_current_lap_estimate(double fuelNow, double pct, bool lapCounts) =>
        FuelCalculator.LapEstimate(100.30, fuelNow, pct, lapCounts).Should().BeNull();

    [Fact]
    public void Reference_lap_order()
    {
        // Média das voltas → melhor → última → a do consumo salvo → a estimada do carro.
        var saved = Saved(2.80, lapTime: 88.0);
        FuelCalculator.ReferenceLapTime(87.5, 86.9, 88.4, saved, 90.0).Should().Be(87.5);
        FuelCalculator.ReferenceLapTime(null, 86.9, 88.4, saved, 90.0).Should().Be(86.9);
        FuelCalculator.ReferenceLapTime(null, null, 88.4, saved, 90.0).Should().Be(88.4);
        FuelCalculator.ReferenceLapTime(null, null, null, saved, 90.0).Should().BeApproximately(88.0, 1e-9);
        FuelCalculator.ReferenceLapTime(null, null, null, null, 90.0).Should().Be(90.0);
        FuelCalculator.ReferenceLapTime(null, null, null, null, null).Should().BeNull();
    }

    [Fact]
    public void Saved_consumption_without_lap_time_falls_back_to_the_car_estimate() =>
        FuelCalculator.ReferenceLapTime(null, null, null, Saved(2.80, lapTime: null), 90.0).Should().Be(90.0);
}
