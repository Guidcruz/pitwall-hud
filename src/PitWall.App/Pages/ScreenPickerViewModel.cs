using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Core.Calc;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>
/// Uma tela na miniatura da disposição (pixels da miniatura): o número, o tamanho ("2560×1440 · principal"), se é a tela
/// dos overlays agora e se o jogo está nela. Nas Configurações cada tela é um botão (<see cref="Choose"/>), com o nome
/// para o leitor de tela ("Escolher a Tela 2, 5120×1440, o jogo está aqui"). Os mesmos itens enquanto as telas são as
/// mesmas: só os valores mudam, e o botão com o foco do teclado continua o mesmo depois de uma escolha.
/// </summary>
public sealed partial class ScreenThumbItem : ObservableObject
{
    public ScreenThumbItem(string device, Action choose)
    {
        Device = device;
        Choose = new RelayCommand(choose);
    }

    /// <summary>O nome da tela no Windows.</summary>
    public string Device { get; }

    public ICommand Choose { get; }

    [ObservableProperty] private double _left;
    [ObservableProperty] private double _top;
    [ObservableProperty] private double _width;
    [ObservableProperty] private double _height;
    [ObservableProperty] private string _number = "";
    [ObservableProperty] private bool _isTarget;
    [ObservableProperty] private bool _hasGame;
    [ObservableProperty] private string _size = "";
    [ObservableProperty] private string _name = "";
}

/// <summary>
/// Um cartão de rádio da "Tela dos overlays" nas Configurações (docs/03 §2): "Na tela do jogo", com o selo "Padrão" e a
/// nota, ou uma tela ("Tela 1", "2560×1440", "principal"; "o jogo está aqui" na tela do jogo).
/// </summary>
public sealed partial class ScreenCard : ObservableObject
{
    private readonly Action _select;
    private bool _syncing;

    public ScreenCard(string device, Action select)
    {
        Device = device;
        _select = select;
    }

    /// <summary>O nome da tela no Windows; vazio = "Na tela do jogo".</summary>
    public string Device { get; }

    public bool IsGameChoice => Device.Length == 0;

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _size = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _description = "";

    /// <summary>O nome para o leitor de tela: o mesmo texto da pílula da introdução ("Tela 1 · 2560×1440 · principal").</summary>
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _hasGame;
    [ObservableProperty] private bool _isSelected;

    public void Sync(bool selected)
    {
        _syncing = true;
        IsSelected = selected;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            _select();
    }
}

/// <summary>
/// A escolha da "Tela dos overlays" (L.20), a mesma nas Configurações e no passo "Por onde começar?" da introdução:
/// "Na tela do jogo" (o padrão) e cada tela conectada ("Tela 2 · 5120×1440 · principal"), com a miniatura da disposição e
/// a tela que vale agora em destaque. Nas Configurações (L.23, docs/03 §2) a escolha aparece em cartões, com a frase
/// "Agora" e a miniatura grande e clicável; na introdução, em pílulas, com a miniatura pequena. Relê as telas e a janela do
/// jogo só quando aparece (<see cref="Refresh"/>) e depois de uma escolha, nunca sozinha.
/// </summary>
public sealed partial class ScreenPickerViewModel : ObservableObject
{
    /// <summary>A caixa da miniatura da introdução (docs/03 §7), em pixels lógicos.</summary>
    public const double IntroThumbWidth = 230;
    public const double IntroThumbHeight = 130;

    /// <summary>A caixa da miniatura das Configurações (docs/03 §2): a disposição cabe nela mantendo a proporção.</summary>
    public const double SettingsThumbWidth = 410;
    public const double SettingsThumbHeight = 230;

    private readonly OverlayScreenService _screens;
    private IReadOnlyList<MonitorInfo> _monitors = [];
    private MonitorInfo? _game;
    private MonitorInfo? _target;
    private bool _chosenMissing;

    [ObservableProperty] private IReadOnlyList<ChoiceOption> _options = [];
    [ObservableProperty] private IReadOnlyList<ScreenCard> _cards = [];
    [ObservableProperty] private IReadOnlyList<ScreenThumbItem> _thumbs = [];

    /// <summary>A frase do que vale agora ("O jogo está na **Tela 2**: os overlays nascem nela."), com o destaque.</summary>
    [ObservableProperty] private string _status = "";

    /// <summary>"Escala inicial **85%** · a tela tem **1080** px de altura" (docs/05 §5.23, pela tela que vale agora).</summary>
    [ObservableProperty] private string _scaleNote = "";

    /// <summary>"Trazer todos para a Tela 2" e a frase dele, com o número da tela que vale agora.</summary>
    [ObservableProperty] private string _bringAllLabel = "";
    [ObservableProperty] private string _bringAllDescription = "";

    public ScreenPickerViewModel(OverlayScreenService screens, double boxWidth = IntroThumbWidth, double boxHeight = IntroThumbHeight)
    {
        _screens = screens;
        BoxWidth = boxWidth;
        BoxHeight = boxHeight;
        Refresh();
    }

    /// <summary>A pessoa escolheu outra tela (a introdução recalcula a escala do perfil que acabou de nascer).</summary>
    public event EventHandler? Chosen;

    /// <summary>"Na tela do jogo" ou "Tela 2 · 5120×1440", para o resumo do "Pronto" da introdução.</summary>
    public string Summary
    {
        get
        {
            var choice = _screens.Choice;
            if (choice.Mode == OverlayScreenMode.Game || _target is null || _chosenMissing)
                return Loc.Instance[choice.Mode == OverlayScreenMode.Game ? "Screen.Game" : "Screen.Missing"];
            return Label(_target, primaryNote: false);
        }
    }

    /// <summary>O resumo do trilho das Configurações: "Na tela do jogo · agora na Tela 2" ou "Tela 3 · 1920×1080".</summary>
    public string RailSummary => SettingsSummaries.ScreenOf(_screens.Choice.Mode, _chosenMissing, TargetNumber,
        _target is null ? "" : Label(_target, primaryNote: false));

    /// <summary>O número da tela que vale agora (0 sem tela).</summary>
    public int TargetNumber => _target is null ? 0 : ScreenList.NumberOf(_target, _monitors);

    public double BoxWidth { get; }
    public double BoxHeight { get; }

    /// <summary>Relê as telas e a janela do jogo (ao aparecer na tela e depois de uma escolha).</summary>
    public void Refresh()
    {
        _monitors = _screens.Screens();
        if (_monitors.Count == 0)
            return;
        _game = _screens.GameMonitor(_monitors);
        var choice = _screens.Choice;
        // A tela escolhida só está "desconectada" quando nenhuma busca a acha (com outra resolução, ela continua a mesma
        // pelo identificador ou pelo nome): aí vale a principal, como no PlacementMath.TargetMonitor.
        var found = choice.Mode == OverlayScreenMode.Monitor && choice.Monitor is { } chosen
            ? PlacementMath.FindMonitor(chosen, _monitors)
            : null;
        _chosenMissing = choice.Mode == OverlayScreenMode.Monitor && found is null;
        _target = choice.Mode == OverlayScreenMode.Monitor
            ? found ?? PlacementMath.Primary(_monitors)
            : _game ?? PlacementMath.Primary(_monitors);
        Relabel();
    }

    /// <summary>Refaz os textos (o idioma mudou) sem reler as telas.</summary>
    public void Relabel()
    {
        var loc = Loc.Instance;
        var choice = _screens.Choice;
        // As mesmas telas: só os textos e a marca mudam (trocar a lista no meio do clique recriaria o cartão clicado).
        var devices = _monitors.Select(m => m.Device).Prepend("").ToList();
        if (!Options.Select(o => (string)o.Value).SequenceEqual(devices))
        {
            List<ChoiceOption> options = [new ChoiceOption("", "", () => Choose(null))];
            options.AddRange(_monitors.Select(m => new ChoiceOption(m.Device, "", () => ChooseDevice(m.Device))));
            Options = options;
            List<ScreenCard> cards = [new ScreenCard("", () => Choose(null))];
            cards.AddRange(_monitors.Select(m => new ScreenCard(m.Device, () => ChooseDevice(m.Device))));
            Cards = cards;
        }
        var primaryNumber = _monitors.Count == 0 ? 1 : ScreenList.NumberOf(PlacementMath.Primary(_monitors), _monitors);
        foreach (var option in Options)
        {
            var device = (string)option.Value;
            option.Label = device.Length == 0 ? loc["Screen.Game"] : Label(_monitors.First(m => m.Device == device), primaryNote: true);
            option.Sync(IsChosen(device));
        }
        foreach (var card in Cards)
        {
            if (card.IsGameChoice)
            {
                card.Title = loc["Screen.Game"];
                card.Description = loc.Format("Screen.GameNote", primaryNumber);
                card.Name = card.Title;
            }
            else
            {
                var m = _monitors.First(x => x.Device == card.Device);
                card.Title = loc.Format("Screen.Number", ScreenList.NumberOf(m, _monitors));
                card.Size = SizeOf(m);
                card.Note = m.IsPrimary ? loc["Screen.Primary"] : "";
                card.HasGame = m.Device == _game?.Device;
                card.Name = Label(m, primaryNote: true);
            }
            card.Sync(IsChosen(card.Device));
        }

        // Sem tela (ou com tamanhos que o Windows deu zerados) a miniatura vem vazia: nada de índice fora da lista.
        // As mesmas telas, os mesmos itens (como os cartões): o botão com o foco do teclado continua depois da escolha.
        var rects = ScreenList.Thumbnails(_monitors, BoxWidth, BoxHeight);
        if (rects.Count != _monitors.Count)
        {
            Thumbs = [];
        }
        else
        {
            if (!Thumbs.Select(t => t.Device).SequenceEqual(_monitors.Select(m => m.Device)))
                Thumbs = _monitors.Select(m => new ScreenThumbItem(m.Device, () => ChooseDevice(m.Device))).ToList();
            for (var i = 0; i < _monitors.Count; i++)
                UpdateThumb(Thumbs[i], _monitors[i], rects[i], i + 1);
        }

        var targetNumber = TargetNumber;
        Status = choice.Mode == OverlayScreenMode.Game
            ? _game is { } game ? loc.Format("Screen.StatusGame", ScreenList.NumberOf(game, _monitors))
                : loc.Format("Screen.StatusNoGame", targetNumber)
            : _chosenMissing ? loc.Format("Screen.StatusMissing", targetNumber) : loc.Format("Screen.StatusChosen", targetNumber);
        // A escala com que um perfil novo nasce na tela que vale agora, e a altura lógica que decide (docs/05 §5.23).
        ScaleNote = _target is { } target
            ? loc.Format("Screen.ScaleNote", (int)Math.Round(InitialOverlayScale.For(target.Bounds.Height, target.DpiScale) * 100),
                (int)Math.Round(InitialOverlayScale.LogicalHeight(target.Bounds.Height, target.DpiScale)))
            : "";
        BringAllLabel = loc.Format("Screen.BringAllTo", targetNumber);
        BringAllDescription = loc.Format("Screen.BringAllDesc", targetNumber);
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(RailSummary));
        OnPropertyChanged(nameof(TargetNumber));
    }

    /// <summary>A marca da escolha: "Na tela do jogo" no modo do jogo; a tela, quando é a escolhida e está conectada.</summary>
    private bool IsChosen(string device)
    {
        var choice = _screens.Choice;
        return device.Length == 0 ? choice.Mode == OverlayScreenMode.Game
            : choice.Mode == OverlayScreenMode.Monitor && !_chosenMissing && device == _target?.Device;
    }

    private void UpdateThumb(ScreenThumbItem thumb, MonitorInfo m, ScreenThumb rect, int index)
    {
        var loc = Loc.Instance;
        var number = ScreenList.NumberOf(m, _monitors);
        var isTarget = m.Device == _target?.Device;
        var hasGame = m.Device == _game?.Device;
        // "Escolher a Tela 2, 5120×1440, o jogo está aqui, os overlays nascem aqui"
        List<string> name = [loc.Format("Screen.ChooseName", number, m.Bounds.Width, m.Bounds.Height)];
        if (m.IsPrimary)
            name.Add(loc["Screen.Primary"]);
        if (hasGame)
            name.Add(loc["Screen.GameHere"]);
        if (isTarget)
            name.Add(loc["Screen.BornHere"]);
        thumb.Left = rect.X;
        thumb.Top = rect.Y;
        thumb.Width = rect.Width;
        thumb.Height = rect.Height;
        thumb.Number = index.ToString(loc.Culture);
        thumb.IsTarget = isTarget;
        thumb.HasGame = hasGame;
        thumb.Size = m.IsPrimary ? SizeOf(m) + " · " + loc["Screen.Primary"] : SizeOf(m);
        thumb.Name = string.Join(", ", name);
    }

    /// <summary>"Tela 2 · 5120×1440 · principal" (o número da lista, o tamanho em pixels do Windows).</summary>
    private string Label(MonitorInfo m, bool primaryNote)
    {
        var loc = Loc.Instance;
        var text = loc.Format("Screen.Name", ScreenList.NumberOf(m, _monitors), m.Bounds.Width, m.Bounds.Height);
        return primaryNote && m.IsPrimary ? text + " · " + loc["Screen.Primary"] : text;
    }

    private static string SizeOf(MonitorInfo m) =>
        m.Bounds.Width.ToString(CultureInfo.InvariantCulture) + "×" + m.Bounds.Height.ToString(CultureInfo.InvariantCulture);

    /// <summary>A tela do cartão, da pílula ou da miniatura, como foi lida por último (nada se ela sumiu da lista).</summary>
    private void ChooseDevice(string device)
    {
        if (_monitors.FirstOrDefault(m => m.Device == device) is { } now)
            Choose(now);
    }

    private void Choose(MonitorInfo? monitor)
    {
        _screens.Choose(monitor);
        Refresh();
        Chosen?.Invoke(this, EventArgs.Empty);
    }
}
