using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using PitWall.Core.Calc;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;

namespace PitWall.App.Tests;

/// <summary>
/// A faixa "MODO EDIÇÃO" do fundo do modo edição (L.34, fotos do teste na tela: na 1080p a 150 % (1280 pixels lógicos de
/// largura) e a 125 % (1536) ela passava da borda direita). Ela cabe, sem nada cortado, nos três idiomas; quebrando,
/// cada linha fica centrada e o "Concluir" vai sozinho para a de baixo, no meio da tela, sem ficar atrás do Standings nem
/// do Relative de um perfil novo (eles nascem em y = 64, por cima do fundo). Na tela larga, uma linha só, como sempre.
/// Medida sem janela: o fundo é criado e nunca mostrado, e o conteúdo dele é medido fora.
/// </summary>
[Collection("Loc")]
public class EditModeBannerTests(ITestOutputHelper output) : IDisposable
{
    public void Dispose() => WpfHost.Run(() =>
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        return 0;
    });

    /// <param name="Items">O texto e as dicas (sem o botão): o retângulo de cada um e se ele aparece (opacidade 1).</param>
    private sealed record Banner(Rect Pill, Rect Done, double OneLineHeight, List<string> Cuts,
        List<(Rect Rect, bool Visible)> Items);

    private static Banner Measure(string culture, double width, double height)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var monitor = new MonitorInfo(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1080), 1.0, false);
        var window = new EditModeWindow(monitor, showBanner: true);
        try
        {
            var root = (FrameworkElement)window.Content;
            window.Content = null;
            var host = LayoutProbe.Host(root, width, height);
            LayoutProbe.Layout(host, width, height);
            var pill = LayoutProbe.Descendants<Border>(root).First(b => b.Child is Panel p && p.Children.OfType<Button>().Any());
            var panel = (Panel)pill.Child;
            var done = panel.Children.OfType<Button>().Single();
            // A altura de uma linha: a do item mais alto (o botão "Concluir"), mais o respiro da faixa.
            var oneLine = panel.Children.OfType<FrameworkElement>().Max(c => c.DesiredSize.Height)
                          + pill.Padding.Top + pill.Padding.Bottom;
            var items = panel.Children.OfType<FrameworkElement>().Where(c => c != done)
                .Select(c => (c.TransformToAncestor(root).TransformBounds(new Rect(c.RenderSize)),
                    c.Opacity >= 1 && c.Visibility == Visibility.Visible && c.RenderSize.Width > 0))
                .ToList();
            var result = new Banner(
                pill.TransformToAncestor(root).TransformBounds(new Rect(pill.RenderSize)),
                done.TransformToAncestor(root).TransformBounds(new Rect(done.RenderSize)),
                oneLine,
                LayoutProbe.Cuts(root, culture).ToList(),
                items);
            host.Child = null;
            return result;
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// O Standings e o Relative de um perfil novo nessa tela, em pixels lógicos: a escala da regra (docs/05 §5.23) e as
    /// posições padrão com os tamanhos de referência (os maiores que a conta reserva), a área útil sem a barra de 48.
    /// </summary>
    private static (Rect Standings, Rect Relative) Defaults(double width, double height, double dpi)
    {
        var scale = InitialOverlayScale.For(1080, dpi);
        var screen = new MonitorInfo(@"\\.\DISPLAY3", new(0, 0, (int)width, (int)height),
            new(0, 0, (int)width, (int)height - 48), 1.0, false);
        Rect At(string id)
        {
            var (w, h) = PlacementMath.ReferencePixels(id, scale, 1.0);
            var (x, y) = PlacementMath.DefaultPosition(id, screen, w, h, other => PlacementMath.ReferencePixels(other, scale, 1.0));
            return new Rect(x, y, w, h);
        }
        return (At(OverlayIds.Standings), At(OverlayIds.Relative));
    }

    [Theory]
    [InlineData("pt-BR", 1280, 720, 1.5)]
    [InlineData("en", 1280, 720, 1.5)]
    [InlineData("es", 1280, 720, 1.5)]
    [InlineData("pt-BR", 1536, 864, 1.25)]
    [InlineData("en", 1536, 864, 1.25)]
    [InlineData("es", 1536, 864, 1.25)]
    public void Banner_fits_narrow_screens_and_done_stays_clear_of_the_overlays(string culture, double width, double height,
        double dpi)
    {
        var banner = WpfHost.Run(() => Measure(culture, width, height));
        var (standings, relative) = Defaults(width, height, dpi);
        output.WriteLine($"{culture} em {width}: faixa {banner.Pill}, Concluir {banner.Done}; Standings {standings}, Relative {relative}");
        banner.Pill.Left.Should().BeGreaterThanOrEqualTo(0);
        banner.Pill.Right.Should().BeLessThanOrEqualTo(width, "a faixa cabe na largura da tela");
        banner.Cuts.Should().BeEmpty();
        banner.Done.IntersectsWith(standings).Should().BeFalse("o \"Concluir\" não fica atrás do Standings");
        banner.Done.IntersectsWith(relative).Should().BeFalse("nem do Relative");
        // Decisão do Guilherme de 27/11: as dicas continuam na faixa estreita (em três linhas, se preciso), à vista e fora
        // do caminho dos dois overlays.
        foreach (var (rect, visible) in banner.Items)
        {
            output.WriteLine($"  item {rect}, à vista: {visible}");
            visible.Should().BeTrue("o texto e as dicas ficam à vista");
            rect.IntersectsWith(standings).Should().BeFalse($"o item em {rect} não fica atrás do Standings");
            rect.IntersectsWith(relative).Should().BeFalse($"o item em {rect} não fica atrás do Relative");
        }
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Banner_stays_in_one_line_on_a_wide_screen(string culture)
    {
        // Na 2K e no ultrawide a 100 % (2560 lógicos ou mais), como sempre: uma linha só, centrada.
        var banner = WpfHost.Run(() => Measure(culture, 2560, 1440));
        output.WriteLine($"{culture} em 2560: faixa {banner.Pill} (uma linha: {banner.OneLineHeight:0})");
        banner.Pill.Height.Should().BeLessThanOrEqualTo(banner.OneLineHeight + 1, "uma linha, sem quebra");
        (banner.Pill.Left + banner.Pill.Width / 2).Should().BeApproximately(1280, 1, "centrada");
        banner.Cuts.Should().BeEmpty();
    }
}
