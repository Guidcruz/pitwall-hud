using System.Windows.Controls;
using System.Windows.Input;
using PitWall.App.Services;

namespace PitWall.App.Pages;

/// <summary>Repassa as teclas para a linha de atalho que está sendo regravada.</summary>
public partial class OverlaysPage : UserControl
{
    public OverlaysPage()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        Unloaded += (_, _) => (DataContext as OverlaysPageViewModel)?.StopRecording();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not OverlaysPageViewModel { Recording: not null } vm)
            return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var pressed = HotkeyBinder.FromWpf(Keyboard.Modifiers, key);
        e.Handled = vm.KeyPressed(pressed, escape: key == Key.Escape, clear: key is Key.Back or Key.Delete)
                    || pressed is null; // Ctrl/Shift/Alt sozinhos: continua esperando, sem mexer na tela
    }
}
