using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Formatting;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Settings;

namespace PitWall.Overlays.Standings;

/// <summary>Item da lista do Standings. <see cref="Key"/> identifica o item para reaproveitar entre atualizações.</summary>
public abstract class StandingsItem : ObservableObject
{
    protected StandingsItem(string key)
    {
        Key = key;
    }

    public string Key { get; }
}

/// <summary>Faixa da classe: chip na cor da classe + "12 carros · SOF 2,4k · 9 ocultos".</summary>
public sealed partial class ClassHeaderItem(string key) : StandingsItem(key)
{
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private Brush _background = Brushes.Gray;
    [ObservableProperty] private Brush _foreground = Brushes.Black;
    [ObservableProperty] private string _summary = "";

    /// <summary>"12 carros · SOF 2,4k · 9 ocultos", refeito só quando os números mudam (L.8).</summary>
    internal CachedText<(int Cars, double Sof, int Hidden)> SummaryText { get; } = new();
}

/// <summary>"· · ·" onde há salto de posições.</summary>
public sealed class SeparatorItem(string key) : StandingsItem(key);

/// <summary>
/// Uma linha de piloto com todos os valores já formatados e as cores já escolhidas pelo ViewModel; a linha na tela
/// só mostra as colunas do layout. Propriedades só notificam quando o valor muda.
/// </summary>
public sealed partial class RowItem(string key) : StandingsItem(key), IRatingRow
{
    [ObservableProperty] private StandingsLayout? _layout;

    [ObservableProperty] private Brush _rowBackground = Brushes.Transparent;
    [ObservableProperty] private Brush _rowBorder = Brushes.Transparent;
    [ObservableProperty] private Brush _highlightForeground = Brushes.White;

    [ObservableProperty] private string _classPosition = "";
    [ObservableProperty] private string _overall = "";
    [ObservableProperty] private CarStatus _statusKind;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private Brush _statusBackground = Brushes.Transparent;
    [ObservableProperty] private Brush _statusForeground = Brushes.White;

    [ObservableProperty] private string _number = "";
    [ObservableProperty] private Brush _numberBackground = Brushes.Gray;
    [ObservableProperty] private Brush _numberForeground = Brushes.Black;
    [ObservableProperty] private string _country = "";
    [ObservableProperty] private ImageSource? _flag;
    [ObservableProperty] private Visibility _flagVisibility = Visibility.Collapsed;
    [ObservableProperty] private Visibility _countryVisibility = Visibility.Visible;
    [ObservableProperty] private ImageSource? _carLogo;
    [ObservableProperty] private Visibility _carLogoVisibility = Visibility.Collapsed;
    [ObservableProperty] private Visibility _carMonogramVisibility = Visibility.Visible;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _carText = "";
    [ObservableProperty] private string _carMonogram = "";

    [ObservableProperty] private string _license = "";
    [ObservableProperty] private Brush _licenseBackground = Brushes.DimGray;
    [ObservableProperty] private Brush _licenseForeground = Brushes.White;
    [ObservableProperty] private Brush _licenseTextColor = Brushes.White;
    [ObservableProperty] private string _iRating = "";
    [ObservableProperty] private string _iRatingDelta = "";
    [ObservableProperty] private Brush _iRatingDeltaForeground = Brushes.Gray;

    [ObservableProperty] private string _gained = "";
    [ObservableProperty] private Brush _gainedForeground = Brushes.Gray;
    [ObservableProperty] private string _pit = "";
    [ObservableProperty] private Brush _pitBackground = Brushes.Transparent;
    [ObservableProperty] private Brush _pitForeground = Brushes.Gray;
    [ObservableProperty] private string _tireLetter = "";
    [ObservableProperty] private string _tireName = "";
    [ObservableProperty] private Brush _tireColor = Brushes.White;

    /// <summary>Ícone e nome do composto: escondidos até o carro sair do box (no lugar, "—").</summary>
    [ObservableProperty] private Visibility _tireIconVisibility = Visibility.Visible;

    /// <summary>"—" no formato só ícone, enquanto o carro não saiu do box (nos outros formatos, a idade vira "—").</summary>
    [ObservableProperty] private Visibility _tireDashVisibility = Visibility.Collapsed;
    [ObservableProperty] private string _tireAge = "";
    [ObservableProperty] private Brush _tireAgeForeground = Brushes.Gray;
    [ObservableProperty] private string _stint = "";
    [ObservableProperty] private Brush _stintForeground = Brushes.Gray;

    [ObservableProperty] private string _lastLap = "";
    [ObservableProperty] private string _bestLap = "";
    [ObservableProperty] private Brush _bestLapForeground = Brushes.White;
    [ObservableProperty] private string _gap = "";

    /// <summary>Era o líder na última vez que o gap foi escrito (o texto do gap muda menos vezes que a linha).</summary>
    public bool IsLeader { get; set; }
    [ObservableProperty] private string _interval = "";

    public RatingTexts RatingTexts { get; } = new();

    // Textos guardados até o valor mudar (L.8): a linha é atualizada até 20 vezes por segundo e quase nada muda.
    internal CachedText<int> ClassPositionText { get; } = new();
    internal CachedText<int> OverallText { get; } = new();
    internal CachedText<(string Name, string? Team, bool TeamRace, NameFormat Format, TeamNameMode Mode)> NameText { get; } = new();
    internal CachedText<(string CarName, string? Short, CarFormat Format)> CarTextCache { get; } = new();
    internal CachedText<(string CarName, string? Short)> MonogramText { get; } = new();
    internal CachedText<int?> GainedText { get; } = new();
    internal CachedText<(bool InPit, int? Stops)> PitText { get; } = new();
    internal CachedText<int> TireAgeText { get; } = new();
    internal CachedText<(bool Known, int Laps, double Seconds, StintFormat Format)> StintText { get; } = new();
    internal CachedText<double?> LastLapText { get; } = new();
    internal CachedText<double?> BestLapText { get; } = new();
}

/// <summary>Item de informação do topo/rodapé: "Pista <b>38°C</b>".</summary>
public sealed partial class InfoEntry(string key) : StandingsItem(key)
{
    /// <summary>
    /// Antes de tudo, na fonte mono (a Barlow não tem as setas): a seta do vento com o espaço ("↗ "); vazio nos outros
    /// itens.
    /// </summary>
    [ObservableProperty] private string _arrow = "";

    [ObservableProperty] private string _prefix = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private Brush _valueForeground = Brushes.White;
    [ObservableProperty] private bool _monospace;

    /// <summary>Depois do valor, na sua cor: a tendência da pista (" ▲ +3°"); vazio nos outros itens.</summary>
    [ObservableProperty] private string _suffix = "";
    [ObservableProperty] private Brush _suffixForeground = Brushes.White;

    /// <summary>
    /// O tipo de sessão em cima: no Standings faz o papel de título (PAD-GER-1) e sai como os outros títulos, em Barlow
    /// Condensed 14,3 px (1,1 em).
    /// </summary>
    [ObservableProperty] private bool _isTitle;
}
