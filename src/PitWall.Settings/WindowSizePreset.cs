namespace PitWall.Settings;

/// <summary>Tamanho da janela do app (Configurações › Aparência): cinco opções, todas 16:9.</summary>
public enum WindowSizePreset { Smallest, Small, Medium, Large, Largest }

public static class WindowSizes
{
    /// <summary>Em pixels lógicos (os de 100% de escala do Windows).</summary>
    public static (double Width, double Height) Of(WindowSizePreset preset) => preset switch
    {
        WindowSizePreset.Smallest => (1152, 648),
        WindowSizePreset.Small => (1280, 720),
        WindowSizePreset.Large => (1600, 900),
        WindowSizePreset.Largest => (1920, 1080),
        _ => (1440, 810),
    };

    /// <summary>
    /// O tamanho que cabe na área livre do monitor (sem a barra de tarefas): diminui mantendo 16:9, mas nunca abaixo
    /// do mínimo da janela.
    /// </summary>
    public static (double Width, double Height) Fit(WindowSizePreset preset, double areaWidth, double areaHeight,
        double minWidth, double minHeight)
    {
        var (w, h) = Of(preset);
        return Fit(w, h, areaWidth, areaHeight, minWidth, minHeight);
    }

    /// <summary>
    /// Uma janela de tamanho próprio (a introdução, 1100×720; o painel de diagnóstico, 1440×820) na área livre: diminui
    /// mantendo a proporção, nunca acima do tamanho dela nem abaixo do mínimo.
    /// </summary>
    public static (double Width, double Height) Fit(double width, double height, double areaWidth, double areaHeight,
        double minWidth, double minHeight)
    {
        var scale = Math.Min(1, Math.Min(areaWidth / width, areaHeight / height));
        return (Math.Max(minWidth, Math.Floor(width * scale)), Math.Max(minHeight, Math.Floor(height * scale)));
    }

    /// <summary>
    /// O <see cref="Fit(WindowSizePreset, double, double, double, double)"/> numa tela dada em pixels físicos: a área
    /// livre vira pixels lógicos pela escala do Windows <b>daquela</b> tela (L.34). A janela é medida em pixels lógicos
    /// da tela em que ela abre (PerMonitorV2), e não da principal: a 1080p a 150 % tem 1280×672 lógicos livres (1008
    /// pixels ÷ 1,5), e uma janela de 1440×810 lógicos (2160×1215 pixels) não cabia nela. Escala zerada ou inválida conta
    /// como 100 %.
    /// </summary>
    public static (double Width, double Height) FitOnScreen(WindowSizePreset preset, int workWidthPx, int workHeightPx,
        double dpiScale, double minWidth, double minHeight)
    {
        var (w, h) = Of(preset);
        return FitOnScreen(w, h, workWidthPx, workHeightPx, dpiScale, minWidth, minHeight);
    }

    /// <summary>O mesmo, para uma janela de tamanho próprio (a introdução e o painel de diagnóstico; L.34).</summary>
    public static (double Width, double Height) FitOnScreen(double width, double height, int workWidthPx, int workHeightPx,
        double dpiScale, double minWidth, double minHeight)
    {
        var scale = ValidScale(dpiScale);
        return Fit(width, height, workWidthPx / scale, workHeightPx / scale, minWidth, minHeight);
    }

    /// <summary>
    /// Se a janela (pixels lógicos) cabe na área livre da tela (pixels físicos) na escala dela, com 1 pixel de folga do
    /// arredondamento. A janela principal levada para uma tela com outra escala guarda o tamanho lógico (PerMonitorV2): o
    /// 1440×810 da 2K a 100 % vira 2160×1215 pixels na 1080p a 150 % e não cabe; aí, depois de soltar, ela refaz o
    /// tamanho pelo <see cref="FitOnScreen(WindowSizePreset, int, int, double, double, double)"/> (L.34).
    /// </summary>
    public static bool FitsOnScreen(double widthDip, double heightDip, int workWidthPx, int workHeightPx, double dpiScale)
    {
        var scale = ValidScale(dpiScale);
        return widthDip * scale <= workWidthPx + 1 && heightDip * scale <= workHeightPx + 1;
    }

    /// <summary>
    /// O canto de cima à esquerda (pixels físicos) de uma janela de <paramref name="widthPx"/>×<paramref name="heightPx"/>
    /// centrada no ponto dado e presa à área livre (no canto de cima à esquerda, se não cabe). O CenterScreen e o
    /// CenterOwner do WPF centram antes de a janela trocar de escala, com o tamanho da escala de onde ela nasceu: na
    /// 1ª rodada do teste a 125 % (L.34), a janela de 1438×810 lógicos foi centrada como se tivesse 1438 pixels, em
    /// 2560 + (1920 − 1438) ÷ 2, e com os 1797 pixels da escala nova passou da tela. Esta conta usa o tamanho já na escala
    /// da tela.
    /// </summary>
    public static (int X, int Y) CenteredOrigin(int widthPx, int heightPx, int centerX, int centerY,
        int workX, int workY, int workWidthPx, int workHeightPx)
    {
        static int Axis(int size, int center, int start, int length) =>
            size >= length ? start : Math.Clamp(center - size / 2, start, start + length - size);
        return (Axis(widthPx, centerX, workX, workWidthPx), Axis(heightPx, centerY, workY, workHeightPx));
    }

    private static double ValidScale(double dpiScale) => double.IsFinite(dpiScale) && dpiScale > 0 ? dpiScale : 1.0;
}
