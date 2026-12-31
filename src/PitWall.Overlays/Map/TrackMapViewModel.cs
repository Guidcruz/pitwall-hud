using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Standings;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Map;

/// <summary>Um ponto de carro no mapa, em coordenadas normalizadas do traçado.</summary>
public struct MapCar
{
    public double X;
    public double Y;
    public Brush Fill;
    public Brush Text;
    public string Number;
    public bool IsMe;
    public bool InPit;
}

/// <summary>
/// Mapa da pista (docs/04 §8): posiciona os carros pelo LapDistPct no traçado salvo (5.15), filtra (todos, minha
/// classe, perto de mim) e pede o redesenho a 15 Hz. Sem traçado ainda, mostra o aviso da primeira volta. Em próximas
/// curvas, guarda só os carros do trecho e a posição, a direção e a escala do desenho (contas em
/// <see cref="NextTurnsMap"/>).
/// </summary>
public sealed partial class TrackMapViewModel : ObservableObject
{
    private static readonly Brush Neutral = StandingsCells.Brush(0xC9CED6);
    private static readonly Brush DarkText = StandingsCells.Brush(0x14161A);
    private static readonly Brush LightText = StandingsCells.Brush(0xFFFFFF);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<TrackMapSettings> _settings;
    private readonly DispatcherTimer _timer;
    private readonly MapCar[] _cars = new MapCar[64];
    private long _lastSequence = -1;
    private TrackMap? _perimeterOf;
    private MapPoint _anchor;

    private Brush _background = Brushes.Transparent;

    [ObservableProperty] private bool _waiting = true;

    /// <summary>
    /// Fundo da caixa retangular (o Mapa desenha o próprio fundo, <see cref="Hosting.IOverlayOwnBackground"/>). Na forma
    /// redonda fica transparente e o canvas desenha o círculo com <see cref="Background"/>.
    /// </summary>
    [ObservableProperty] private Brush _panelBackground = Brushes.Transparent;
    [ObservableProperty] private double _waitingMaxWidth = double.PositiveInfinity;
    [ObservableProperty] private double _mapWidth = 286;
    [ObservableProperty] private double _mapHeight = 190.7;

    public TrackMapViewModel(ITelemetrySource telemetry, Func<TrackMapSettings> settings)
    {
        _telemetry = telemetry;
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1.0 / 15) };
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Map, refresh);
    }

    /// <summary>Pede o redesenho (o traçado ou os carros mudaram).</summary>
    public event Action? Changed;

    public TrackMap? Map { get; private set; }

    /// <summary>Onde começa cada setor (os do jogo ou terços, como no overlay Setores); o primeiro é a linha de chegada.</summary>
    public IReadOnlyList<double> SectorStarts { get; private set; } = SectorTimes.Thirds;

    public TrackMapSettings Settings => _settings();

    public int CarCount { get; private set; }

    public ReadOnlySpan<MapCar> Cars => _cars.AsSpan(0, CarCount);

    /// <summary>
    /// Desenha as próximas curvas agora: a visão escolhida é essa e há o seu carro na pista e o comprimento dela
    /// (<see cref="NextTurnsMap.Shows"/>); senão, a pista inteira.
    /// </summary>
    public bool NextTurns { get; private set; }

    /// <summary>
    /// Próximas curvas: a sua posição na volta, o comprimento da pista, o trecho do alcance (que define a escala) e o
    /// trecho desenhado, até a borda da caixa ou do círculo (<see cref="NextTurnsMap.Visible"/>).
    /// </summary>
    public double MyPct { get; private set; }

    public double TrackMeters { get; private set; }

    public MapStretch Stretch { get; private set; }

    public MapStretch Visible { get; private set; }

    /// <summary>Próximas curvas: a direção da pista no seu ponto (radianos no traçado).</summary>
    public double Heading { get; private set; }

    /// <summary>Próximas curvas: o comprimento do traçado em unidades do mapa (calculado uma vez por mapa).</summary>
    public double Perimeter { get; private set; }

    /// <summary>O fundo com a opacidade do overlay (transparente com "Fundo: Sem"; um véu leve no modo edição).</summary>
    public Brush Background
    {
        get => _background;
        set
        {
            _background = value;
            UpdatePanel();
            Changed?.Invoke();
        }
    }

    /// <summary>Próximas curvas na forma redonda: círculo com o diâmetro da altura da caixa, centrado.</summary>
    public bool Round { get; private set; }

    /// <summary>"Fundo: Com" escolhido: sem ele não há moldura, e o lado aceso ganha o contorno escuro do trecho.</summary>
    public bool HasBackground { get; private set; } = true;

    /// <summary>Próximas curvas: os lados com carro ao lado e a cor do aviso (a mesma conta do Radar, §5.16).</summary>
    public (int Left, int Right) Sides { get; private set; }

    public RadarAlert Alert { get; private set; }

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Map, Refresh);
        }
        else
        {
            _timer.Stop();
        }
    }

    private void Refresh()
    {
        if (Update())
            Changed?.Invoke();
    }

    /// <summary>Lê o snapshot mais novo; devolve se houve dado novo (para redesenhar).</summary>
    public bool Update()
    {
        var s = _settings();
        MapWidth = s.Size switch { MapSize.Small => 208, MapSize.Large => 364, _ => 286 };
        MapHeight = MapWidth * 2 / 3;
        Map = _telemetry.TrackMap;
        Waiting = Map is null;

        var snap = _telemetry.Current.Latest;
        if (snap is null || snap.Sequence == _lastSequence)
            return false;
        _lastSequence = snap.Sequence;
        SectorStarts = SectorTimes.StartsFor(snap.Session).Starts;
        UpdateNextTurns(snap, Map, s);
        CarCount = Map is null ? 0 : Place(snap, Map, s);
        return true;
    }

    private void UpdateNextTurns(RaceSnapshot snap, TrackMap? map, TrackMapSettings s)
    {
        // Próximas curvas com você no carro e na pista, com ou sem traçado.
        var onTrack = NextTurnsMap.Shows(s.View == MapView.NextTurns, snap);
        NextTurns = map is not null && onTrack;
        // A forma redonda e a borda só valem em próximas curvas; na pista inteira, retangular e sem borda. Sem traçado
        // (pista sem mapa oficial, antes da primeira volta limpa), a forma escolhida já vale: o overlay não muda de forma
        // quando o traçado chega (L.16).
        Round = onTrack && s.Shape == MapShape.Round;
        HasBackground = s.Background;
        // O carro ao lado não depende da pista: a borda acende também em volta da frase de espera (L.16).
        Sides = onTrack ? Core.Calc.Radar.Sides(snap.Player.NearbyCars) : (0, 0);
        Alert = onTrack ? Core.Calc.Radar.Alert(snap.Player.NearbyCars) : RadarAlert.None;
        UpdatePanel();
        if (!NextTurns || map is null)
            return;
        if (!ReferenceEquals(map, _perimeterOf))
        {
            Perimeter = NextTurnsMap.Perimeter(map.Line);
            _perimeterOf = map;
        }
        var me = snap.PlayerCar!;
        MyPct = me.LapDistPct;
        TrackMeters = snap.Session.TrackLengthKm * 1000;
        Stretch = NextTurnsMap.Stretch(s.AheadOrDefault, TrackMeters);
        Heading = NextTurnsMap.Heading(map, MyPct, TrackMeters);
        // O trecho desenhado vai até a borda, com a mesma seta e a mesma escala do desenho (TrackMapCanvas); o seu
        // ponto é guardado para o Place não procurar o pit lane de novo.
        _anchor = map.CarAt(MyPct, me.OnPitRoad);
        var scale = NextTurnsMap.PixelsPerUnit(MapHeight, Stretch, TrackMeters, Perimeter, Round);
        var transform = new NextTurnsTransform(_anchor, Heading, scale, MapWidth, MapHeight, Round);
        Visible = NextTurnsMap.Visible(map, MyPct, TrackMeters, transform, NextTurnsMap.Frame(MapWidth, MapHeight, Round));
    }

    private void UpdatePanel()
    {
        PanelBackground = Round ? Brushes.Transparent : _background;
        // Na redonda, a plaquinha da frase de espera cabe no círculo.
        WaitingMaxWidth = Round ? MapHeight - 10 : double.PositiveInfinity;
    }

    private int Place(RaceSnapshot snap, TrackMap map, TrackMapSettings s)
    {
        var me = snap.PlayerCar;
        var count = 0;
        MapCar mine = default;
        var hasMine = false;
        var cars = snap.Cars;
        // Em próximas curvas o trecho já é o filtro de proximidade: "Perto de mim" não se aplica (docs/04 §8).
        var near = s.Filter == MapFilter.Near && !NextTurns;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car.LapDistPct is < 0 or > 1 || car.Surface == TrackSurface.NotInWorld)
                continue;
            var isMe = me is not null && car.CarIdx == me.CarIdx;
            var inPit = car.OnPitRoad;
            if (inPit && !s.Items.PitLane && !isMe)
                continue;
            if (!isMe && me is not null && s.Filter == MapFilter.MyClass && car.Driver.Class.Id != me.Driver.Class.Id)
                continue;
            if (!isMe && !inPit && me is not null && near && !MapProximity.IsNear(car.LapDistPct, me.LapDistPct))
                continue;
            // Em próximas curvas, entra quem está no trecho desenhado (até a borda); o recorte corta o resto.
            if (!isMe && NextTurns && !NextTurnsMap.TryOffset(car.LapDistPct, MyPct, TrackMeters, Visible, out _))
                continue;

            var point = isMe && NextTurns ? _anchor : map.CarAt(car.LapDistPct, inPit);
            var colored = s.Items.ClassColors || isMe;
            var fill = isMe ? AccentBrush() : colored ? StandingsCells.ClassBrush(car.Driver.Class) : Neutral;
            var entry = new MapCar
            {
                X = point.X,
                Y = point.Y,
                Fill = fill,
                Text = IsLight(fill) ? DarkText : LightText,
                Number = car.Driver.Number,
                IsMe = isMe,
                InPit = inPit,
            };
            // Você por último, para ficar por cima dos outros.
            if (isMe)
            {
                mine = entry;
                hasMine = true;
            }
            else if (count < _cars.Length - 1)
            {
                _cars[count++] = entry;
            }
        }
        if (hasMine)
            _cars[count++] = mine;
        return count;
    }

    private static Brush AccentBrush() =>
        System.Windows.Application.Current.TryFindResource("Acc") as Brush ?? StandingsCells.Brush(0xFF6A2B);

    private static bool IsLight(Brush brush) => brush is SolidColorBrush b
        && (0.299 * b.Color.R + 0.587 * b.Color.G + 0.114 * b.Color.B) / 255 > 0.55;
}
