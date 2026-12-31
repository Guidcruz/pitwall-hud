using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using PitWall.App.Pages;

namespace PitWall.App.Tests;

/// <summary>
/// O XAML da moldura do redesenho carrega com o tema do app (um recurso que falta só aparecia ao abrir o app): a janela
/// principal, o menu do seletor de perfil e a janelinha "Editar perfil…". As janelas são criadas e nunca mostradas
/// (sem Show, o Windows não cria a janela), então nada aparece na tela.
/// </summary>
[Collection("Loc")]
public class XamlLoadTests
{
    [Fact]
    public void Main_window_loads_with_the_navigation_and_the_rail()
    {
        var names = WpfHost.Run(() =>
        {
            var window = new MainWindow();
            var content = (FrameworkElement)window.Content;
            var radios = Radios(content).Select(r => r.GroupName).ToList();
            // Medir fora da janela aplica os modelos dos estilos (item de navegação, grupo, seletor de perfil).
            window.Content = null;
            Layout(content, 1424, 771);
            return radios;
        });
        // Navegação larga: Overlays + 4 embaixo (a Ativação saiu no GR-020.2); trilho: os mesmos 5 e a Análise apagada.
        names.Count(n => n == "Nav").Should().Be(5);
        names.Count(n => n == "NavRail").Should().Be(5);
        names.Should().Contain("NavRailAnalysis");
    }

    [Fact]
    public void Storage_notices_are_reachable_by_ui_automation()
    {
        // Teste na tela de 24/11: o AutomationId estava na Border da faixa, que não tem AutomationPeer e não entra na árvore
        // do UI Automation; o roteiro (e um leitor de tela) não achavam a faixa. Agora fica nos textos dela.
        var found = WpfHost.Run(() =>
        {
            var window = new MainWindow();
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            Layout(content, 1424, 771);
            return Descendants(content)
                .Where(e => AutomationProperties.GetAutomationId(e) is { Length: > 0 } id && id.Contains("Notice", StringComparison.Ordinal))
                .Select(e => (Id: AutomationProperties.GetAutomationId(e),
                    Peer: System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement((UIElement)e)))
                // Recolhida (sem DataContext aqui), a faixa não está no modo de exibição de controle; o que importa é ter um
                // AutomationPeer de texto com o AutomationId, que a Border não tem.
                .Select(x => (x.Id, Exposed: x.Peer is not null && x.Peer.GetAutomationControlType() == System.Windows.Automation.Peers.AutomationControlType.Text
                    && x.Peer.GetAutomationId() == x.Id))
                .ToList();
        });

        found.Select(f => f.Id).Should().BeEquivalentTo(["SaveFailedNotice", "SaveFailedNoticeNote", "NewerVersionNotice",
            "NewerVersionNoticeNote", "NewerVersionNoticeFiles"]);
        found.Should().OnlyContain(f => f.Exposed, "cada texto da faixa é um elemento do UI Automation, com o AutomationId dele");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var d in Descendants(child))
                yield return d;
        }
    }

    [Fact]
    public void Profile_menu_and_cars_window_load()
    {
        WpfHost.Run(() =>
        {
            Layout(new ProfileMenu(), 400, 600);
            var cars = new ProfileCarsWindow();
            var content = (FrameworkElement)cars.Content;
            cars.Content = null;
            Layout(content, 460, 300);
            return 0;
        });
    }

    private static void Layout(FrameworkElement element, double width, double height)
    {
        var host = new Border { Child = element };
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        host.Child = null;
    }

    /// <summary>Os RadioButtons da árvore lógica (a janela não foi medida, então a árvore visual ainda está vazia).</summary>
    private static IEnumerable<RadioButton> Radios(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is RadioButton radio)
                yield return radio;
            foreach (var inner in Radios(child))
                yield return inner;
        }
    }
}
