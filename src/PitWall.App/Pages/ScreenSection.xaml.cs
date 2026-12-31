using System.Windows;
using System.Windows.Controls;

namespace PitWall.App.Pages;

public partial class ScreenSection : UserControl
{
    /// <summary>A caixa da miniatura (410 px da disposição, 23 de cada lado e a borda), como no canvas.</summary>
    public const double ThumbBoxWidth = 458;

    /// <summary>O vão entre os cartões e a miniatura.</summary>
    public const double Gap = 24;

    /// <summary>
    /// A largura mínima dos cartões ao lado da miniatura: o "Na tela do jogo" com o selo "Predeterminado" e a nota em
    /// poucas linhas. Abaixo disso a seção vira uma coluna só.
    /// </summary>
    public const double CardsMinWidth = 260;

    /// <summary>A largura da seção a partir da qual a miniatura fica ao lado dos cartões (742 px).</summary>
    public const double WideMinWidth = CardsMinWidth + Gap + ThumbBoxWidth;

    private bool? _narrow;

    public ScreenSection()
    {
        InitializeComponent();
        // Relê as telas e a janela do jogo quando a seção aparece (um monitor pode ter entrado, o jogo pode ter mudado de tela).
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true && DataContext is SettingsPageViewModel settings)
                settings.Screens.Refresh();
        };
        // A largura da seção vem do painel, não do conteúdo: a troca de leiaute não muda a largura e não oscila.
        Root.SizeChanged += (_, e) => SetNarrow(e.NewSize.Width < WideMinWidth);
        SetNarrow(false);
    }

    /// <summary>A seção está numa coluna só (a 1280×720, a 1152×648 e na largura mínima da janela).</summary>
    public bool IsNarrow => _narrow == true;

    /// <summary>
    /// Duas colunas (a 1440×810 e a 1600×900): a escala à direita da frase "Agora", a miniatura à direita dos cartões e o
    /// botão à direita da frase do "Trazer todos", como no canvas. Uma coluna (a 1280×720, a 1152×648 e na largura mínima):
    /// tudo empilhado, com os cartões na largura toda e a miniatura embaixo deles, encolhendo se o painel tiver menos que a
    /// caixa.
    /// </summary>
    private void SetNarrow(bool narrow)
    {
        if (_narrow == narrow)
            return;
        _narrow = narrow;

        Grid.SetRow(ScaleNote, narrow ? 1 : 0);
        Grid.SetColumn(ScaleNote, narrow ? 2 : 3);
        ScaleNote.Margin = narrow ? new Thickness(0, 4, 0, 0) : new Thickness(16, 0, 0, 0);

        GapColumn.Width = new GridLength(narrow ? 0 : Gap);
        ThumbColumn.Width = new GridLength(narrow ? 0 : ThumbBoxWidth);
        Grid.SetRow(ThumbBox, narrow ? 1 : 0);
        Grid.SetColumn(ThumbBox, narrow ? 0 : 2);
        ThumbBox.Margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(0);

        DockPanel.SetDock(BringAllButton, narrow ? Dock.Bottom : Dock.Right);
        BringAllButton.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        BringAllButton.Margin = narrow ? new Thickness(0, 12, 0, 0) : new Thickness(20, 0, 0, 0);
    }
}
