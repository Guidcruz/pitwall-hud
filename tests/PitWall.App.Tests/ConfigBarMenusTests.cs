using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using PitWall.App.Pages.Config;
using PitWall.Settings;
using PitWall.UI.Controls;
using PitWall.UI.Localization;
using static PitWall.App.Tests.LayoutProbe;

namespace PitWall.App.Tests;

/// <summary>
/// Os menus da tela de configurar um overlay pelo teclado (L.25): o Esc fecha o seletor dos 9 e o "Restaurar padrão ▾", como
/// no menu de perfil (L.21), com o <see cref="MenuFocus"/> ligado no popup (o foco em si só se vê na tela: sem janela, nada
/// recebe o foco do teclado); e a dica do botão de formato
/// ("Formato de Bandeira / país: Código (BRA)") só aparece com a lista fechada (aberta, cobria o primeiro item). Sem janela:
/// a página é medida fora da tela, as teclas vão pelo <see cref="NoWindowKeys"/> e os popups não abrem janela.
/// </summary>
[Collection("Loc")]
public class ConfigBarMenusTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-barmenus-" + Guid.NewGuid().ToString("N"));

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
    [InlineData("SwitcherPopup", "SwitcherMenu")]
    [InlineData("RestorePopup", "RestoreMenu")]
    public void Esc_closes_the_menu_of_the_bar(string popupName, string menuName)
    {
        var result = WithPage(OverlayIds.Standings, (page, vm) =>
        {
            var switcher = popupName == "SwitcherPopup";
            if (switcher)
                vm.SwitcherOpen = true;
            else
            {
                vm.RestoreMenuOpen = true;
                vm.AskResetCommand.Execute(null);
            }
            var openBefore = switcher ? vm.SwitcherOpen : vm.RestoreMenuOpen && vm.ConfirmingReset;
            var popup = (Popup)page.FindName(popupName);
            var menu = (Border)page.FindName(menuName);
            var handled = NoWindowKeys.Press(menu, Key.Escape);
            return (openBefore, handled, vm.SwitcherOpen, vm.RestoreMenuOpen, vm.ConfirmingReset, MenuFocus.GetIsEnabled(popup),
                ReferenceEquals(popup.Child, menu));
        });

        result.Should().Be((true, true, false, false, false, true, true),
            "o Esc no menu fecha o menu (e a confirmação do Restaurar); o MenuFocus está ligado no popup");
    }

    [Fact]
    public void Other_keys_do_not_close_the_menu()
    {
        var (handled, open) = WithPage(OverlayIds.Standings, (page, vm) =>
        {
            vm.RestoreMenuOpen = true;
            var handled = NoWindowKeys.Press((Border)page.FindName("RestoreMenu"), Key.A);
            return (handled, vm.RestoreMenuOpen);
        });

        handled.Should().BeFalse();
        open.Should().BeTrue();
    }

    [Fact]
    public void The_format_hint_shows_only_with_the_list_closed()
    {
        var steps = WithPage(OverlayIds.Standings, (page, vm) =>
        {
            vm.Select("columns");
            page.UpdateLayout();
            var flag = ((StandingsConfigViewModel)vm).Columns["flag"];
            var picker = Descendants<FormatPicker>(page).Single(p => ReferenceEquals(p.DataContext, flag));
            var button = (ToggleButton)picker.FindName("FormatButton");
            (bool? Checked, bool Hint, object Tip) Now() => (button.IsChecked, ToolTipService.GetIsEnabled(button), button.ToolTip);

            var closed = Now();
            flag.IsFormatOpen = true;
            page.UpdateLayout();
            var open = Now();
            flag.IsFormatOpen = false;
            page.UpdateLayout();
            return new[] { closed, open, Now() };
        });

        steps.Should().Equal(
            (false, true, "Formato de Bandeira / país: Bandeira"),
            (true, false, "Formato de Bandeira / país: Bandeira"),
            (false, true, "Formato de Bandeira / país: Bandeira"));
    }

    private T WithPage<T>(string id, Func<OverlayConfigPage, OverlayConfigViewModel, T> body) => WpfHost.Run(() =>
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        var screens = new ConfigScreens(ConfigScreens.NewDir(_root), OverlayPack.Essential);
        var vm = screens.Create(id);
        vm.SetActive(true);
        var frame = Frame();
        var app = Application.Current.Resources;
        var width = 1440 - frame.Left - frame.Right - (double)app["NavRailWidth"];
        var height = 810 - frame.Top - frame.Bottom - (double)app["AppBarHeight"];
        var page = new OverlayConfigPage { DataContext = vm };
        var host = Host(page, width, height);
        try
        {
            Layout(host, width, height);
            return body(page, vm);
        }
        finally
        {
            vm.SetActive(false);
            page.DataContext = null;
            host.Child = null;
        }
    });
}
