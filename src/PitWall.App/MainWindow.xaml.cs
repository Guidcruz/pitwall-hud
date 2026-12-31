using System.Windows;
using System.Windows.Threading;
using PitWall.UI.Theme;

namespace PitWall.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        TitleBar.Follow(this);

        // O menu do seletor de perfil pega o foco ao abrir (pelo mouse também), para o Esc fechá-lo; ao fechar com o foco
        // lá dentro, o foco volta para o seletor (um clique noutro lugar da janela já levou o foco para lá).
        ProfilePopup.Opened += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, ProfileMenuView.FocusMenu);
        ProfilePopup.Closed += (_, _) =>
        {
            if (IsActive && !IsKeyboardFocusWithin)
                ProfileButton.Focus();
        };
    }
}
