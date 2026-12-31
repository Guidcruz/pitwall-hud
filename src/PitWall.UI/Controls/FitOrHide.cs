using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PitWall.UI.Controls;

/// <summary>
/// Um texto de uma linha que só aparece inteiro: se não cabe no espaço que sobrou, fica invisível (o lugar continua o
/// mesmo), sem "…". Para um texto que repete o que está inteiro em outro lugar, como o resumo da seção no cabeçalho, que
/// o trilho de seções mostra completo (docs/03 §9). Uso: <c>ui:FitOrHide.Text="{Binding CurrentSummary}"</c> num
/// TextBlock que ocupa o espaço que sobra.
/// </summary>
public static class FitOrHide
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(FitOrHide), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject d) => (string?)d.GetValue(TextProperty);

    public static void SetText(DependencyObject d, string? value) => d.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text)
            return;
        text.SizeChanged -= OnSizeChanged;
        text.SizeChanged += OnSizeChanged;
        // Com "…" o texto fica com a largura que sobrou (sem, ele ficaria com a dele e seria só recortado): é essa que
        // diz se ele cabe, e ela muda quando o espaço muda.
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Text = e.NewValue as string ?? "";
        Update(text);
    }

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => Update((TextBlock)sender);

    /// <summary>Mostra ou esconde pelo tamanho de agora.</summary>
    private static void Update(TextBlock text) =>
        text.Visibility = Fits(text) ? Visibility.Visible : Visibility.Hidden;

    /// <summary>A largura do texto numa linha cabe na que ele tem.</summary>
    public static bool Fits(TextBlock text)
    {
        if (string.IsNullOrEmpty(text.Text))
            return true;
        var formatted = new FormattedText(text.Text, CultureInfo.CurrentUICulture, text.FlowDirection,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.White,
            null, TextOptions.GetTextFormattingMode(text), VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return formatted.WidthIncludingTrailingWhitespace <= text.ActualWidth + 0.5;
    }
}
