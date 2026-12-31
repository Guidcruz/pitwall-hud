using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using PitWall.Overlays.Common;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Radar;

/// <summary>Um carro no desenho do radar: a coluna (o lado, ou nenhum para quem chega), os metros e a cor.</summary>
public struct RadarDot
{
    public RadarSide Side;
    public double OffsetMeters;
    public Brush Fill;
}

/// <summary>
/// Radar (docs/04 §7, docs/05 §5.16). Visão de cima "redonda esfumada" (<see cref="RadarCanvas"/>): você no centro, os
/// carros ao lado nas colunas do lado e o mais próximo atrás e à frente na sua coluna; o lado ocupado acende âmbar ou
/// vermelho. Ou as barras laterais. Lados pelo <c>CarLeftRight</c> do jogo, posições pela distância na pista
/// (<see cref="Core.Calc.Radar.Around"/>). Atualiza a 30 Hz, sem alocar por quadro.
/// </summary>
public sealed partial class RadarViewModel : ObservableObject
{
    /// <summary>As barras laterais ficam na largura de sempre; a etiqueta de aviso também cabe nela.</summary>
    public const double SideBarsWidth = 230;

    private static readonly Brush IdleBar = StandingsCells.Brush(0x0D0F13, 0x66);
    private static readonly Brush Beside = StandingsCells.Brush(0xC9CED6);
    private static readonly Brush Approaching = StandingsCells.Brush(0x9AA1AD);

    private readonly ITelemetrySource _telemetry;
    private readonly Func<RadarSettings> _settings;
    private readonly Func<RelativeSettings> _relative;
    private readonly DispatcherTimer _timer;
    private readonly RadarCar[] _around = new RadarCar[4];
    private readonly RadarDot[] _dots = new RadarDot[4];
    private readonly RadarDot[] _drawn = new RadarDot[4];
    private int _drawnCount;
    private readonly Beeper _beeper = new();
    private RadarSettings? _lastSettings;
    private long _lastSequence = -1;
    private int _fasterCheck;
    private NearbyCars _lastNearby = NearbyCars.Clear;
    private NearbyCars? _warningFor;

    [ObservableProperty] private bool _isTopView = true;
    [ObservableProperty] private double _diameter = RadarLayout.Diameter(RadarSize.Medium);
    [ObservableProperty] private double _panelWidth = RadarLayout.Diameter(RadarSize.Medium);
    [ObservableProperty] private Brush _leftBar = IdleBar;
    [ObservableProperty] private Brush _rightBar = IdleBar;
    [ObservableProperty] private string _warning = "";
    [ObservableProperty] private bool _showWarning;
    [ObservableProperty] private Brush _background = Brushes.Transparent;

    /// <param name="settings">
    /// Configuração do Radar; no "Aparecer" com carro chegando (<see cref="RadarSettings.Appear"/>), a distância do
    /// desenho é a escolhida.
    /// </param>
    public RadarViewModel(ITelemetrySource telemetry, Func<RadarSettings> settings, Func<RelativeSettings> relative)
    {
        _telemetry = telemetry;
        _settings = settings;
        _relative = relative;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1.0 / 30) };
        // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
        Action refresh = Refresh;
        _timer.Tick += (_, _) => OverlayGuard.Run(this, OverlayIds.Radar, refresh);
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            _lastSequence = -1;
            _warningFor = null;
        };
    }

    /// <summary>Pede o redesenho do círculo (os carros, os lados ou as opções mudaram).</summary>
    public event Action? Changed;

    /// <summary>Os carros a desenhar, em volta de você (no máximo 4).</summary>
    public ReadOnlySpan<RadarDot> Dots => _dots.AsSpan(0, DotCount);

    public int DotCount { get; private set; }

    /// <summary>Os lados acesos (com "Zonas laterais" ligada) e a cor do aviso (âmbar com um lado, vermelho com os dois).</summary>
    public bool GlowLeft { get; private set; }

    public bool GlowRight { get; private set; }

    public RadarAlert Alert { get; private set; }

    /// <summary>Seta amarela de classe mais rápida chegando por trás (opção desligada no padrão).</summary>
    public bool FasterBehind { get; private set; }

    partial void OnBackgroundChanged(Brush value) => Changed?.Invoke();

    public void SetActive(bool active)
    {
        if (active == _timer.IsEnabled)
            return;
        if (active)
        {
            _lastSequence = -1;
            _timer.Start();
            OverlayGuard.Run(this, OverlayIds.Radar, Refresh);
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

    /// <summary>
    /// Lê o snapshot mais novo; devolve se o círculo precisa ser redesenhado: um carro mudou de lugar, de lado ou de cor,
    /// um lado acendeu ou apagou, a seta mudou, ou as opções mudaram. Sem ninguém por perto, um dado novo não redesenha.
    /// </summary>
    public bool Update()
    {
        var s = _settings();
        var settingsChanged = !ReferenceEquals(s, _lastSettings);
        _lastSettings = s;
        IsTopView = s.Style == RadarStyle.TopView;
        Diameter = RadarLayout.Diameter(s.Size);
        // A etiqueta de aviso aparece e some sem alargar a janela: com o texto ligado, a largura já é a dela.
        PanelWidth = IsTopView && !s.WarningText ? Diameter : Math.Max(Diameter, SideBarsWidth);

        var snap = _telemetry.Current.Latest;
        if (snap is null || snap.Sequence == _lastSequence)
            return settingsChanged;
        _lastSequence = snap.Sequence;
        var (glowLeft, glowRight, alert, faster) = (GlowLeft, GlowRight, Alert, FasterBehind);

        var nearby = snap.Player.NearbyCars;
        var (left, right) = Core.Calc.Radar.Sides(nearby);
        Alert = Core.Calc.Radar.Alert(nearby);
        var zone = RadarColors.For(Alert) ?? Brushes.Transparent;
        LeftBar = left > 0 ? zone : IdleBar;
        RightBar = right > 0 ? zone : IdleBar;
        // Sem as zonas laterais, a visão de cima mostra só os carros.
        GlowLeft = s.SideZones && left > 0;
        GlowRight = s.SideZones && right > 0;

        PlaceCars(snap, s, left, right);

        if (_warningFor != nearby)
        {
            _warningFor = nearby;
            Warning = nearby switch
            {
                NearbyCars.Left => Loc.Instance["Radar.Left"],
                NearbyCars.Right => Loc.Instance["Radar.Right"],
                NearbyCars.LeftAndRight => Loc.Instance["Radar.Both"],
                NearbyCars.TwoLeft => Loc.Instance["Radar.TwoLeft"],
                NearbyCars.TwoRight => Loc.Instance["Radar.TwoRight"],
                _ => "",
            };
        }
        ShowWarning = s.WarningText && Warning.Length > 0;

        // Classe mais rápida chegando por trás (mesma regra do Relative, 5.4), conferida a ~5 Hz.
        if (++_fasterCheck % 6 == 0 || _lastNearby != nearby)
        {
            FasterBehind = s.FasterCarBehind && RelativeCalculator.Compute(snap, new RelativeOptions
            {
                Ahead = 0,
                Behind = 3,
                FasterClassWarningSec = _relative().FasterClassWarningSec,
            }).FasterClass is not null;
        }

        if (s.Sound && _lastNearby is NearbyCars.Clear or NearbyCars.Off && left + right > 0)
            _beeper.Beep();
        _lastNearby = nearby;
        var lit = (glowLeft, glowRight, alert, faster) != (GlowLeft, GlowRight, Alert, FasterBehind);
        return DotsChanged() | lit | settingsChanged;
    }

    /// <summary>Se os carros a desenhar mudaram desde o último desenho (e guarda os de agora). Não aloca.</summary>
    private bool DotsChanged()
    {
        var changed = DotCount != _drawnCount;
        for (var i = 0; i < DotCount; i++)
        {
            ref readonly var now = ref _dots[i];
            ref var was = ref _drawn[i];
            changed |= i >= _drawnCount || now.Side != was.Side || now.OffsetMeters != was.OffsetMeters
                || !ReferenceEquals(now.Fill, was.Fill);
            was = now;
        }
        _drawnCount = DotCount;
        return changed;
    }

    /// <summary>
    /// Os carros em volta, até a distância de saída do "com carro chegando" (a escolhida, ou 3 carros nos outros modos):
    /// o carro que segura o radar na tela continua desenhado, preso na borda. Se o jogo diz que há carro ao lado e a
    /// distância na pista não acha (pista curta, dados atrasados), vale o <see cref="PlaceMissing"/>.
    /// </summary>
    private void PlaceCars(RaceSnapshot snap, RadarSettings s, int left, int right)
    {
        var cars = s.Appear == RadarAppear.CarsApproaching ? s.ApproachCarsOrDefault : RadarSettings.DefaultApproachCars;
        var found = Core.Calc.Radar.Around(snap, Core.Calc.Radar.ApproachExitMeters(cars), _around);
        var count = 0;
        var placedLeft = 0;
        var placedRight = 0;
        for (var i = 0; i < found; i++)
        {
            var car = _around[i];
            if (car.Side == RadarSide.Left)
                placedLeft++;
            else if (car.Side == RadarSide.Right)
                placedRight++;
            _dots[count++] = new RadarDot { Side = car.Side, OffsetMeters = car.OffsetMeters, Fill = FillFor(snap, s, car) };
        }
        // Só quem já está a até a distância de entrada pode ser o carro ao lado que a posição ainda não mostra.
        var swapMeters = Core.Calc.Radar.ApproachMeters(cars);
        for (; placedLeft < Math.Min(left, 2); placedLeft++)
            count = PlaceMissing(RadarSide.Left, placedLeft, count, swapMeters);
        for (; placedRight < Math.Min(right, 2); placedRight++)
            count = PlaceMissing(RadarSide.Right, placedRight, count, swapMeters);
        DotCount = count;
    }

    /// <summary>
    /// O jogo diz que há carro deste lado, e a distância na pista não achou ninguém a até 8 m (dados atrasados, pista
    /// curta): o carro da sua coluna mais perto de você, a até <paramref name="swapMeters"/> (a distância de entrada), é
    /// ele, e passa para o lado com os mesmos metros. Sem nenhum na sua coluna até essa distância (um carro que só vem
    /// chegando a 18 m não vai para o lado), um carro de reserva ao lado (0 m, o segundo 5 m atrás), como antes. Assim o
    /// mesmo carro não aparece duas vezes.
    /// </summary>
    private int PlaceMissing(RadarSide side, int placed, int count, double swapMeters)
    {
        var nearest = -1;
        for (var i = 0; i < count; i++)
        {
            if (_dots[i].Side == RadarSide.None && Math.Abs(_dots[i].OffsetMeters) <= swapMeters
                && (nearest < 0 || Math.Abs(_dots[i].OffsetMeters) < Math.Abs(_dots[nearest].OffsetMeters)))
                nearest = i;
        }
        if (nearest >= 0)
        {
            ref var dot = ref _dots[nearest];
            dot.Side = side;
            if (ReferenceEquals(dot.Fill, Approaching))
                dot.Fill = Beside;
            return count;
        }
        if (count < _dots.Length)
            _dots[count++] = new RadarDot { Side = side, OffsetMeters = placed * -5.0, Fill = Beside };
        return count;
    }

    private static Brush FillFor(RaceSnapshot snap, RadarSettings s, RadarCar car)
    {
        if (s.ClassColors && snap.FindCar(car.CarIdx) is { } state)
            return StandingsCells.ClassBrush(state.Driver.Class);
        return car.Side == RadarSide.None ? Approaching : Beside;
    }
}
