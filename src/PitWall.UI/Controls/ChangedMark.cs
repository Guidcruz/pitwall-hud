using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PitWall.UI.Localization;

namespace PitWall.UI.Controls;

/// <summary>
/// O "alterada" de uma linha de opção (docs/03 §9 e docs/02, componente 2; L.24): 11 px, 600, no acento, à direita do
/// rótulo, só quando a opção está diferente do padrão do pacote do perfil (<see cref="On"/>). O texto vem do .resx
/// (<c>Cfg.Changed</c>). Um tipo próprio para os testes acharem cada marca na tela e somarem as de uma seção.
/// </summary>
public class ChangedMark : TextBlock
{
    public static readonly DependencyProperty OnProperty = DependencyProperty.Register(
        nameof(On), typeof(bool), typeof(ChangedMark), new PropertyMetadata(false, OnOnChanged));

    public ChangedMark()
    {
        FontSize = 11;
        FontWeight = FontWeights.SemiBold;
        VerticalAlignment = VerticalAlignment.Center;
        Visibility = Visibility.Collapsed;
        SetResourceReference(ForegroundProperty, "AppAccHi");
        SetBinding(TextProperty, new Binding($"[{TextKey}]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
    }

    /// <summary>A chave do texto no .resx.</summary>
    public const string TextKey = "Cfg.Changed";

    /// <summary>A opção está alterada: a marca aparece.</summary>
    public bool On
    {
        get => (bool)GetValue(OnProperty);
        set => SetValue(OnProperty, value);
    }

    private static void OnOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ChangedMark)d).Visibility = e.NewValue is true ? Visibility.Visible : Visibility.Collapsed;
}
