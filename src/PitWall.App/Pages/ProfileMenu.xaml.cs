using System.Windows.Controls;
using System.Windows.Threading;

namespace PitWall.App.Pages;

/// <summary>O menu do seletor de perfil; o campo do Renomear ganha o foco com o nome todo selecionado.</summary>
public partial class ProfileMenu : UserControl
{
    public ProfileMenu()
    {
        InitializeComponent();
        RenameBox.IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is not true)
                return;
            // Depois do layout: o campo acabou de aparecer.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                RenameBox.Focus();
                RenameBox.SelectAll();
            });
        };
    }

    /// <summary>
    /// O foco de teclado no menu, ao abrir: aberto pelo mouse, o foco ficava no botão do seletor, fora do menu, e o Esc
    /// não chegava à tecla do menu. O Tab segue para os itens.
    /// </summary>
    public void FocusMenu() => MenuRoot.Focus();
}
