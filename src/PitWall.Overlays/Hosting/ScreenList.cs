using PitWall.Overlays.Native;

namespace PitWall.Overlays.Hosting;

/// <summary>Um monitor desenhado na miniatura da disposição das telas, em pixels lógicos da miniatura.</summary>
public readonly record struct ScreenThumb(double X, double Y, double Width, double Height);

/// <summary>
/// A lista das telas na "Tela dos overlays" (L.20): a numeração ("Tela 1", "Tela 2"…) e a miniatura da disposição. Sem
/// WPF, para testar. O número é do app, não o do Windows (o Windows renumera as telas, e o número das Configurações do
/// Windows não se lê de forma confiável): a principal é a Tela 1, e as outras seguem da esquerda para a direita (de cima
/// para baixo no empate). O roteiro tools/qa/edit-mode.ps1 -Monitor usa a mesma ordem.
/// </summary>
public static class ScreenList
{
    /// <summary>As telas na ordem dos números: a principal primeiro, depois pela borda esquerda e pela de cima.</summary>
    public static IReadOnlyList<MonitorInfo> Ordered(IReadOnlyList<MonitorInfo> monitors) =>
        monitors.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y).ToList();

    /// <summary>O número da tela (1, 2…) na <see cref="Ordered"/>; 0 se ela não está na lista.</summary>
    public static int NumberOf(MonitorInfo monitor, IReadOnlyList<MonitorInfo> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].Device == monitor.Device)
                return i + 1;
        }
        return 0;
    }

    /// <summary>
    /// A miniatura: a disposição inteira (o retângulo que cobre todas as telas) reduzida para caber na caixa, centrada,
    /// com a mesma proporção. Uma tela por item, na ordem recebida.
    /// </summary>
    public static IReadOnlyList<ScreenThumb> Thumbnails(IReadOnlyList<MonitorInfo> monitors, double boxWidth, double boxHeight)
    {
        if (monitors.Count == 0)
            return [];
        var left = monitors.Min(m => m.Bounds.X);
        var top = monitors.Min(m => m.Bounds.Y);
        var width = monitors.Max(m => m.Bounds.Right) - left;
        var height = monitors.Max(m => m.Bounds.Bottom) - top;
        if (width <= 0 || height <= 0)
            return [];
        var scale = Math.Min(boxWidth / width, boxHeight / height);
        var offsetX = (boxWidth - width * scale) / 2;
        var offsetY = (boxHeight - height * scale) / 2;
        return monitors.Select(m => new ScreenThumb(
            offsetX + (m.Bounds.X - left) * scale,
            offsetY + (m.Bounds.Y - top) * scale,
            m.Bounds.Width * scale,
            m.Bounds.Height * scale)).ToList();
    }
}
