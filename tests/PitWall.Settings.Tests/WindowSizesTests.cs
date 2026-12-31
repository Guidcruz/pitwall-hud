using PitWall.Settings;

namespace PitWall.Settings.Tests;

/// <summary>Tamanho da janela: as cinco opções são 16:9 e encolhem para caber no monitor.</summary>
public class WindowSizesTests
{
    [Theory]
    [InlineData(WindowSizePreset.Smallest, 1152, 648)]
    [InlineData(WindowSizePreset.Small, 1280, 720)]
    [InlineData(WindowSizePreset.Medium, 1440, 810)]
    [InlineData(WindowSizePreset.Large, 1600, 900)]
    [InlineData(WindowSizePreset.Largest, 1920, 1080)]
    public void Every_option_is_16_by_9(WindowSizePreset preset, double width, double height)
    {
        WindowSizes.Of(preset).Should().Be((width, height));
        (width / height).Should().BeApproximately(16.0 / 9, 0.001);
    }

    [Fact]
    public void Fits_as_chosen_when_there_is_room() =>
        WindowSizes.Fit(WindowSizePreset.Large, 1920, 1040, 980, 640).Should().Be((1600, 900));

    [Fact]
    public void Shrinks_keeping_16_by_9_on_a_smaller_monitor()
    {
        // 1920×1080 com a barra de tarefas: 1040 de altura livre.
        WindowSizes.Fit(WindowSizePreset.Largest, 1920, 1040, 980, 640).Should().Be((1848, 1040));
    }

    [Fact]
    public void Never_below_the_window_minimum() =>
        // Notebook 1366×768 a 125%: 1093×582 livres.
        WindowSizes.Fit(WindowSizePreset.Smallest, 1093, 582, 980, 640).Should().Be((1034, 640));

    [Theory]
    // A 1080p da direita do PC do Guilherme a 150 % (L.34), com a barra de tarefas de 48 lógicos (72 pixels): 1280×672
    // lógicos livres. Antes, a conta usava a escala da principal (100 %) e dava 1440×810 lógicos, 2160×1215 pixels numa
    // tela de 1920×1080.
    [InlineData(WindowSizePreset.Medium, 1920, 1008, 1.5, 1194, 672)]
    [InlineData(WindowSizePreset.Largest, 1920, 1008, 1.5, 1194, 672)]
    // A mesma a 125 % (barra de 60 pixels): 1536×816 lógicos. O padrão cabe; o maior encolhe (antes, 1813×1020 lógicos).
    [InlineData(WindowSizePreset.Medium, 1920, 1020, 1.25, 1440, 810)]
    [InlineData(WindowSizePreset.Largest, 1920, 1020, 1.25, 1450, 816)]
    // A 100 %, o mesmo que o Fit em pixels.
    [InlineData(WindowSizePreset.Largest, 1920, 1040, 1.0, 1848, 1040)]
    public void Fits_in_the_logical_area_of_the_screen_it_opens_on(WindowSizePreset preset, int workWidth, int workHeight,
        double dpi, double width, double height)
    {
        var size = WindowSizes.FitOnScreen(preset, workWidth, workHeight, dpi, 980, 640);
        size.Should().Be((width, height));
        (size.Width * dpi).Should().BeLessThanOrEqualTo(workWidth, "a janela cabe na largura da tela em pixels");
        (size.Height * dpi).Should().BeLessThanOrEqualTo(workHeight, "e na altura");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.25)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_screen_scale_counts_as_100_percent(double dpi) =>
        WindowSizes.FitOnScreen(WindowSizePreset.Largest, 1920, 1040, dpi, 980, 640).Should().Be((1848, 1040));

    [Theory]
    // L.34, decisão do Guilherme de 27/11 ("recomendados"): a introdução (1100×720, mínimo 900×620) e o painel de
    // diagnóstico (1440×820, mínimo 900×500) na 1080p a 150 %, 1280×672 lógicos livres: encolhem mantendo a proporção.
    [InlineData(1100, 720, 900, 620, 1920, 1008, 1.5, 1026, 672)]
    [InlineData(1440, 820, 900, 500, 1920, 1008, 1.5, 1180, 672)]
    // A 125 % (1536×816 lógicos): a introdução cabe como está; o painel perde 4 de altura.
    [InlineData(1100, 720, 900, 620, 1920, 1020, 1.25, 1100, 720)]
    [InlineData(1440, 820, 900, 500, 1920, 1020, 1.25, 1432, 816)]
    // Na 2K a 100 %, os dois como estão.
    [InlineData(1100, 720, 900, 620, 2560, 1392, 1.0, 1100, 720)]
    [InlineData(1440, 820, 900, 500, 2560, 1392, 1.0, 1440, 820)]
    public void Own_size_windows_fit_on_the_screen_they_open_on(double designWidth, double designHeight, double minWidth,
        double minHeight, int workWidth, int workHeight, double dpi, double width, double height)
    {
        var size = WindowSizes.FitOnScreen(designWidth, designHeight, workWidth, workHeight, dpi, minWidth, minHeight);
        size.Should().Be((width, height));
        (size.Width * dpi).Should().BeLessThanOrEqualTo(workWidth);
        (size.Height * dpi).Should().BeLessThanOrEqualTo(workHeight);
    }

    [Theory]
    // A janela principal levada da 2K a 100 % para a 1080p a 150 % (L.34): 1440×810 lógicos são 2160×1215 pixels numa
    // área de 1920×1008 e não cabem; depois de soltar, ela refaz o tamanho (1194×672 cabe).
    [InlineData(1440, 810, 1920, 1008, 1.5, false)]
    [InlineData(1194, 672, 1920, 1008, 1.5, true)]
    // A 125 %, o padrão cabe (1800×1012,5 em 1920×1020); o "Maior" sem encolher, não.
    [InlineData(1440, 810, 1920, 1020, 1.25, true)]
    [InlineData(1920, 1080, 1920, 1020, 1.25, false)]
    // De volta à 2K a 100 %, a janela encolhida cabe e fica como está.
    [InlineData(1194, 672, 2560, 1392, 1.0, true)]
    [InlineData(1440, 810, 2560, 1392, double.NaN, true)]
    public void Window_moved_to_another_scale_is_refit_only_when_it_does_not_fit(double width, double height, int workWidth,
        int workHeight, double dpi, bool fits) =>
        WindowSizes.FitsOnScreen(width, height, workWidth, workHeight, dpi).Should().Be(fits);

    [Theory]
    // L.34, 1ª rodada do teste na tela a 125 % (2026-11-27): a 1080p em (2560,360), área livre 1920×1020, centro
    // (3520, 870). A janela principal com 1797×1012 pixels (1438×810 lógicos) abriu em (2803,462) e passou da tela; centrada
    // com o tamanho já na escala, fica em (3520 − 898, 870 − 506).
    [InlineData(1797, 1012, 3520, 870, 2622, 364)]
    // A introdução, 1100×720 lógicos a 125 %: 1375×900 pixels (abriu em (2978,510), pela borda visível).
    [InlineData(1375, 900, 3520, 870, 2833, 420)]
    // Maior que a área livre: no canto de cima à esquerda dela.
    [InlineData(2160, 1215, 3520, 870, 2560, 360)]
    // Centrada num ponto perto da borda (o dono encostado à direita): presa à área livre.
    [InlineData(1000, 600, 4400, 900, 3480, 600)]
    public void Window_is_centered_with_its_size_in_the_screen_scale(int width, int height, int centerX, int centerY,
        int x, int y) =>
        WindowSizes.CenteredOrigin(width, height, centerX, centerY, 2560, 360, 1920, 1020).Should().Be((x, y));

    [Fact]
    public void Medium_is_the_default() => new AppSettings().WindowSize.Should().Be(WindowSizePreset.Medium);
}
