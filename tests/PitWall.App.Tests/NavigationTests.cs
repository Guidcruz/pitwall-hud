using PitWall.App.Pages;

namespace PitWall.App.Tests;

/// <summary>
/// Navegação lateral do redesenho (docs/03 §Estrutura geral, docs/02 componentes 10 a 15): o item ativo, o trilho de
/// ícones nas telas de configurar e o grupo Análise, que no lançamento fica recolhido, com "em breve" e sem ação.
/// </summary>
[Collection("Loc")]
public class NavigationTests
{
    [Fact]
    public void Starts_on_overlays_with_the_wide_navigation()
    {
        var nav = new NavigationViewModel();
        nav.CurrentPage.Should().Be(Page.Overlays);
        nav.IsCompact.Should().BeFalse();
    }

    [Fact]
    public void Going_to_a_page_makes_it_the_active_item()
    {
        var nav = new NavigationViewModel();
        var shown = new List<Page>();
        nav.Navigated += shown.Add;

        nav.GoCommand.Execute(Page.Settings);
        nav.CurrentPage.Should().Be(Page.Settings);
        nav.GoCommand.Execute(Page.About);
        nav.CurrentPage.Should().Be(Page.About);
        shown.Should().Equal(Page.Settings, Page.About);
    }

    [Fact]
    public void Marking_a_radio_without_a_click_also_navigates()
    {
        // O Select do UI Automation (e o teclado) marca o RadioButton sem clicar: a página muda pela ligação do IsChecked.
        var nav = new NavigationViewModel();
        var shown = new List<Page>();
        nav.Navigated += shown.Add;
        nav.CurrentPage = Page.Backup;
        shown.Should().Equal(Page.Backup);
    }

    [Fact]
    public void A_click_navigates_once()
    {
        // O clique de verdade num RadioButton: primeiro o IsChecked marca (a ligação muda a página), depois roda o
        // comando. A página aparece uma vez só, também no trilho.
        foreach (var compact in new[] { false, true })
        {
            var nav = new NavigationViewModel { IsCompact = compact };
            var shown = new List<Page>();
            nav.Navigated += shown.Add;
            nav.CurrentPage = Page.Settings;
            nav.GoCommand.Execute(Page.Settings);
            shown.Should().Equal(Page.Settings);
            nav.IsCompact.Should().BeFalse();
        }
    }

    [Fact]
    public void Clicking_the_active_item_on_the_wide_navigation_does_nothing()
    {
        var nav = new NavigationViewModel();
        var shown = new List<Page>();
        nav.Navigated += shown.Add;
        nav.GoCommand.Execute(Page.Overlays);
        shown.Should().BeEmpty("a página já está na tela");
    }

    [Fact]
    public void Clicking_overlays_in_the_rail_goes_back_to_the_list()
    {
        // Numa tela de configurar o item ativo continua "Overlays" (a configuração fica dentro dele) e a navegação é o
        // trilho de ícones; o clique no mesmo item volta para a lista, com a navegação larga.
        var nav = new NavigationViewModel { IsCompact = true };
        var shown = new List<Page>();
        nav.Navigated += shown.Add;

        nav.GoCommand.Execute(Page.Overlays);
        shown.Should().Equal(Page.Overlays);
        nav.IsCompact.Should().BeFalse();
    }

    [Fact]
    public void Another_page_leaves_the_rail()
    {
        var nav = new NavigationViewModel { IsCompact = true };
        nav.GoCommand.Execute(Page.Help);
        nav.IsCompact.Should().BeFalse();
        nav.CurrentPage.Should().Be(Page.Help);
    }

    [Fact]
    public void Analysis_at_launch_is_collapsed_soon_and_does_nothing()
    {
        // Decisão de 2026-11-18: nenhuma opção de análise pronta; o clique não abre nada.
        var nav = new NavigationViewModel();
        var analysis = nav.Analysis;
        analysis.Items.Should().BeEmpty("sem item falso na tela");
        analysis.IsEnabled.Should().BeFalse();
        analysis.IsSoon.Should().BeTrue();
        analysis.ToggleCommand.CanExecute(null).Should().BeFalse();
        analysis.IsExpanded.Should().BeFalse();

        var shown = new List<Page>();
        nav.Navigated += shown.Add;
        analysis.ToggleCommand.Execute(null);
        analysis.IsExpanded.Should().BeFalse("o clique não abre nada");
        shown.Should().BeEmpty();
        nav.CurrentPage.Should().Be(Page.Overlays);
    }

    [Fact]
    public void Analysis_with_a_ready_item_opens_and_closes()
    {
        // O componente fica pronto para quando a Análise tiver itens: um pronto abre o grupo e tira o "em breve".
        var ready = new NavSubitemViewModel("Nav.Analysis", isReady: true);
        var soon = new NavSubitemViewModel("Nav.Analysis", isReady: false);
        var group = new NavGroupViewModel([ready, soon]);

        group.IsEnabled.Should().BeTrue();
        group.IsSoon.Should().BeFalse();
        group.ToggleCommand.Execute(null);
        group.IsExpanded.Should().BeTrue();
        group.ToggleCommand.Execute(null);
        group.IsExpanded.Should().BeFalse();

        soon.IsSoon.Should().BeTrue();
        soon.SelectCommand.CanExecute(null).Should().BeFalse("o subitem que ainda não chegou não clica");
        var selected = new List<NavSubitemViewModel>();
        ready.Selected += selected.Add;
        ready.SelectCommand.Execute(null);
        ready.IsActive.Should().BeTrue();
        selected.Should().Equal(ready);
    }
}
