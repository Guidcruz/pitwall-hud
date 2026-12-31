using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PitWall.App.Tests;

/// <summary>
/// A pílula do status do jogo na barra de cima (L.25): no tema claro ela ficava escura, com o texto quase invisível ("Aguardando
/// o jogo…" em <c>text-2</c> claro sobre o <c>neutralChipBg</c> fixo, escuro). Agora as cores vêm do tema, nos dois temas e nos
/// três estados, com o texto legível (contraste de pelo menos 4,5:1, o mínimo do WCAG AA para texto de 13 px). Sem janela: o
/// tema de cada caso fica num contêiner por cima do tema do app.
/// </summary>
[Collection("Loc")]
public class GameStatusPillTests
{
    private const double MinContrast = Wcag.Text;

    public sealed class Status
    {
        public GameStatus GameStatus { get; init; }
        public string GameStatusText { get; init; } = "";
    }

    [Theory]
    [InlineData("Dark", GameStatus.Waiting, "ChipBg", "ChipBd", "Text2", "TextMuted")]
    [InlineData("Dark", GameStatus.Connected, "ChipSuccessBg", "ChipSuccessBd", "SuccessText", "SuccessText")]
    [InlineData("Dark", GameStatus.Replay, "ChipBg", "ChipBd", "InfoText", "InfoText")]
    [InlineData("Light", GameStatus.Waiting, "ChipBg", "ChipBd", "Text2", "TextMuted")]
    [InlineData("Light", GameStatus.Connected, "ChipSuccessBg", "ChipSuccessBd", "SuccessText", "SuccessText")]
    [InlineData("Light", GameStatus.Replay, "ChipBg", "ChipBd", "InfoText", "InfoText")]
    public void The_pill_takes_its_colors_from_the_theme_and_the_text_is_readable(string theme, GameStatus status, string background,
        string border, string text, string dot)
    {
        var (paint, expected) = WpfHost.Run(() =>
        {
            var dictionary = Theme(theme);
            return (Paint(dictionary, status), new PillColors(
                ColorOf(dictionary, background), ColorOf(dictionary, border), ColorOf(dictionary, text), ColorOf(dictionary, dot)));
        });

        paint.Should().Be(expected, $"no tema {theme}, \"{status}\" usa {background}, {border}, {text} e {dot} do tema");
        Contrast(paint.Text, paint.Background).Should().BeGreaterThanOrEqualTo(MinContrast,
            $"o texto da pílula precisa ser legível no tema {theme} ({status})");
    }

    [Fact]
    public void The_light_pill_is_not_the_dark_one()
    {
        // As cores mudam com o tema: o mesmo estado no claro e no escuro não pinta igual (antes, o fundo era o mesmo nos dois).
        var (dark, light) = WpfHost.Run(() => (Paint(Theme("Dark"), GameStatus.Waiting), Paint(Theme("Light"), GameStatus.Waiting)));
        light.Background.Should().NotBe(dark.Background);
        light.Text.Should().NotBe(dark.Text);
    }

    [Fact]
    public void The_contrast_check_catches_the_old_light_pill()
    {
        // Prova do teste: o "Aguardando o jogo…" de antes no tema claro, text-2 claro (#2C313A) sobre o neutralChipBg (#262B35).
        Contrast(Color.FromRgb(0x2C, 0x31, 0x3A), Color.FromRgb(0x26, 0x2B, 0x35)).Should().BeLessThan(MinContrast);
    }

    private sealed record PillColors(Color Background, Color Border, Color Text, Color Dot);

    private static ResourceDictionary Theme(string name) =>
        new() { Source = new Uri($"pack://application:,,,/PitWall.UI;component/Theme/Themes/{name}.xaml", UriKind.Absolute) };

    private static Color ColorOf(ResourceDictionary dictionary, string key) => ((SolidColorBrush)dictionary[key]).Color;

    private static PillColors Paint(ResourceDictionary theme, GameStatus status)
    {
        var pill = new GameStatusPill { DataContext = new Status { GameStatus = status, GameStatusText = "Aguardando o jogo…" } };
        var host = new Border { Resources = theme, Child = pill };
        LayoutProbe.Layout(host, 400, 56);
        var border = (Border)pill.FindName("Pill");
        var text = (TextBlock)pill.FindName("StatusText");
        var dot = (Ellipse)pill.FindName("Dot");
        var colors = new PillColors(Solid(border.Background), Solid(border.BorderBrush), Solid(text.Foreground), Solid(dot.Fill));
        host.Child = null;
        return colors;
    }

    private static Color Solid(Brush brush) => ((SolidColorBrush)brush).Color;

    private static double Contrast(Color a, Color b) => Wcag.Contrast(a, b);
}
