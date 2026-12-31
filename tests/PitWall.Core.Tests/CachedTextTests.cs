using System.Globalization;
using PitWall.Core.Formatting;

namespace PitWall.Core.Tests;

/// <summary>As células das tabelas só criam texto novo quando o valor muda (L.8).</summary>
public class CachedTextTests
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    [Fact]
    public void Same_value_returns_the_same_text_without_formatting_again()
    {
        var cell = new CachedText<double?>();
        var calls = 0;
        string Format(double? v, CultureInfo c)
        {
            calls++;
            return RaceFormat.LapTime(v, c);
        }

        var first = cell.Get(137.5, 0, PtBr, Format);
        var second = cell.Get(137.5, 0, PtBr, Format);

        first.Should().Be("2:17,500");
        second.Should().BeSameAs(first);
        calls.Should().Be(1);
    }

    [Fact]
    public void New_value_or_new_generation_formats_again()
    {
        var cell = new CachedText<(int Laps, StringComparison Unused)>();
        var calls = 0;
        string Format((int Laps, StringComparison Unused) v, int _)
        {
            calls++;
            return v.Laps.ToString(CultureInfo.InvariantCulture) + "v";
        }

        cell.Get((3, StringComparison.Ordinal), 0, 0, Format).Should().Be("3v");
        cell.Get((4, StringComparison.Ordinal), 0, 0, Format).Should().Be("4v");
        // O idioma mudou: mesmo valor, texto refeito.
        cell.Get((4, StringComparison.Ordinal), 1, 0, Format).Should().Be("4v");
        cell.Get((4, StringComparison.Ordinal), 1, 0, Format);
        calls.Should().Be(3);
    }

    [Fact]
    public void Null_and_default_values_are_cached_too()
    {
        var cell = new CachedText<int?>();
        var calls = 0;
        string Format(int? v, int _)
        {
            calls++;
            return v?.ToString(CultureInfo.InvariantCulture) ?? "—";
        }

        // O primeiro pedido formata mesmo que o valor seja o padrão do tipo (nulo).
        cell.Get(null, 0, 0, Format).Should().Be("—");
        cell.Get(null, 0, 0, Format).Should().Be("—");
        cell.Get(0, 0, 0, Format).Should().Be("0");
        calls.Should().Be(2);
    }
}
