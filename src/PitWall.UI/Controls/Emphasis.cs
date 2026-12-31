using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace PitWall.UI.Controls;

/// <summary>
/// Um pedaço de uma frase com destaque: o texto, se vai em negrito (600) e se vai no acento (o "alterada" das opções
/// guardadas do Mapa, L.24).
/// </summary>
public readonly record struct EmphasisPart(string Text, bool Bold, bool Accent = false);

/// <summary>
/// Frases com valores em destaque (docs/02, componente 16; a caixa Resultado do Radar, a barra do overlay, as opções
/// guardadas do Mapa): no .resx, o trecho em negrito vai entre "**", e cada idioma põe o destaque onde a frase pede.
/// O trecho entre "^^" vai no acento, em 600 (montado pelo código, não pelo .resx: o "alterada" de uma opção guardada).
/// <c>ui:Emphasis.Text</c> num TextBlock troca o texto pelos pedaços, com o negrito em SemiBold.
/// </summary>
public static class Emphasis
{
    private const string Marker = "**";

    /// <summary>A marca do trecho no acento.</summary>
    public const string AccentMarker = "^^";

    /// <summary>O <c>Tag</c> do trecho no acento (os testes contam os "alterada" de uma seção por ele).</summary>
    public const string AccentTag = "accent";

    /// <summary>O trecho no acento, para montar a frase ("Rotação (90°, ^^alterada^^)").</summary>
    public static string Accent(string text) => AccentMarker + text + AccentMarker;

    /// <summary>"O Radar aparece em **treino**." → ("O Radar aparece em ", não) ("treino", sim) (".", não).</summary>
    public static IReadOnlyList<EmphasisPart> Parse(string? text)
    {
        var parts = new List<EmphasisPart>();
        if (string.IsNullOrEmpty(text))
            return parts;
        var bold = false;
        foreach (var piece in text.Split(Marker))
        {
            var accent = false;
            foreach (var inner in piece.Split(AccentMarker))
            {
                if (inner.Length > 0)
                    parts.Add(new EmphasisPart(inner, bold, accent));
                accent = !accent;
            }
            bold = !bold;
        }
        return parts;
    }

    /// <summary>A frase sem as marcas (o nome para o leitor de tela e para os testes).</summary>
    public static string Plain(string? text) => string.IsNullOrEmpty(text)
        ? ""
        : text.Replace(Marker, "", StringComparison.Ordinal).Replace(AccentMarker, "", StringComparison.Ordinal);

    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(Emphasis), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject d) => (string?)d.GetValue(TextProperty);

    public static void SetText(DependencyObject d, string? value) => d.SetValue(TextProperty, value);

    /// <summary>Cor do trecho em negrito (nula = a do TextBlock): a barra do overlay põe o resto em <c>text-muted</c>.</summary>
    public static readonly DependencyProperty BoldForegroundProperty = DependencyProperty.RegisterAttached(
        "BoldForeground", typeof(Brush), typeof(Emphasis), new PropertyMetadata(null, OnTextChanged));

    public static Brush? GetBoldForeground(DependencyObject d) => (Brush?)d.GetValue(BoldForegroundProperty);

    public static void SetBoldForeground(DependencyObject d, Brush? value) => d.SetValue(BoldForegroundProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock block)
            return;
        block.Inlines.Clear();
        var boldBrush = GetBoldForeground(block);
        foreach (var part in Parse(GetText(block)))
        {
            var run = new Run(part.Text);
            if (part.Bold)
            {
                run.FontWeight = FontWeights.SemiBold;
                if (boldBrush is not null)
                    run.Foreground = boldBrush;
            }
            if (part.Accent)
            {
                // O "alterada" (11 px no acento, como o ChangedMark), dentro da frase.
                run.FontWeight = FontWeights.SemiBold;
                run.Tag = AccentTag;
                run.SetResourceReference(TextElement.ForegroundProperty, "AppAccHi");
            }
            block.Inlines.Add(run);
        }
    }
}
