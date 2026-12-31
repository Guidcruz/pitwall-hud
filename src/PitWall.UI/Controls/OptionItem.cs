using System.Windows;
using System.Windows.Controls;

namespace PitWall.UI.Controls;

/// <summary>
/// Linha de item com caixa + "?" (docs/02 §Componentes 2): caixa no acento, rótulo, exemplo em mono e o botão "?"
/// que abre a explicação embaixo. O conteúdo (o botão de formato, L.24) fica na mesma linha, antes do "?", e o
/// "alterada" (<see cref="IsChanged"/>) antes dele. Recurso ainda não feito não entra na tela (GR-020): fica no roadmap.
/// </summary>
public class OptionItem : HeaderedContentControl
{
    /// <summary>A opção está diferente do padrão do pacote do perfil: "alterada" no acento (docs/03 §9).</summary>
    public static readonly DependencyProperty IsChangedProperty = DependencyProperty.Register(
        nameof(IsChanged), typeof(bool), typeof(OptionItem), new PropertyMetadata(false));

    public bool IsChanged
    {
        get => (bool)GetValue(IsChangedProperty);
        set => SetValue(IsChangedProperty, value);
    }

    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked), typeof(bool), typeof(OptionItem),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty SampleProperty = DependencyProperty.Register(
        nameof(Sample), typeof(string), typeof(OptionItem), new PropertyMetadata(""));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(OptionItem), new PropertyMetadata(""));

    public static readonly DependencyProperty IsHelpOpenProperty = DependencyProperty.Register(
        nameof(IsHelpOpen), typeof(bool), typeof(OptionItem), new PropertyMetadata(false));

    /// <summary>Falso deixa só a caixa apagada (a opção não vale agora); o "?" continua abrindo para explicar.</summary>
    public static readonly DependencyProperty IsCheckEnabledProperty = DependencyProperty.Register(
        nameof(IsCheckEnabled), typeof(bool), typeof(OptionItem), new PropertyMetadata(true));

    static OptionItem()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(OptionItem), new FrameworkPropertyMetadata(typeof(OptionItem)));
    }

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public string Sample
    {
        get => (string)GetValue(SampleProperty);
        set => SetValue(SampleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public bool IsHelpOpen
    {
        get => (bool)GetValue(IsHelpOpenProperty);
        set => SetValue(IsHelpOpenProperty, value);
    }

    public bool IsCheckEnabled
    {
        get => (bool)GetValue(IsCheckEnabledProperty);
        set => SetValue(IsCheckEnabledProperty, value);
    }
}
