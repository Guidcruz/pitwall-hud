using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;

namespace PitWall.Overlays.Tests;

/// <summary>Encaixe do modo edição (docs/03 §8): guias nos outros overlays e na tela; longe deles, grade de 8 px.</summary>
public class SnapMathTests
{
    // Monitor 1920×1080 a 100% com a barra de tarefas embaixo.
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);

    [Fact]
    public void Edge_snaps_to_another_overlay_edge_with_a_guide()
    {
        var other = new PixelRect(400, 100, 200, 100); // borda direita em 600
        var moving = new PixelRect(605, 301, 150, 80);

        var r = SnapMath.Snap(moving, [other], Work, 1.0);

        r.X.Should().Be(600, "a borda esquerda gruda na direita do outro");
        r.Y.Should().Be(304, "sem guia na vertical, vale a grade de 8 px (301 → 304)");
        r.Guides.Should().ContainSingle().Which.Should().Be(new SnapLine(true, 600));
    }

    [Fact]
    public void Edge_snaps_with_no_gap_at_125_percent()
    {
        // L.34, teste na tela a 125 % (2026-11-27): a 1080p em (2560,360), área útil 1920×1020. O Relative em x = 3891 e o
        // Standings (1018 de largura, 814,4 lógicos) com a borda direita a 5 pixels dele, dentro da atração de 8 × 1,25 =
        // 10. A borda direita vai a 3891, sem vão: escala não inteira não deixa sobra no encaixe.
        var work = new PixelRect(2560, 360, 1920, 1020);
        var relative = new PixelRect(3891, 440, 551, 355);
        var moving = new PixelRect(3891 - 5 - 1018, 481, 1018, 499);

        var r = SnapMath.Snap(moving, [relative], work, 1.25);

        (r.X + moving.Width).Should().Be(relative.X, "a borda direita encosta na esquerda do Relative");
        r.Guides.Should().Contain(new SnapLine(true, 3891));
    }

    [Fact]
    public void At_150_percent_with_overlays_at_60_the_nearest_guide_wins()
    {
        // L.34, teste na tela a 150 % no eeb8890: a 1080p em (2560,360), área útil 1920×1008, overlays a 60 % (o perfil
        // novo). A atração é de 8 lógicos, 12 pixels, a mesma para a pessoa em qualquer escala: não depende da escala do
        // overlay. O Standings (736 de largura) com a borda direita a 5 px do Relative (em 4038) tem o centro a 4 px da
        // borda direita do Delta (3404 + 257 = 3661): a guia mais perto vence, e ele vai para o Delta. Era isso o "grudou:
        // False" do roteiro; a 4 px do Relative, a borda do Relative é a mais perto e ele encosta.
        var work = new PixelRect(2560, 360, 1920, 1008);
        PixelRect[] others = [new(4038, 456, 400, 255), new(3404, 504, 257, 83)];

        var at5 = SnapMath.Snap(new PixelRect(4038 - 5 - 736, 496, 736, 367), others, work, 1.5);
        (at5.X + 736 / 2).Should().Be(3661, "o centro foi para a borda direita do Delta, a 4 px");
        at5.Guides.Should().Contain(new SnapLine(true, 3661));

        var at4 = SnapMath.Snap(new PixelRect(4038 - 4 - 736, 496, 736, 367), others, work, 1.5);
        (at4.X + 736).Should().Be(4038, "a borda direita encosta no Relative");
    }

    [Fact]
    public void Centers_align()
    {
        var other = new PixelRect(100, 100, 200, 100); // centro x = 200
        var moving = new PixelRect(123, 500, 150, 50); // centro x = 198

        var r = SnapMath.Snap(moving, [other], Work, 1.0);

        r.X.Should().Be(125);
        r.Guides.Should().Contain(new SnapLine(true, 200));
    }

    [Fact]
    public void Screen_edges_and_center_are_guides_too()
    {
        var moving = new PixelRect(5, 517, 100, 10); // centro y = 522; o da área útil é 520

        var r = SnapMath.Snap(moving, [], Work, 1.0);

        r.X.Should().Be(0);
        r.Y.Should().Be(515);
        r.Guides.Should().BeEquivalentTo([new SnapLine(true, 0), new SnapLine(false, 520)]);
    }

    [Theory]
    [InlineData(1.0, 304, 200)]
    [InlineData(1.5, 300, 204)]
    public void Far_from_everything_the_corner_goes_to_the_fine_grid(double dpi, int x, int y)
    {
        // Grade de 8 px lógicos: 8 px físicos a 100%, 12 px a 150%.
        var r = SnapMath.Snap(new PixelRect(301, 201, 50, 50), [], Work, dpi);

        r.X.Should().Be(x);
        r.Y.Should().Be(y);
        r.Guides.Should().BeEmpty();
    }

    [Fact]
    public void A_guide_beats_the_grid()
    {
        var other = new PixelRect(333, 600, 100, 100); // fora da grade
        var r = SnapMath.Snap(new PixelRect(330, 100, 50, 50), [other], Work, 1.0);
        r.X.Should().Be(333);
    }

    [Fact]
    public void Nothing_near_and_no_grid_leaves_it_where_the_mouse_put_it()
    {
        var r = SnapMath.Snap(new PixelRect(301, 201, 50, 50), [], Work, 1.0, useGrid: false);
        (r.X, r.Y).Should().Be((301, 201));
    }

    [Fact]
    public void The_nearest_guide_wins()
    {
        var a = new PixelRect(0, 0, 100, 100);   // borda direita 100
        var b = new PixelRect(0, 0, 103, 100);   // borda direita 103
        var r = SnapMath.Snap(new PixelRect(105, 300, 50, 50), [a, b], Work, 1.0);
        r.X.Should().Be(103);
    }
}
