using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>
/// "Caber · 82%" / "Tamanho real" da prévia do Standings (docs/03 §9, L.24): o overlay encolhe para caber, sem crescer, e
/// a porcentagem é a do tamanho de verdade.
/// </summary>
public class PreviewFitTests
{
    [Fact]
    public void The_canvas_example_is_82_percent()
    {
        // Uma tabela de 800×300 px numa área de 656 px de largura: 656/800 = 0,82.
        PreviewFit.Scale(656, 600, 800, 300).Should().BeApproximately(0.82, 1e-9);
        PreviewFit.Percent(656, 600, 800, 300).Should().Be(82);
    }

    [Theory]
    [InlineData(700, 600, 668, 300, 100)]   // cabe: tamanho real, sem crescer
    [InlineData(700, 240, 668, 300, 80)]    // a altura manda
    [InlineData(663, 600, 800, 300, 82)]    // 82,875 %: para baixo
    [InlineData(799, 600, 800, 300, 99)]    // quase: ainda não é o tamanho real
    public void Fits_by_the_tighter_side_and_rounds_down(double w, double h, double cw, double ch, int percent) =>
        PreviewFit.Percent(w, h, cw, ch).Should().Be(percent);

    [Theory]
    [InlineData(0, 600, 800, 300)]
    [InlineData(700, 600, 0, 0)]
    [InlineData(double.NaN, 600, 800, 300)]
    public void Without_a_size_yet_it_is_the_real_size(double w, double h, double cw, double ch)
    {
        PreviewFit.Scale(w, h, cw, ch).Should().Be(1);
        PreviewFit.Percent(w, h, cw, ch).Should().Be(100);
    }
}
