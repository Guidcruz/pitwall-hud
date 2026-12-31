using System.Windows;
using System.Windows.Controls;

namespace PitWall.UI.Controls;

/// <summary>
/// Grupo recolhível (docs/02 §Componentes 1): cabeçalho de 52 px com seta no acento (gira 90° aberto), título em
/// Barlow Condensed e um resumo à direita ("3 de 5 ativas"). O conteúdo some quando fechado.
/// </summary>
public class CollapsibleGroup : HeaderedContentControl
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(CollapsibleGroup),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty SummaryProperty = DependencyProperty.Register(
        nameof(Summary), typeof(string), typeof(CollapsibleGroup), new PropertyMetadata(""));

    static CollapsibleGroup()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(CollapsibleGroup), new FrameworkPropertyMetadata(typeof(CollapsibleGroup)));
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string Summary
    {
        get => (string)GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }
}
