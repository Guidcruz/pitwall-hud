using PitWall.Overlays.Native;

namespace PitWall.Overlays.Hosting;

/// <summary>Linha-guia mostrada enquanto arrasta: vertical em X ou horizontal em Y, em pixels físicos.</summary>
public readonly record struct SnapLine(bool Vertical, int Position);

/// <summary>Posição encaixada e as guias que a explicam (vazio = só a grade).</summary>
public sealed record SnapResult(int X, int Y, IReadOnlyList<SnapLine> Guides);

/// <summary>
/// Encaixe do modo edição (docs/03 §8): as bordas e o centro do overlay arrastado grudam nas bordas e centros dos
/// outros overlays e da área útil do monitor, com uma guia na tela; longe de tudo, o canto superior esquerdo vai para
/// a grade fina de 8 px lógicos (a grade desenhada continua a de 32 px, <see cref="PlacementMath.GridDip"/>).
/// Sem WPF, para testar.
/// </summary>
public static class SnapMath
{
    /// <summary>Grade de encaixe, em pixels lógicos.</summary>
    public const double GridDip = 8;

    /// <summary>Até que distância uma borda é puxada para uma guia, em pixels lógicos.</summary>
    public const double AttractionDip = 8;

    /// <param name="moving">Corpo do overlay na posição para onde o mouse o levou.</param>
    /// <param name="others">Corpos dos outros overlays visíveis.</param>
    /// <param name="work">Área útil do monitor onde ele está.</param>
    /// <param name="useGrid">Sem guia por perto, encaixa na grade; falso = fica onde o mouse deixou.</param>
    public static SnapResult Snap(PixelRect moving, IReadOnlyList<PixelRect> others, PixelRect work, double dpiScale,
        bool useGrid = true)
    {
        var attraction = AttractionDip * dpiScale;
        var guides = new List<SnapLine>(2);
        var x = Axis(moving.X, moving.Width, work.X, work.Width, others.Select(o => (o.X, o.Width)), attraction, dpiScale,
            useGrid, out var vertical);
        if (vertical is { } gx)
            guides.Add(new SnapLine(true, gx));
        var y = Axis(moving.Y, moving.Height, work.Y, work.Height, others.Select(o => (o.Y, o.Height)), attraction,
            dpiScale, useGrid, out var horizontal);
        if (horizontal is { } gy)
            guides.Add(new SnapLine(false, gy));
        return new SnapResult(x, y, guides);
    }

    /// <summary>Um eixo: a borda inicial, o centro ou a borda final do que se move gruda na linha mais próxima.</summary>
    private static int Axis(int start, int size, int workStart, int workSize, IEnumerable<(int Start, int Size)> others,
        double attraction, double dpiScale, bool useGrid, out int? guide)
    {
        ReadOnlySpan<int> moving = [start, start + size / 2, start + size];
        var targets = new List<int> { workStart, workStart + workSize / 2, workStart + workSize };
        foreach (var (s, z) in others)
        {
            targets.Add(s);
            targets.Add(s + z / 2);
            targets.Add(s + z);
        }

        int? best = null;
        var line = 0;
        foreach (var m in moving)
        {
            foreach (var t in targets)
            {
                var d = t - m;
                if (Math.Abs(d) <= attraction && (best is null || Math.Abs(d) < Math.Abs(best.Value)))
                {
                    best = d;
                    line = t;
                }
            }
        }
        if (best is { } delta)
        {
            guide = line;
            return start + delta;
        }
        guide = null;
        return useGrid ? PlacementMath.Snap(start, workStart, dpiScale, GridDip) : start;
    }
}
