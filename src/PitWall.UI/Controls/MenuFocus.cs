using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace PitWall.UI.Controls;

/// <summary>
/// O foco de teclado de um menu num <see cref="Popup"/> (L.25), como no menu de perfil (L.21): ao abrir, o foco vai para o
/// menu (aberto pelo mouse, ele ficava no botão, fora do menu, e o Esc do menu não chegava); ao fechar com o foco lá
/// dentro, volta para o botão que abriu (<see cref="Popup.PlacementTarget"/>). O Esc em si é uma tecla do menu
/// (<c>KeyBinding</c> no conteúdo do popup), que fecha pelo ViewModel. Uso: <c>ui:MenuFocus.IsEnabled="True"</c>.
/// </summary>
public static class MenuFocus
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(MenuFocus), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Popup popup)
            return;
        popup.Opened -= OnOpened;
        popup.Closed -= OnClosed;
        if (e.NewValue is true)
        {
            popup.Opened += OnOpened;
            popup.Closed += OnClosed;
        }
    }

    private static void OnOpened(object? sender, EventArgs e)
    {
        var popup = (Popup)sender!;
        // Depois do layout: o conteúdo acabou de aparecer. O Tab segue dele para os itens.
        popup.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (popup.IsOpen && popup.Child is { } child && !child.IsKeyboardFocusWithin)
            {
                child.Focusable = true;
                if (child is FrameworkElement element)
                    element.FocusVisualStyle = null;
                child.Focus();
            }
        });
    }

    private static void OnClosed(object? sender, EventArgs e)
    {
        var popup = (Popup)sender!;
        // Um clique noutro lugar da janela já levou o foco para lá: aí o foco fica onde está.
        if (popup.PlacementTarget is UIElement button && Window.GetWindow(popup) is { IsActive: true } window
            && !window.IsKeyboardFocusWithin)
            Keyboard.Focus(button);
    }
}
