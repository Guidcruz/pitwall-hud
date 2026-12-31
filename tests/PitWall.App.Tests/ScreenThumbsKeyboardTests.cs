using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.UI.Controls;
using PitWall.UI.Localization;
using static PitWall.App.Tests.LayoutProbe;

namespace PitWall.App.Tests;

/// <summary>
/// Configurações › Tela dos overlays, pelo teclado (L.25; docs/03 §2): cada tela da miniatura é um botão na ordem do Tab,
/// depois dos cartões e antes de "Trazer todos", com o nome para o leitor de tela e o foco visível; Enter e Espaço escolhem
/// e o foco fica no mesmo botão. Na conferência da L.25 o UI Automation via cada tela como um item sem nome
/// ("PitWall.App.Pages.ScreenThumbItem") e sem foco de teclado. Sem janela: a ordem do Tab é a regra do WPF (a ordem dos
/// elementos, sem TabIndex), lida da árvore; as teclas vão pelo <see cref="NoWindowKeys"/>.
/// </summary>
[Collection("Loc")]
public class ScreenThumbsKeyboardTests : IDisposable
{
    private static readonly MonitorInfo Qhd = new(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
    private static readonly MonitorInfo Ultrawide = new(@"\\.\DISPLAY2", new(-343, 1440, 5120, 1440), new(-343, 1440, 5120, 1392), 1.0, false);
    private static readonly MonitorInfo Full = new(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
    private static readonly IReadOnlyList<MonitorInfo> Three = [Ultrawide, Full, Qhd];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-thumbkeys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            return 0;
        });
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData(1440, 810)]
    [InlineData(1152, 648)]
    public void The_screens_of_the_thumbnail_are_in_the_tab_order_after_the_cards(int windowWidth, int windowHeight)
    {
        // Nas duas colunas (1440×810) e numa só (1152×648, a miniatura embaixo dos cartões): cartões → telas → "Trazer todos".
        var order = WpfHost.Run(() => WithSection(windowWidth, windowHeight, (section, _) =>
        {
            var cards = (FrameworkElement)section.FindName("Cards");
            var thumbs = (FrameworkElement)section.FindName("Thumbs");
            var bringAll = (FrameworkElement)section.FindName("BringAllButton");
            return TabStops(section).Select(e =>
                IsInside(e, cards) ? "cartão " + AutomationProperties.GetName(e)
                : IsInside(e, thumbs) ? "tela " + AutomationProperties.GetName(e)
                : e == bringAll ? "Trazer todos"
                : e.GetType().Name).ToList();
        }));

        order.Should().Equal(
            "cartão Na tela do jogo",
            "cartão Tela 1 · 2560×1440 · principal",
            "cartão Tela 2 · 5120×1440",
            "cartão Tela 3 · 1920×1080",
            "tela Escolher a Tela 1, 2560×1440, principal",
            "tela Escolher a Tela 2, 5120×1440, o jogo está aqui, os overlays nascem aqui",
            "tela Escolher a Tela 3, 1920×1080",
            "Trazer todos");
    }

    [Fact]
    public void The_screen_reader_sees_each_screen_as_a_named_button()
    {
        // Os filhos da miniatura no UI Automation são os botões, com o nome; antes, um item sem nome em volta de cada um. A
        // miniatura é um grupo com o nome "Disposição das telas" (revisão 1: antes, Custom).
        var (group, children) = WpfHost.Run(() => WithSection(1440, 810, (section, _) =>
        {
            var thumbs = (ItemsControl)section.FindName("Thumbs");
            var peer = UIElementAutomationPeer.CreatePeerForElement(thumbs);
            return ((peer.GetAutomationControlType(), peer.GetName()),
                peer.GetChildren().Select(c => (c.GetType().Name, c.GetAutomationControlType(), c.GetName())).ToList());
        }));

        group.Should().Be((AutomationControlType.Group, "Disposição das telas"));
        children.Should().Equal(
            (nameof(ButtonAutomationPeer), AutomationControlType.Button, "Escolher a Tela 1, 2560×1440, principal"),
            (nameof(ButtonAutomationPeer), AutomationControlType.Button, "Escolher a Tela 2, 5120×1440, o jogo está aqui, os overlays nascem aqui"),
            (nameof(ButtonAutomationPeer), AutomationControlType.Button, "Escolher a Tela 3, 1920×1080"));
    }

    [Fact]
    public void The_keyboard_focus_ring_is_the_focus_visual_style()
    {
        // O foco do teclado acende um anel por dentro, também na tela que vale (o contorno no acento já está lá). Pelo
        // FocusVisualStyle, que o WPF só desenha no foco vindo do teclado (revisão 1: no template, ele acendia também no
        // clique); o template do botão não tem anel.
        var ring = WpfHost.Run(() => WithSection(1440, 810, (section, _) =>
        {
            var button = Buttons(section).First();
            var template = (ControlTemplate?)button.FocusVisualStyle?.Setters.OfType<Setter>()
                .SingleOrDefault(s => s.Property == Control.TemplateProperty)?.Value;
            var root = template?.LoadContent() as Border;
            return (root?.Name, root?.BorderThickness.Left, root?.Margin.Left, button.Template.FindName("FocusRing", button) is null);
        }));

        ring.Should().Be(("FocusRing", 2.0, 3.0, true));
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void Enter_and_space_choose_the_screen_and_keep_the_same_button(Key key)
    {
        var (handled, chosen, sameButton, target) = WpfHost.Run(() => WithSection(1440, 810, (section, page) =>
        {
            var before = Buttons(section);
            var handled = NoWindowKeys.Press(before[2], key);
            section.UpdateLayout();
            var after = Buttons(section);
            return (handled, page.Screens.Cards.Select(c => c.IsSelected).ToList(), ReferenceEquals(before[2], after[2]),
                page.Screens.Thumbs.Select(t => t.IsTarget).ToList());
        }));

        handled.Should().BeTrue();
        chosen.Should().Equal(false, false, false, true);
        target.Should().Equal(false, false, true);
        sameButton.Should().BeTrue("o botão com o foco não é recriado depois da escolha (revisão 1 da L.23)");
    }

    /// <summary>
    /// A ordem do Tab do WPF sem TabIndex: os elementos na ordem da árvore que aceitam o foco (Focusable, IsTabStop,
    /// habilitados), sem os que estão dentro de algo recolhido ou de um contêiner com o Tab desligado.
    /// </summary>
    private static List<FrameworkElement> TabStops(DependencyObject root)
    {
        var stops = new List<FrameworkElement>();
        void Walk(DependencyObject node)
        {
            if (node is UIElement { Visibility: not Visibility.Visible })
                return;
            if (KeyboardNavigation.GetTabNavigation(node) == KeyboardNavigationMode.None && node != root)
                return;
            if (node is FrameworkElement { Focusable: true, IsEnabled: true } element && KeyboardNavigation.GetIsTabStop(element))
                stops.Add(element);
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }
        Walk(root);
        return stops;
    }

    private static bool IsInside(DependencyObject element, DependencyObject ancestor)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node == ancestor)
                return true;
        }
        return false;
    }

    private static List<Button> Buttons(ScreenSection section) =>
        Descendants<Button>((FrameworkElement)section.FindName("Thumbs")).ToList();

    private T WithSection<T>(double windowWidth, double windowHeight, Func<ScreenSection, SettingsPageViewModel, T> body)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(Path.Combine(_root, Guid.NewGuid().ToString("N")))));
        var backups = new BackupService(settings, "0.1.0", NullLogger.Instance);
        var game = new GameConnector { Window = new ScreenRect(-343, 1440, 5120, 1440) };
        var screens = new OverlayScreenService(settings, () => game, NullLogger.Instance, () => Three) { Backup = backups.Snapshot };
        var vm = new SettingsPageViewModel(settings, backups, screens, CultureInfo.GetCultureInfo("pt-BR"), NullLogger.Instance);
        vm.Select(SettingsSummaries.Screens);

        var frame = Frame();
        var app = Application.Current.Resources;
        var width = windowWidth - frame.Left - frame.Right - (double)app["NavWidth"];
        var height = windowHeight - frame.Top - frame.Bottom - (double)app["AppBarHeight"];
        var page = new SettingsPage { DataContext = vm };
        var host = Host(page, width, height);
        try
        {
            Layout(host, width, height);
            var section = Descendants<ScreenSection>(page).Single();
            return body(section, vm);
        }
        finally
        {
            page.DataContext = null;
            host.Child = null;
        }
    }
}
