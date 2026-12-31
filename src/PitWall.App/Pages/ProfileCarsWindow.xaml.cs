using System.Windows;
using System.Windows.Input;
using PitWall.UI.Theme;

namespace PitWall.App.Pages;

/// <summary>A janelinha do "Editar perfil…": barra de título no tema do app e Esc fecha.</summary>
public partial class ProfileCarsWindow : Window
{
    public ProfileCarsWindow()
    {
        InitializeComponent();
        TitleBar.Follow(this);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };
    }
}
