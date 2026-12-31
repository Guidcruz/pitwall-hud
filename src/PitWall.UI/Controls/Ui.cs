using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PitWall.UI.Controls;

/// <summary>Propriedades anexadas usadas pelos estilos do app (docs/02 §Componentes).</summary>
public static class Ui
{
    /// <summary>Texto de apoio de uma linha de opção (embaixo do rótulo, em cinza).</summary>
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.RegisterAttached(
        "Description", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(null));

    public static string? GetDescription(DependencyObject d) => (string?)d.GetValue(DescriptionProperty);

    public static void SetDescription(DependencyObject d, string? value) => d.SetValue(DescriptionProperty, value);

    /// <summary>
    /// Ícone de traço (24×24, estilo Lucide; docs/02 §Ícones) dos itens da navegação e do trilho: o estilo desenha a 18 px,
    /// em <c>text-muted</c>, e no acento no item ativo (componentes 10 e 15).
    /// </summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(Geometry), typeof(Ui), new FrameworkPropertyMetadata(null));

    public static Geometry? GetIcon(DependencyObject d) => (Geometry?)d.GetValue(IconProperty);

    public static void SetIcon(DependencyObject d, Geometry? value) => d.SetValue(IconProperty, value);

    /// <summary>Um estado do desenho que não é o IsChecked: o título da seção recolhível no acento.</summary>
    public static readonly DependencyProperty FilledProperty = DependencyProperty.RegisterAttached(
        "Filled", typeof(bool), typeof(Ui), new FrameworkPropertyMetadata(false));

    public static bool GetFilled(DependencyObject d) => (bool)d.GetValue(FilledProperty);

    public static void SetFilled(DependencyObject d, bool value) => d.SetValue(FilledProperty, value);

    /// <summary>
    /// A opção de uma linha com rótulo e pílulas está diferente do padrão do pacote (L.24): o estilo põe o "alterada"
    /// (<see cref="ChangedMark"/>) ao lado do rótulo.
    /// </summary>
    public static readonly DependencyProperty IsChangedProperty = DependencyProperty.RegisterAttached(
        "IsChanged", typeof(bool), typeof(Ui), new FrameworkPropertyMetadata(false));

    public static bool GetIsChanged(DependencyObject d) => (bool)d.GetValue(IsChangedProperty);

    public static void SetIsChanged(DependencyObject d, bool value) => d.SetValue(IsChangedProperty, value);

    /// <summary>
    /// Pílula de verdade: raio = metade da altura. O WPF desenha um raio maior que isso (o "999" do CSS) como elipse.
    /// </summary>
    public static readonly DependencyProperty PillProperty = DependencyProperty.RegisterAttached(
        "Pill", typeof(bool), typeof(Ui), new PropertyMetadata(false, OnPillChanged));

    public static bool GetPill(DependencyObject d) => (bool)d.GetValue(PillProperty);

    public static void SetPill(DependencyObject d, bool value) => d.SetValue(PillProperty, value);

    private static void OnPillChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Border border)
            return;
        border.SizeChanged -= OnPillSizeChanged;
        if (e.NewValue is true)
        {
            border.SizeChanged += OnPillSizeChanged;
            border.CornerRadius = new CornerRadius(border.ActualHeight / 2);
        }
    }

    private static void OnPillSizeChanged(object sender, SizeChangedEventArgs e) =>
        ((Border)sender).CornerRadius = new CornerRadius(e.NewSize.Height / 2);
}
