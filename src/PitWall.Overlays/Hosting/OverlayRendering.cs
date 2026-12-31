using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PitWall.Overlays.Hosting;

/// <summary>
/// As janelas de overlay desenham por software (docs/11 §Desempenho). São pequenas, transparentes (layered) e mudam
/// pouco; pela GPU, só o driver de vídeo reservava ~75 MB dentro do processo sem ganhar CPU (medido: 0,3% nos dois
/// modos, 165 → 85 MB de memória privada com os 8 overlays de então). A janela de configurações continua com a GPU.
/// </summary>
public static class OverlayRendering
{
    public static void UseSoftware(Window window)
    {
        if (PresentationSource.FromVisual(window) is HwndSource { CompositionTarget: { } target })
            target.RenderMode = RenderMode.SoftwareOnly;
    }
}
