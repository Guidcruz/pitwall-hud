using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using PitWall.Overlays.Hosting;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// As pílulas de escala da etiqueta do modo edição (D3 da L.34): a primeira, "Tela · N%", troca de idioma junto com o
/// app (revisão da L.34: o texto era montado uma vez e ficava no idioma antigo). A janela do overlay é criada e nunca
/// mostrada (sem Show, o Windows não cria a janela): nada aparece na tela.
/// </summary>
[Collection("Loc")]
public class OverlayWindowPillsTests : IDisposable
{
    public void Dispose() => WpfHost.Run(() =>
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        return 0;
    });

    private static List<string> Texts(DependencyObject node)
    {
        var texts = new List<string>();
        if (node is TextBlock { Text: { Length: > 0 } text })
            texts.Add(text);
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            texts.AddRange(Texts(child));
        return texts;
    }

    [Fact]
    public void Screen_pill_follows_the_app_language()
    {
        var (pt, en, es) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var window = new OverlayWindow("relative", new Size(352, 224));
            try
            {
                var before = Texts(window).Where(t => t.EndsWith('%')).ToList();
                Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("en"));
                var english = Texts(window).Where(t => t.EndsWith('%')).ToList();
                Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("es"));
                return (before, english, Texts(window).Where(t => t.EndsWith('%')).ToList());
            }
            finally
            {
                window.Close();
            }
        });
        // Sem tela ainda (a janela não foi mostrada), a da tela vale 100 %: "Tela · 100%", 85 e 115.
        pt.Should().Equal("Tela · 100%", "85%", "115%");
        en.Should().Equal("Screen · 100%", "85%", "115%");
        es.Should().Equal("Pantalla · 100%", "85%", "115%");
    }
}
