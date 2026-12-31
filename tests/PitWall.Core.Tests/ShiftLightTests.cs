using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Core.Tests;

/// <summary>
/// Barra de RPM do Inputs (docs/05 §5.22), com as luzes de troca que o jogo mandou nas corridas de conferência de
/// 2026-11-14: a Mercedes-AMG GT3 em Oulton Park e o Mazda MX-5 Cup em Winton.
/// </summary>
public class ShiftLightTests
{
    /// <summary>Oulton Park: marcha lenta 1447, primeira 6600, troca 7200, última 7320, pisca 7777, limite 7900.</summary>
    private static readonly ShiftLightRpm Mercedes = ShiftLight.Create(1447, 6600, 7200, 7777, 7900)!;

    /// <summary>Winton: marcha lenta 875, primeira 5600, troca 7200, última 7200, pisca 7700, limite 7525.</summary>
    private static readonly ShiftLightRpm Mx5 = ShiftLight.Create(875, 5600, 7200, 7700, 7525)!;

    [Fact]
    public void The_cars_of_the_conference_races_have_shift_lights()
    {
        Mercedes.Should().Be(new ShiftLightRpm(1447, 6600, 7200, 7777, 7900));
        // O pisca do MX-5 fica acima do limite (7525): na gravação o motor não passou de 7484, então ele nunca pisca.
        Mx5.Should().Be(new ShiftLightRpm(875, 5600, 7200, 7700, 7525));
    }

    [Theory]
    [InlineData(1447, 0)]
    [InlineData(1000, 0)]          // abaixo da marcha lenta
    [InlineData(6000, 0.705563)]
    [InlineData(6600, 0.798543)]
    [InlineData(7200, 0.891523)]
    [InlineData(7777, 0.980939)]
    [InlineData(7900, 1)]
    [InlineData(7937, 1)]          // o maior RPM da gravação de Oulton, no limitador
    public void Mercedes_fraction_goes_from_idle_to_the_red_line(double rpm, double expected) =>
        ShiftLight.Fraction(rpm, Mercedes).Should().BeApproximately(expected, 1e-6);

    [Theory]
    [InlineData(5600, 0.710526)]
    [InlineData(7200, 0.951128)]
    [InlineData(7484, 0.993835)]   // o maior RPM da gravação de Winton
    public void Mx5_fraction(double rpm, double expected) =>
        ShiftLight.Fraction(rpm, Mx5).Should().BeApproximately(expected, 1e-6);

    [Theory]
    [InlineData(6000, ShiftLightState.Normal)]
    [InlineData(6599, ShiftLightState.Normal)]
    [InlineData(6600, ShiftLightState.Near)]
    [InlineData(7199, ShiftLightState.Near)]
    [InlineData(7200, ShiftLightState.Shift)]
    [InlineData(7776, ShiftLightState.Shift)]
    [InlineData(7777, ShiftLightState.Blink)]
    [InlineData(7937, ShiftLightState.Blink)]
    public void Mercedes_states(double rpm, ShiftLightState expected) =>
        ShiftLight.StateOf(rpm, Mercedes).Should().Be(expected);

    [Theory]
    [InlineData(5599, ShiftLightState.Normal)]
    [InlineData(5600, ShiftLightState.Near)]
    [InlineData(7200, ShiftLightState.Shift)]
    [InlineData(7484, ShiftLightState.Shift)]
    [InlineData(7700, ShiftLightState.Blink)]
    public void Mx5_states(double rpm, ShiftLightState expected) =>
        ShiftLight.StateOf(rpm, Mx5).Should().Be(expected);

    [Fact]
    public void Invalid_rpm_is_an_empty_normal_bar()
    {
        ShiftLight.Fraction(double.NaN, Mercedes).Should().Be(0);
        ShiftLight.StateOf(double.NaN, Mercedes).Should().Be(ShiftLightState.Normal);
    }

    [Fact]
    public void Without_the_first_light_or_the_shift_point_there_is_no_bar()
    {
        ShiftLight.Create(1447, null, 7200, 7777, 7900).Should().BeNull();
        ShiftLight.Create(1447, 6600, null, 7777, 7900).Should().BeNull();
        ShiftLight.Create(1447, 0, 7200, 7777, 7900).Should().BeNull();
        ShiftLight.Create(1447, 6600, -1, 7777, 7900).Should().BeNull();
        ShiftLight.Create(1447, 6600, double.NaN, 7777, 7900).Should().BeNull();
        ShiftLight.Create(1447, 7300, 7200, 7777, 7900).Should().BeNull("a primeira luz acima do ponto de troca");
        ShiftLight.Create(null, null, null, null, null).Should().BeNull();
    }

    [Fact]
    public void Odd_values_fall_back_to_what_makes_sense()
    {
        ShiftLight.Create(1447, 6600, 7200, 7000, 7900)!.Blink.Should().BeNull("o pisca abaixo do ponto de troca não vale");
        ShiftLight.Create(1447, 6600, 7200, 0, 7900)!.Blink.Should().BeNull();
        ShiftLight.Create(1447, 6600, 7200, 7777, null)!.Top.Should().Be(7777, "sem o limite, a barra vai até o pisca");
        ShiftLight.Create(1447, 6600, 7200, null, null)!.Top.Should().Be(7200, "sem limite nem pisca, até o ponto de troca");
        ShiftLight.Create(1447, 6600, 7200, null, 7100)!.Top.Should().Be(7200, "limite abaixo do ponto de troca não vale");
        ShiftLight.Create(null, 6600, 7200, null, 7900)!.Idle.Should().Be(0, "sem marcha lenta, a barra começa em 0");
        ShiftLight.Create(6700, 6600, 7200, null, 7900)!.Idle.Should().Be(0, "marcha lenta acima da primeira luz não vale");
        ShiftLight.Create(1447, 7200, 7200, null, 7900)!.First.Should().Be(7200, "primeira luz no ponto de troca: sem o perto");
    }

    [Fact]
    public void Blink_turns_on_and_off_every_125_ms()
    {
        ShiftLight.IsLit(ShiftLightState.Blink, 100.0).Should().BeTrue();
        ShiftLight.IsLit(ShiftLightState.Blink, 100.124).Should().BeTrue();
        ShiftLight.IsLit(ShiftLightState.Blink, 100.125).Should().BeFalse();
        ShiftLight.IsLit(ShiftLightState.Blink, 100.249).Should().BeFalse();
        ShiftLight.IsLit(ShiftLightState.Blink, 100.25).Should().BeTrue();
        ShiftLight.IsLit(ShiftLightState.Blink, -0.1).Should().BeFalse();
        ShiftLight.IsLit(ShiftLightState.Blink, double.NaN).Should().BeTrue();
        foreach (var state in new[] { ShiftLightState.Normal, ShiftLightState.Near, ShiftLightState.Shift })
            ShiftLight.IsLit(state, 100.125).Should().BeTrue("só o pisca apaga");
    }

    [Fact]
    public void Sixty_hz_frames_do_not_allocate()
    {
        var sum = 0.0;
        AllocationProbe.FewestBytes(() =>
        {
            for (var i = 0; i < 100; i++)
                sum += Frame(i);
            return () =>
            {
                for (var i = 0; i < 20_000; i++)
                    sum += Frame(i);
            };
        }).Should().Be(0);
        sum.Should().BePositive();

        static double Frame(int i)
        {
            // Um minuto a 60 Hz subindo de 1500 a 8000 RPM e voltando.
            var rpm = 1500 + 6500 * (i % 600) / 600.0;
            var state = ShiftLight.StateOf(rpm, Mercedes);
            return ShiftLight.Fraction(rpm, Mercedes) + (ShiftLight.IsLit(state, i / 60.0) ? 1 : 0);
        }
    }
}
