using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>Escala com que os overlays nascem num perfil novo (docs/05 §5.23), pela altura lógica do monitor.</summary>
public class InitialOverlayScaleTests
{
    // A regra de 2026-11-27 (Guilherme, "Não passar de 100%" e "Fechado"): 85 % × altura lógica ÷ 1080, no passo de 5 %
    // mais perto; o piso, escala × escala do Windows ≥ 0,85, no passo de 5 % de cima; o teto, 100 %.
    [Theory]
    [InlineData(1080, 1.0, 0.85)]   // 1920×1080 a 100 %: 0,85
    [InlineData(1080, 1.25, 0.70)]  // 1920×1080 a 125 % (864 lógicos): a conta dá 0,68 → 0,70; o piso, 0,68 → 0,70
    [InlineData(1080, 1.5, 0.60)]   // 1920×1080 a 150 % (720): a conta dá 0,567 → 0,55, e o piso (0,567) sobe para 0,60
    [InlineData(1440, 1.25, 0.90)]  // 2560×1440 a 125 % (1152): 0,907 → 0,90
    [InlineData(1440, 1.5, 0.75)]   // 2560×1440 a 150 % (960): 0,756 → 0,75; o piso pede 0,60
    [InlineData(768, 1.0, 0.85)]    // 1366×768 a 100 %: a conta dá 0,60, e o piso sobe para 0,85
    [InlineData(1440, 1.0, 1.0)]    // 2560×1440 e 5120×1440 a 100 %: 1,13 → o teto
    [InlineData(2160, 1.0, 1.0)]    // 3840×2160 a 100 %: 1,7 → o teto
    [InlineData(2160, 1.5, 1.0)]    // 3840×2160 a 150 % (1440): 1,13 → o teto
    [InlineData(2160, 2.0, 0.85)]   // 3840×2160 a 200 % (1080): 0,85; o piso pede 0,425 → 0,45
    [InlineData(1200, 1.0, 0.95)]   // 1920×1200: 0,944 → 0,95
    [InlineData(1600, 1.25, 1.0)]   // 2560×1600 a 125 % (1280): 1,007 → 1,0
    public void New_profiles_scale_by_the_logical_height_between_the_floor_and_100_percent(int heightPx, double dpiScale,
        double expected) =>
        InitialOverlayScale.For(heightPx, dpiScale).Should().Be(expected);

    [Theory]
    [InlineData(1080, 1.0)]
    [InlineData(1080, 1.25)]
    [InlineData(1080, 1.5)]
    [InlineData(1440, 1.5)]
    [InlineData(768, 1.0)]
    [InlineData(2160, 2.0)]
    [InlineData(1050, 1.75)]
    public void Text_never_goes_below_about_11_real_pixels_nor_above_100_percent(int heightPx, double dpiScale)
    {
        var scale = InitialOverlayScale.For(heightPx, dpiScale);
        (scale * dpiScale).Should().BeGreaterThanOrEqualTo(0.85 - 1e-9, "13 px × 0,85 ≈ 11 px reais");
        scale.Should().BeLessThanOrEqualTo(1.0);
        (Math.Round(scale / 0.05) * 0.05).Should().BeApproximately(scale, 1e-9, "a escala anda em 5 %");
    }

    [Theory]
    // D3 da L.34 (Guilherme, 27/11): a da tela primeiro, depois 85, 100 e 115, sem repetir a da tela.
    [InlineData(70, new[] { 70, 85, 100, 115 })]   // a 1080p a 125 %
    [InlineData(60, new[] { 60, 85, 100, 115 })]   // a 1080p a 150 %
    [InlineData(90, new[] { 90, 85, 100, 115 })]   // a 2K a 125 %
    [InlineData(85, new[] { 85, 100, 115 })]       // a 1080p a 100 %: a da tela já é o 85
    [InlineData(100, new[] { 100, 85, 115 })]      // a 2K, o ultrawide e o 4K a 100 %: a da tela já é o 100
    public void Scale_pills_start_with_the_screen_and_do_not_repeat(int screen, int[] expected)
    {
        var pills = InitialOverlayScale.Pills(screen);
        pills.Should().Equal(expected);
        pills.Should().OnlyHaveUniqueItems("uma pílula por valor: fica só uma marcada");
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(-1440, 1.0)]
    [InlineData(1440, 0.0)]
    [InlineData(1440, double.NaN)]
    public void Unknown_monitor_keeps_100_percent(int heightPx, double dpiScale) =>
        InitialOverlayScale.For(heightPx, dpiScale).Should().Be(InitialOverlayScale.Normal);

    [Theory]
    [InlineData(1440, 1.0, 1440)]   // o ultrawide a 100 %
    [InlineData(1440, 1.25, 1152)]  // 2560×1440 a 125 % (a faixa "Agora" diz "a tela tem 1152 px de altura")
    [InlineData(2160, 1.5, 1440)]   // 3840×2160 a 150 %
    [InlineData(1080, 1.0, 1080)]
    [InlineData(1080, 1.25, 864)]   // a 1080p da L.34 a 125 %
    [InlineData(1080, 1.5, 720)]    // e a 150 %
    [InlineData(1440, 0.0, 1440)]   // escala zerada: a física, como a 100 %
    [InlineData(1440, double.NaN, 1440)]
    [InlineData(1440, double.PositiveInfinity, 1440)]
    [InlineData(0, 1.0, 0)]
    [InlineData(-1440, 1.0, 0)]
    public void Logical_height_divides_by_the_windows_scale(int heightPx, double dpiScale, double expected) =>
        InitialOverlayScale.LogicalHeight(heightPx, dpiScale).Should().BeApproximately(expected, 1e-9);
}
