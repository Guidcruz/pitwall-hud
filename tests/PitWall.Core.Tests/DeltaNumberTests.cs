using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;

namespace PitWall.Core.Tests;

/// <summary>
/// O número do Delta (docs/05 §5.12, decisões de 2026-11-15): 2 casas e o teto de 30 s ou 30 % da referência, com os
/// números da corrida de conferência em Oulton Park (2026-11-14).
/// </summary>
public class DeltaNumberTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData(103.434, 30)]   // Oulton Park: 30 % seriam 31,03 s, então valem os 30 s
    [InlineData(100.0, 30)]
    [InlineData(60.0, 18)]      // pista curta: 30 % vêm antes
    [InlineData(null, 30)]      // sem a referência, só os 30 s
    [InlineData(0.0, 30)]
    public void Ceiling_is_the_smaller_of_30_s_and_30_percent(double? reference, double expected) =>
        DeltaNumber.Ceiling(reference).Should().BeApproximately(expected, 1e-9);

    [Fact]
    public void Oulton_lap_5_stopped_on_track_turns_into_a_dash()
    {
        // Volta 5: parado na pista aos 11,3 % por ~50 s, o jogo seguiu com o _OK ligado e foi a +61 contra 1:43,434.
        DeltaNumber.Shown(60.973, 103.434).Should().BeNull();
        DeltaNumber.Shown(30.833, 103.434).Should().BeNull("passou dos 30 s");
        DeltaNumber.Shown(28.833, 103.434).Should().Be(28.833, "ainda abaixo do teto");
        DeltaNumber.Shown(30.0, 103.434).Should().Be(30.0, "exatamente no teto ainda mostra");
        DeltaNumber.Shown(-31.0, 103.434).Should().BeNull("o teto vale para os dois lados");
    }

    [Fact]
    public void Short_track_ceiling_and_missing_values()
    {
        DeltaNumber.Shown(17.9, 60).Should().Be(17.9);
        DeltaNumber.Shown(18.1, 60).Should().BeNull();
        DeltaNumber.Shown(29.9, null).Should().Be(29.9);
        DeltaNumber.Shown(null, 103.434).Should().BeNull();
        DeltaNumber.Shown(double.NaN, 103.434).Should().BeNull();
    }

    [Theory]
    [InlineData(-0.342, -34, "−0,34")]   // mockup "Ganhando tempo"
    [InlineData(0.215, 22, "+0,22")]     // mockup "Perdendo tempo": o meio arredonda para longe do zero
    [InlineData(-2.053, -205, "−2,05")]  // Oulton, volta 4 aos 60 %
    [InlineData(-0.004, 0, "+0,00")]
    [InlineData(0.005, 1, "+0,01")]
    [InlineData(28.833, 2883, "+28,83")]
    public void Two_decimals(double delta, int hundredths, string text)
    {
        DeltaNumber.Hundredths(delta).Should().Be(hundredths);
        DeltaNumber.Text(hundredths, Pt).Should().Be(text);
    }

    [Fact]
    public void English_uses_a_dot() => DeltaNumber.Text(-34, En).Should().Be("−0.34");

    [Fact]
    public void Odd_values_do_not_throw()
    {
        DeltaNumber.Hundredths(double.NaN).Should().Be(0);
        DeltaNumber.Hundredths(double.PositiveInfinity).Should().BePositive();
        DeltaNumber.Hundredths(-1e300).Should().BeNegative();
    }

    [Fact]
    public void Text_is_reused_while_the_shown_value_does_not_change()
    {
        var text = new DeltaNumberText();
        var a = text.Get(-0.3421, Pt);
        var b = text.Get(-0.3449, Pt);
        a.Should().Be("−0,34");
        b.Should().BeSameAs(a, "o mesmo centésimo não monta string nova");

        text.Get(-0.3451, Pt).Should().Be("−0,35");
        text.Get(-0.3451, En).Should().Be("−0.35", "o idioma também refaz o texto");
        text.Get(null, Pt).Should().Be("—");
    }

    [Fact]
    public void Thirty_hz_frames_with_the_same_hundredth_do_not_allocate()
    {
        static double? Frame(int i) => DeltaNumber.Shown(-0.3401 - i % 40 * 0.0001, 103.434);
        AllocationProbe.FewestBytes(() =>
        {
            var text = new DeltaNumberText();
            for (var i = 0; i < 100; i++)
                text.Get(Frame(i), Pt);
            return () =>
            {
                for (var i = 0; i < 10_000; i++)
                {
                    // O delta do jogo muda a cada quadro, entre −0,3401 e −0,3440: o texto é sempre "−0,34".
                    text.Get(Frame(i), Pt);
                    text.Get(Frame(i), Pt);
                }
            };
        }).Should().Be(0);
    }
}
