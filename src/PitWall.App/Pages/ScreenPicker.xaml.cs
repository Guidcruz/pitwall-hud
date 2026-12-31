using System.Windows.Controls;

namespace PitWall.App.Pages;

public partial class ScreenPicker : UserControl
{
    public ScreenPicker()
    {
        InitializeComponent();
        // Relê as telas e a janela do jogo quando aparece (um monitor pode ter entrado, o jogo pode ter mudado de tela).
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true && DataContext is ScreenPickerViewModel picker)
                picker.Refresh();
        };
    }
}
