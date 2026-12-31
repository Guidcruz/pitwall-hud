using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PitWall.App.Tests;

/// <summary>
/// Teclas sem janela (L.25): o evento de tecla do WPF pede uma <see cref="PresentationSource"/>; esta não tem HWND, então
/// nada aparece na tela. O evento passa pelo mesmo caminho de uma tecla de verdade a partir do elemento (as teclas do
/// <c>InputBindings</c> e o Enter e o Espaço dos botões), sem o foco do Windows.
/// </summary>
internal static class NoWindowKeys
{
    private static readonly NoWindowSource Source = new();

    /// <summary>Aperta e solta <paramref name="key"/> em <paramref name="target"/>; diz se alguém tratou a tecla.</summary>
    public static bool Press(UIElement target, Key key)
    {
        var down = Raise(target, key, Keyboard.PreviewKeyDownEvent);
        down |= Raise(target, key, Keyboard.KeyDownEvent);
        Raise(target, key, Keyboard.PreviewKeyUpEvent);
        Raise(target, key, Keyboard.KeyUpEvent);
        return down;
    }

    private static bool Raise(UIElement target, Key key, RoutedEvent routedEvent)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, Source, Environment.TickCount, key) { RoutedEvent = routedEvent };
        target.RaiseEvent(args);
        return args.Handled;
    }

    private sealed class NoWindowSource : PresentationSource
    {
        public override Visual? RootVisual { get; set; }

        public override bool IsDisposed => false;

        protected override CompositionTarget? GetCompositionTargetCore() => null;
    }
}
