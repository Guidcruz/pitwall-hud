using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace PitWall.App.Tests;

/// <summary>
/// A medida sem janela das telas do redesenho (L.21 a L.23): a área que a janela dá à tela, o leiaute fora da tela (sem
/// HWND, nada aparece) e a procura de texto cortado. Usada pelas telas de configurar (L.22), pelas Configurações e pelo
/// passo 4 da introdução (L.23).
/// </summary>
internal static class LayoutProbe
{
    /// <summary>Folga para o arredondamento do layout (UseLayoutRounding) e o negrito que a medida do texto não vê.</summary>
    public const double Slack = 1;

    /// <summary>A moldura do Windows em volta da área de uma janela (no Windows 11 a 100 %: 8, 31, 8 e 8 px).</summary>
    public static Thickness Frame()
    {
        var nonClient = SystemParameters.WindowNonClientFrameThickness;
        var resize = SystemParameters.WindowResizeBorderThickness;
        return new Thickness(nonClient.Left + resize.Left, nonClient.Top + resize.Top,
            nonClient.Right + resize.Right, nonClient.Bottom + resize.Bottom);
    }

    /// <summary>O que a janela passa para a tela (estilo AppWindow): a cor e a fonte do texto, o modo de desenho do texto.</summary>
    public static Border Host(FrameworkElement child, double width, double height)
    {
        var app = Application.Current.Resources;
        var host = new Border { Width = width, Height = height, Child = child };
        host.SetResourceReference(TextElement.ForegroundProperty, "Text");
        TextElement.SetFontFamily(host, (FontFamily)app["FontUi"]);
        TextElement.SetFontSize(host, 15);
        TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
        host.UseLayoutRounding = true;
        return host;
    }

    public static void Layout(FrameworkElement host, double width, double height)
    {
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
    }

    /// <summary>
    /// Textos cortados dentro de <paramref name="root"/>: numa linha, mais largos que o espaço; com quebra, mais altos. Só os
    /// que aparecem (nenhum ancestral recolhido); a prévia fica de fora (o overlay de exemplo tem os testes dele).
    /// </summary>
    public static IEnumerable<string> Cuts(FrameworkElement root, string where)
    {
        // Um elemento que recebeu do pai menos do que pedia é desenhado inteiro e recortado no espaço que sobrou: o
        // ActualWidth e o DesiredSize não mostram o corte; o recorte do layout (GetLayoutClip), menor que ele, mostra.
        foreach (var element in Descendants<FrameworkElement>(root))
        {
            if (!Shown(element, root))
                continue;
            if (LayoutInformation.GetLayoutClip(element)?.Bounds is { IsEmpty: false } clip
                && (clip.Width + Slack < element.RenderSize.Width || clip.Height + Slack < element.RenderSize.Height))
            {
                var what = element is TextBlock t ? $"texto \"{t.Text}\"" : element.GetType().Name;
                yield return $"{where}: {what} cortado ({element.RenderSize.Width:0}×{element.RenderSize.Height:0} px em " +
                             $"{clip.Width:0}×{clip.Height:0}; em {Parents(element)})";
            }
            else if (element is TextBlock { TextTrimming: not TextTrimming.None, TextWrapping: TextWrapping.NoWrap } text
                     && !string.IsNullOrEmpty(text.Text) && Natural(text) > text.ActualWidth + Slack)
            {
                yield return $"{where}: texto com \"…\" \"{text.Text}\" ({Natural(text):0} px em {text.ActualWidth:0})";
            }
        }
    }

    /// <summary>"Border 47×20 < WrapPanel 300×20 < …": onde o texto está, para achar o corte.</summary>
    public static string Parents(FrameworkElement element)
    {
        var chain = new List<string>();
        DependencyObject? node = VisualTreeHelper.GetParent(element);
        while (node is FrameworkElement parent && chain.Count < 4)
        {
            chain.Add($"{parent.GetType().Name} {parent.ActualWidth:0}×{parent.ActualHeight:0}");
            node = VisualTreeHelper.GetParent(parent);
        }
        return string.Join(" < ", chain);
    }

    public static bool Shown(FrameworkElement element, FrameworkElement root)
    {
        if (element.ActualWidth <= 0)
            return false;
        DependencyObject? node = element;
        while (node is not null && node != root)
        {
            if (node is UIElement { Visibility: not Visibility.Visible })
                return false;
            if (node is FrameworkElement { Name: "PreviewBox" })
                return false;
            node = VisualTreeHelper.GetParent(node);
        }
        return true;
    }

    /// <summary>A largura que o texto pede numa linha.</summary>
    public static double Natural(TextBlock text)
    {
        var formatted = new FormattedText(text.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.White,
            null, TextOptions.GetTextFormattingMode(text), VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return formatted.WidthIncludingTrailingWhitespace + text.Padding.Left + text.Padding.Right;
    }

    /// <summary>
    /// Os resumos do trilho de seções (componente 14), cada um numa linha, inteiro e sem "…"; devolve a largura do mais
    /// largo.
    /// </summary>
    public static double CheckRailSummaries(DependencyObject rail, List<string> problems)
    {
        var widest = 0.0;
        foreach (var summary in Descendants<TextBlock>(rail).Where(t => t.Name == "SectionSummary"))
        {
            var room = LayoutInformation.GetLayoutSlot(summary).Width - summary.Margin.Left - summary.Margin.Right;
            var natural = Natural(summary);
            widest = Math.Max(widest, natural);
            if (natural > room + Slack || summary.TextWrapping != TextWrapping.NoWrap)
                problems.Add($"resumo do trilho fora de uma linha: \"{summary.Text}\" ({natural:0} px em {room:0})");
        }
        return widest;
    }

    public static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;
            foreach (var inner in Descendants<T>(child))
                yield return inner;
        }
    }
}
