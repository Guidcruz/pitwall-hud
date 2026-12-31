using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Overlays.Common;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Relative;

/// <summary>Uma linha do Relative, com valores já formatados e cores escolhidas pelo ViewModel.</summary>
public sealed partial class RelativeRowItem(int carIdx) : ObservableObject, IRatingRow
{
    public int CarIdx { get; } = carIdx;

    [ObservableProperty] private RelativeLayout? _layout;
    [ObservableProperty] private double _rowHeight;
    [ObservableProperty] private double _rowOpacity = 1;
    [ObservableProperty] private Brush _rowBackground = Brushes.Transparent;
    [ObservableProperty] private Brush _rowBorder = Brushes.Transparent;
    [ObservableProperty] private Brush _classColor = Brushes.Gray;
    [ObservableProperty] private Brush _textColor = Brushes.White;
    [ObservableProperty] private Brush _gapColor = Brushes.White;

    [ObservableProperty] private string _position = "";
    [ObservableProperty] private string _number = "";
    [ObservableProperty] private Brush _numberBackground = Brushes.Gray;
    [ObservableProperty] private Brush _numberForeground = Brushes.Black;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _inPit;
    [ObservableProperty] private string _gap = "";

    [ObservableProperty] private string _license = "";
    [ObservableProperty] private Brush _licenseBackground = Brushes.DimGray;
    [ObservableProperty] private Brush _licenseForeground = Brushes.White;
    [ObservableProperty] private Brush _licenseTextColor = Brushes.White;
    [ObservableProperty] private string _iRating = "";
    [ObservableProperty] private string _iRatingDelta = "";
    [ObservableProperty] private Brush _iRatingDeltaForeground = Brushes.Gray;

    public RatingTexts RatingTexts { get; } = new();

    // Textos guardados até o valor mudar (L.8).
    internal Core.Formatting.CachedText<int> PositionText { get; } = new();
    internal Core.Formatting.CachedText<(string Name, string? Team, bool TeamRace, NameFormat Format, TeamNameMode Mode)> NameText { get; } = new();
}

/// <summary>
/// Linha do Relative (mockup Relative.dc.html): faixa da cor da classe · P na classe · número · nome (+ selo PIT) ·
/// pílula iR/Lic · gap. Cores por volta no texto; carros no pit esmaecidos.
/// </summary>
public sealed class RelativeRowView : Border
{
    private const double Em = StandingsCells.Em;
    private RelativeLayout? _builtFor;
    private RelativeRowItem? _row;

    public RelativeRowView()
    {
        BorderThickness = new Thickness(1);
        SetBinding(BackgroundProperty, new Binding(nameof(RelativeRowItem.RowBackground)));
        SetBinding(BorderBrushProperty, new Binding(nameof(RelativeRowItem.RowBorder)));
        SetBinding(HeightProperty, new Binding(nameof(RelativeRowItem.RowHeight)));
        SetBinding(OpacityProperty, new Binding(nameof(RelativeRowItem.RowOpacity)));
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != DataContextProperty)
            return;
        if (_row is not null)
            _row.PropertyChanged -= OnRowChanged;
        _row = e.NewValue as RelativeRowItem;
        if (_row is not null)
            _row.PropertyChanged += OnRowChanged;
        Rebuild();
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RelativeRowItem.Layout))
            Rebuild();
    }

    private void Rebuild()
    {
        if (_row?.Layout is not { } layout || ReferenceEquals(layout, _builtFor))
            return;
        _builtFor = layout;

        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var stripe = new Border { Width = RelativeLayout.StripeEm * Em, Margin = new Thickness(-1, -1, 0, -1) };
        stripe.SetBinding(Border.BackgroundProperty, new Binding(nameof(RelativeRowItem.ClassColor)));
        panel.Children.Add(stripe);

        foreach (var spec in layout.Columns)
        {
            var cell = Cell(spec.Key, layout);
            cell.VerticalAlignment = VerticalAlignment.Center;
            // A largura na caixa em volta, para o conteúdo centralizado não encostar à esquerda (como no Standings).
            panel.Children.Add(new Border
            {
                Width = spec.WidthEm * Em,
                Margin = new Thickness(RelativeLayout.GapEm * Em, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = cell,
            });
        }
        panel.Margin = new Thickness(0, 0, RelativeLayout.PaddingRightEm * Em, 0);
        Child = panel;
    }

    private static FrameworkElement Cell(string key, RelativeLayout layout) => key switch
    {
        RelativeColumn.Position => StandingsCells.Text(nameof(RelativeRowItem.Position), bold: true,
            foreground: nameof(RelativeRowItem.TextColor)),
        RelativeColumn.Number => StandingsCells.Number(),
        RelativeColumn.Name => NameCell(),
        RelativeColumn.Rating => StandingsCells.RatingPill(layout.Rating),
        // O gap em destaque (PAD-REL-2): maior que o resto da linha, em negrito, na cor do texto (ou na da volta).
        RelativeColumn.Gap => StandingsCells.Text(nameof(RelativeRowItem.Gap), size: RelativeLayout.GapFontEm, bold: true,
            foreground: nameof(RelativeRowItem.GapColor)),
        _ => new FrameworkElement(),
    };

    /// <summary>Nome + selo PIT dentro da mesma coluna (docs/04 §2).</summary>
    private static FrameworkElement NameCell()
    {
        var panel = new DockPanel { LastChildFill = true };
        var pit = StandingsCells.Badge("[Std.Col.Pit]", null, null, size: 0.8,
            fixedBackground: StandingsCells.Brush(0x5A6170), fixedForeground: Brushes.White);
        var pitText = (TextBlock)((Border)pit.Children[0]).Child;
        pitText.SetBinding(TextBlock.TextProperty, new Binding("[Std.Col.Pit]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
        pitText.Typography.Capitals = FontCapitals.AllSmallCaps;
        pit.Margin = new Thickness(0.4 * Em, 0, 0, 0);
        pit.VerticalAlignment = VerticalAlignment.Center;
        pit.SetBinding(VisibilityProperty, new Binding(nameof(RelativeRowItem.InPit))
        { Converter = new BooleanToVisibilityConverter() });
        DockPanel.SetDock(pit, Dock.Right);
        panel.Children.Add(pit);

        var name = StandingsCells.Text(nameof(RelativeRowItem.Name), size: 1.05, foreground: nameof(RelativeRowItem.TextColor),
            mono: false);
        name.FontWeight = FontWeights.SemiBold;
        name.TextAlignment = TextAlignment.Left;
        name.VerticalAlignment = VerticalAlignment.Center;
        panel.Children.Add(name);
        return panel;
    }
}

/// <summary>Cabeçalho de colunas do Relative (opcional): mesmas larguras das linhas.</summary>
public sealed class RelativeHeaderView : Border
{
    private const double Em = StandingsCells.Em;

    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout), typeof(RelativeLayout), typeof(RelativeHeaderView),
        new PropertyMetadata(null, (d, _) => ((RelativeHeaderView)d).Rebuild()));

    public RelativeLayout? Layout
    {
        get => (RelativeLayout?)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    private void Rebuild()
    {
        if (Layout is not { } layout)
            return;
        Padding = new Thickness(0, 0.3 * Em, 0, 0.3 * Em);
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(RelativeLayout.StripeEm * Em + 1, 0, 0, 0) };
        foreach (var spec in layout.Columns)
        {
            var text = new TextBlock
            {
                Width = spec.WidthEm * Em,
                Margin = new Thickness(RelativeLayout.GapEm * Em, 0, 0, 0),
                FontSize = 0.8 * Em,
                Foreground = StandingsCells.Brush(0x9AA1AD),
                TextAlignment = spec.Key == RelativeColumn.Name ? TextAlignment.Left : TextAlignment.Center,
                Typography = { Capitals = FontCapitals.AllSmallCaps },
            };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "FontUi");
            if (spec.HeaderKey is { } key)
                text.SetBinding(TextBlock.TextProperty, new Binding($"[{key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
            panel.Children.Add(text);
        }
        Child = panel;
    }
}
