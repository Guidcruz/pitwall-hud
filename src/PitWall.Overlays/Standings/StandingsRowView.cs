using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using PitWall.Core.Tracking;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Standings;

/// <summary>
/// Linha do Standings montada a partir do <see cref="StandingsLayout"/>: uma célula por coluna, na ordem e na largura
/// do layout (iguais às do cabeçalho). As células são criadas uma vez por layout e ligadas ao <see cref="RowItem"/>.
/// </summary>
public sealed class StandingsRowView : Border
{
    private const double Em = StandingsCells.Em;
    private StandingsLayout? _builtFor;
    private RowItem? _row;

    public StandingsRowView()
    {
        BorderThickness = new Thickness(1);
        SetBinding(BackgroundProperty, new Binding(nameof(RowItem.RowBackground)));
        SetBinding(BorderBrushProperty, new Binding(nameof(RowItem.RowBorder)));
        DataContextChanged += (_, _) => Rebuild();
    }

    /// <summary>Reconstrói as células quando o layout (colunas/formatos) muda.</summary>
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != DataContextProperty)
            return;
        if (_row is not null)
            _row.PropertyChanged -= OnRowChanged;
        _row = e.NewValue as RowItem;
        if (_row is not null)
            _row.PropertyChanged += OnRowChanged;
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RowItem.Layout))
            Rebuild();
    }

    private void Rebuild()
    {
        if (DataContext is not RowItem { Layout: { } layout } || ReferenceEquals(layout, _builtFor))
            return;
        _builtFor = layout;
        Height = layout.RowHeightEm * Em;
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(StandingsLayout.PaddingEm * Em - 1, 0, StandingsLayout.PaddingEm * Em - 1, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        for (var i = 0; i < layout.Columns.Count; i++)
        {
            var spec = layout.Columns[i];
            var cell = StandingsCells.Create(spec.Key, layout.Settings);
            cell.VerticalAlignment = VerticalAlignment.Center;
            // A largura fica na caixa em volta: um StackPanel com largura fixa encosta o conteúdo à esquerda e o
            // logo do carro e o pneu saíam do centro do cabeçalho.
            panel.Children.Add(new Border
            {
                Width = spec.WidthEm * Em,
                Margin = new Thickness(i == 0 ? 0 : StandingsLayout.GapEm * Em, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = cell,
            });
        }
        Child = panel;
    }
}

/// <summary>Cabeçalho de colunas: mesmo layout da linha, texto 0,8 em maiúsculo, o degrau do rótulo (docs/02).</summary>
public sealed class StandingsHeaderView : Border
{
    private const double Em = StandingsCells.Em;

    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout), typeof(StandingsLayout), typeof(StandingsHeaderView),
        new PropertyMetadata(null, (d, _) => ((StandingsHeaderView)d).Rebuild()));

    public StandingsLayout? Layout
    {
        get => (StandingsLayout?)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    private void Rebuild()
    {
        if (Layout is not { } layout)
            return;
        Padding = new Thickness(0, 0.35 * Em, 0, 0.35 * Em);
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(StandingsLayout.PaddingEm * Em, 0, StandingsLayout.PaddingEm * Em, 0),
        };
        for (var i = 0; i < layout.Columns.Count; i++)
        {
            var spec = layout.Columns[i];
            var text = new TextBlock
            {
                Width = spec.WidthEm * Em,
                Margin = new Thickness(i == 0 ? 0 : StandingsLayout.GapEm * Em, 0, 0, 0),
                FontSize = 0.8 * Em,
                Foreground = StandingsCells.Brush(0x9AA1AD),
                TextAlignment = spec.Key == StandingsColumn.Name ? TextAlignment.Left : TextAlignment.Center,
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

/// <summary>Fábrica das células (medidas e cores do mockup Standings.dc.html).</summary>
internal static class StandingsCells
{
    /// <summary>Base dos overlays: 13 px (docs/02); a escala vem da janela.</summary>
    public const double Em = 13;

    /// <summary>Largura da área da logo: as logos são, em geral, mais largas que altas (marcas por extenso).</summary>
    internal const double LogoWidthEm = 2.6;

    public static FrameworkElement Create(string key, StandingsSettings s) => key switch
    {
        StandingsCell.ClassPosition => Text(nameof(RowItem.ClassPosition), bold: true, foreground: nameof(RowItem.HighlightForeground)),
        StandingsColumn.Status => Status(),
        StandingsColumn.Overall => Text(nameof(RowItem.Overall), color: 0x9AA1AD),
        StandingsColumn.Number => Number(),
        StandingsColumn.Flag => Flag(),
        StandingsColumn.Name => Name(),
        StandingsColumn.Car => Car(s.Car),
        StandingsCell.RatingCombined => RatingPill(s),
        StandingsCell.License => s.License == LicenseFormat.SafetyRatingOnly
            ? Text(nameof(RowItem.License), size: 0.9, bold: true, foreground: nameof(RowItem.LicenseTextColor))
            : Badge(nameof(RowItem.License), nameof(RowItem.LicenseBackground), nameof(RowItem.LicenseForeground)),
        StandingsCell.IRating => Text(nameof(RowItem.IRating), color: 0xC9CED6),
        StandingsCell.IRatingDelta => Text(nameof(RowItem.IRatingDelta), bold: true, foreground: nameof(RowItem.IRatingDeltaForeground)),
        StandingsColumn.Gained => Text(nameof(RowItem.Gained), size: 0.9, foreground: nameof(RowItem.GainedForeground)),
        StandingsColumn.Pit => Badge(nameof(RowItem.Pit), nameof(RowItem.PitBackground), nameof(RowItem.PitForeground)),
        StandingsColumn.Tire => Tire(s.Tire),
        StandingsColumn.Stint => Text(nameof(RowItem.Stint), foreground: nameof(RowItem.StintForeground)),
        StandingsColumn.Last => Text(nameof(RowItem.LastLap)),
        StandingsColumn.Best => Text(nameof(RowItem.BestLap), foreground: nameof(RowItem.BestLapForeground)),
        StandingsColumn.Gap => Text(nameof(RowItem.Gap), foreground: nameof(RowItem.HighlightForeground)),
        StandingsColumn.Interval => Text(nameof(RowItem.Interval), color: 0xC9CED6),
        _ => new FrameworkElement(),
    };

    public static SolidColorBrush Brush(uint rgb, byte alpha = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    private static readonly Dictionary<uint, SolidColorBrush> ClassBrushes = new();

    /// <summary>Cor da classe (cinza se o jogo não informar), em cache: uma por classe.</summary>
    public static SolidColorBrush ClassBrush(Core.Model.CarClass cls)
    {
        var rgb = cls.Color ?? 0x9AA1AD;
        if (!ClassBrushes.TryGetValue(rgb, out var brush))
            ClassBrushes[rgb] = brush = Brush(rgb);
        return brush;
    }

    internal static TextBlock Text(string path, double size = 1, bool bold = false, uint? color = null,
        string? foreground = null, bool mono = true)
    {
        var t = new TextBlock
        {
            FontSize = size * Em,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Medium,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = color is { } c ? Brush(c) : Brush(0xE8EAEE),
        };
        t.SetResourceReference(TextBlock.FontFamilyProperty, mono ? "FontMono" : "FontUi");
        t.SetBinding(TextBlock.TextProperty, new Binding(path));
        if (foreground is not null)
            t.SetBinding(TextBlock.ForegroundProperty, new Binding(foreground));
        return t;
    }

    /// <summary>Selo pequeno (licença, PIT, sigla do carro): cores ligadas à linha ou fixas.</summary>
    internal static Grid Badge(string text, string? background, string? foreground, double size = 0.8,
        Brush? fixedBackground = null, Brush? fixedForeground = null)
    {
        var t = Text(text, size: size, bold: true, foreground: foreground);
        if (fixedForeground is not null)
            t.Foreground = fixedForeground;
        var border = new Border
        {
            Child = t,
            Padding = new Thickness(0.4 * Em, 0.1 * Em, 0.4 * Em, 0.1 * Em),
            CornerRadius = new CornerRadius(0.25 * Em),
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = fixedBackground,
        };
        if (background is not null)
            border.SetBinding(Border.BackgroundProperty, new Binding(background));
        return new Grid { Children = { border } };
    }

    internal static FrameworkElement Number()
    {
        var border = new Border
        {
            Child = Text(nameof(RowItem.Number), size: 0.9, bold: true, foreground: nameof(RowItem.NumberForeground)),
            Height = 1.45 * Em,
            CornerRadius = new CornerRadius(0.25 * Em),
        };
        border.SetBinding(Border.BackgroundProperty, new Binding(nameof(RowItem.NumberBackground)));
        return border;
    }

    private static FrameworkElement Name()
    {
        var t = Text(nameof(RowItem.Name), size: 1.05, foreground: nameof(RowItem.HighlightForeground), mono: false);
        t.FontWeight = FontWeights.SemiBold;
        t.TextAlignment = TextAlignment.Left;
        return t;
    }

    /// <summary>Bandeira do país (imagem embutida); sem ela, o código de 3 letras.</summary>
    private static FrameworkElement Flag()
    {
        var cell = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var image = new Image { Height = 0.95 * Em, Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
        image.SetBinding(Image.SourceProperty, nameof(RowItem.Flag));
        image.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.FlagVisibility));
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var code = Text(nameof(RowItem.Country), size: 0.8, color: 0xB6BCC7);
        code.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.CountryVisibility));
        cell.Children.Add(image);
        cell.Children.Add(code);
        return cell;
    }

    /// <summary>
    /// Logo do fabricante (imagem embutida, docs/02 §Ícones); sem logo conhecida, quadrado tracejado com as iniciais.
    /// </summary>
    private static FrameworkElement Car(CarFormat format)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (format is CarFormat.Logo or CarFormat.LogoModel)
        {
            var box = new Grid { Width = LogoWidthEm * Em, Height = 1.55 * Em };
            var image = new Image { MaxHeight = 1.25 * Em, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            image.SetBinding(Image.SourceProperty, nameof(RowItem.CarLogo));
            image.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.CarLogoVisibility));
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            box.Children.Add(image);

            var size = 1.55 * Em;
            var logo = new Grid { Width = size, Height = size };
            logo.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.CarMonogramVisibility));
            logo.Children.Add(new Rectangle
            {
                RadiusX = 0.3 * Em,
                RadiusY = 0.3 * Em,
                Fill = Brush(0x2C323D),
                Stroke = Brush(0xFFFFFF, 0x66),
                StrokeDashArray = [2, 2],
            });
            var mono = Text(nameof(RowItem.CarMonogram), size: 0.62, bold: true, color: 0xC9CED6);
            mono.VerticalAlignment = VerticalAlignment.Center;
            logo.Children.Add(mono);
            box.Children.Add(logo);
            panel.Children.Add(box);
        }
        if (format != CarFormat.Logo)
        {
            FrameworkElement text = format == CarFormat.Abbreviation
                ? Badge(nameof(RowItem.CarText), null, null, fixedBackground: Brush(0x2C323D), fixedForeground: Brush(0xE8EAEE))
                : Text(nameof(RowItem.CarText), size: 0.95, color: 0xC9CED6, mono: false);
            text.Margin = new Thickness(format == CarFormat.LogoModel ? 0.4 * Em : 0, 0, 0, 0);
            text.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(text);
        }
        return panel;
    }

    /// <summary>Pílula Lic · iR · ±iR na cor da licença; ±iR num selo escuro de largura mínima (docs/02).</summary>
    internal static FrameworkElement RatingPill(StandingsSettings s)
    {
        var c = s.Columns;
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        void Add(FrameworkElement element)
        {
            if (panel.Children.Count > 0)
            {
                var dot = new TextBlock { Text = "·", Opacity = 0.55, Margin = new Thickness(0.3 * Em, 0, 0.3 * Em, 0) };
                dot.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(RowItem.LicenseForeground)));
                panel.Children.Add(dot);
            }
            panel.Children.Add(element);
        }
        if (c.License)
            Add(Text(nameof(RowItem.License), bold: true, foreground: nameof(RowItem.LicenseForeground)));
        if (c.IRating)
            Add(Text(nameof(RowItem.IRating), bold: true, foreground: nameof(RowItem.LicenseForeground)));
        if (c.IRatingDelta)
        {
            var delta = Text(nameof(RowItem.IRatingDelta), bold: true, foreground: nameof(RowItem.IRatingDeltaForeground));
            Add(new Border
            {
                Child = delta,
                MinWidth = 2.2 * Em,
                Padding = new Thickness(0.3 * Em, 0, 0.3 * Em, 0),
                CornerRadius = new CornerRadius(0.25 * Em),
                Background = Brush(0x080A0E, 0x8C),
            });
        }
        foreach (var child in panel.Children)
            if ((child as TextBlock ?? (child as Border)?.Child as TextBlock) is { } text)
                text.FontSize = 0.85 * Em;

        var pill = new Border
        {
            Child = panel,
            Height = 1.5 * Em,
            Padding = new Thickness(0.45 * Em, 0, 0.45 * Em, 0),
            CornerRadius = new CornerRadius(0.25 * Em),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        pill.SetBinding(Border.BackgroundProperty, new Binding(nameof(RowItem.LicenseBackground)));
        return new Grid { Children = { pill } };
    }

    /// <summary>Status: OFF/REB/DC em selo; bandeira preta e azul como retângulo; meatball como círculo laranja.</summary>
    private static FrameworkElement Status()
    {
        var grid = new Grid();

        var badge = Badge(nameof(RowItem.StatusText), nameof(RowItem.StatusBackground), nameof(RowItem.StatusForeground));
        badge.SetBinding(UIElement.VisibilityProperty, StatusIs(CarStatus.OffTrack, CarStatus.Towed, CarStatus.Disconnected));
        grid.Children.Add(badge);

        var black = new Rectangle { Width = 1.1 * Em, Height = 0.8 * Em, Fill = Brushes.Black, Stroke = Brush(0x9AA1AD), StrokeThickness = 1 };
        black.SetBinding(UIElement.VisibilityProperty, StatusIs(CarStatus.Black));
        grid.Children.Add(black);

        var blue = new Rectangle { Width = 1.1 * Em, Height = 0.8 * Em, Fill = Brush(0x2B6BE0), Stroke = Brush(0x7FAEFF), StrokeThickness = 1 };
        blue.SetBinding(UIElement.VisibilityProperty, StatusIs(CarStatus.Blue));
        grid.Children.Add(blue);

        var meatball = new Grid { Width = 1.05 * Em, Height = 1.05 * Em };
        meatball.Children.Add(new Ellipse { Fill = Brush(0xFF8A1F) });
        meatball.Children.Add(new Ellipse { Width = 0.42 * Em, Height = 0.42 * Em, Fill = Brushes.Black });
        meatball.SetBinding(UIElement.VisibilityProperty, StatusIs(CarStatus.Meatball));
        grid.Children.Add(meatball);

        foreach (FrameworkElement child in grid.Children)
            child.HorizontalAlignment = HorizontalAlignment.Center;
        return grid;
    }

    private static Binding StatusIs(params CarStatus[] statuses) => new(nameof(RowItem.StatusKind))
    {
        Converter = new StatusVisibilityConverter(statuses),
    };

    /// <summary>Pneu: ícone redondo com a letra do composto (azul se chuva) e/ou idade estimada (laranja ≥ 30 voltas).</summary>
    private static FrameworkElement Tire(TireFormat format)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (format is TireFormat.Icon or TireFormat.IconAge)
        {
            var size = 1.35 * Em;
            var icon = new Grid { Width = size, Height = size, Margin = new Thickness(0, 0, 0.35 * Em, 0) };
            var ring = new Ellipse { StrokeThickness = 0.18 * Em, Fill = Brush(0x15181E) };
            ring.SetBinding(Shape.StrokeProperty, new Binding(nameof(RowItem.TireColor)));
            icon.Children.Add(ring);
            var letter = Text(nameof(RowItem.TireLetter), size: 0.62, bold: true, foreground: nameof(RowItem.TireColor));
            letter.VerticalAlignment = VerticalAlignment.Center;
            icon.Children.Add(letter);
            icon.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.TireIconVisibility));
            panel.Children.Add(icon);
        }
        if (format == TireFormat.TextAge)
        {
            var name = Text(nameof(RowItem.TireName), foreground: nameof(RowItem.TireColor), mono: false);
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(0, 0, 0.35 * Em, 0);
            name.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.TireIconVisibility));
            panel.Children.Add(name);
        }
        // Só ícone: a idade não aparece, mas o "—" de quem ainda não saiu do box, sim.
        var age = Text(nameof(RowItem.TireAge), size: 0.9, foreground: nameof(RowItem.TireAgeForeground));
        age.VerticalAlignment = VerticalAlignment.Center;
        if (format == TireFormat.Icon)
            age.SetBinding(UIElement.VisibilityProperty, nameof(RowItem.TireDashVisibility));
        panel.Children.Add(age);
        return panel;
    }

    private sealed class StatusVisibilityConverter(CarStatus[] statuses) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is CarStatus s && statuses.Contains(s) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
