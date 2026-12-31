using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Telemetry;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Inputs;

/// <summary>
/// Inputs (docs/04 §4): pedais em barras e no gráfico de histórico, volante, barra de RPM, marcha, velocidade, ABS e
/// nível de TC.
/// <see cref="Update"/> roda a cada quadro (30/60 Hz); textos só mudam quando o número muda.
/// </summary>
public sealed partial class InputsViewModel : ObservableObject
{
    private const int HistoryCapacity = 60 * 12;
    private static readonly string[] Percents = Enumerable.Range(0, 101).Select(i => i + "%").ToArray();

    private readonly ITelemetrySource _telemetry;
    private readonly Func<InputsSettings> _settings;
    private readonly Func<UnitSettings> _units;
    private long _lastSequence = -1;
    private int _speedValue = int.MinValue;
    private SpeedUnit _speedUnit;
    private int _degrees = int.MinValue;
    private string? _wheelCar;
    private WheelKind _carWheel;
    private readonly CachedText<int?> _tractionControlText = new();

    [ObservableProperty] private bool _showTrace;
    [ObservableProperty] private bool _showWheelColumn;
    [ObservableProperty] private bool _showBars;
    [ObservableProperty] private bool _showThrottle;
    [ObservableProperty] private bool _showBrake;
    [ObservableProperty] private bool _showClutch;
    [ObservableProperty] private bool _showPercent;
    [ObservableProperty] private bool _showSteering;
    [ObservableProperty] private bool _showGear;
    [ObservableProperty] private bool _showSpeed;
    [ObservableProperty] private bool _showAbs;
    [ObservableProperty] private double _throttle;
    [ObservableProperty] private double _brake;
    [ObservableProperty] private double _clutch;
    [ObservableProperty] private string _throttleText = "0%";
    [ObservableProperty] private string _brakeText = "0%";
    [ObservableProperty] private string _clutchText = "0%";
    [ObservableProperty] private double _steeringAngle;
    [ObservableProperty] private WheelKind _wheel;
    [ObservableProperty] private double _wheelSize = 39;
    [ObservableProperty] private bool _atLock;
    [ObservableProperty] private bool _showSteeringDegrees;
    [ObservableProperty] private string _steeringDegrees = "0°";
    [ObservableProperty] private string _gear = "N";
    [ObservableProperty] private string _speed = "";
    [ObservableProperty] private bool _absActive;
    [ObservableProperty] private bool _tractionControlOn;
    [ObservableProperty] private string _tractionControlLevel = TractionControl.OffMark;

    /// <summary>A barra de RPM aparece: o item ligado e o jogo informando as luzes de troca do carro.</summary>
    [ObservableProperty] private bool _showRpmBar;

    /// <summary>Quanto da barra de RPM está cheio (0–1). Sem notificação: a View lê a cada quadro (docs/04 §4).</summary>
    public double RpmFraction { get; private set; }

    /// <summary>A cor da barra de RPM.</summary>
    public ShiftLightState ShiftLight { get; private set; }

    /// <summary>A barra de RPM acesa neste quadro (só o pisca apaga).</summary>
    public bool RpmLit { get; private set; } = true;

    /// <param name="part">Uma parte do Inputs separado; nulo = o overlay inteiro.</param>
    public InputsViewModel(ITelemetrySource telemetry, Func<InputsSettings> settings, Func<UnitSettings> units,
        InputsPart? part = null)
    {
        _telemetry = telemetry;
        _settings = settings;
        _units = units;
        Part = part;
    }

    public InputHistory History { get; } = new(HistoryCapacity);

    public InputsPart? Part { get; }

    public InputsSettings Settings => _settings();

    /// <summary>Lê o snapshot mais novo; devolve se houve dado novo (para redesenhar o gráfico).</summary>
    public bool Update()
    {
        var s = _settings();
        ApplySettings(s);

        var snap = _telemetry.Current.Latest;
        if (snap is null || snap.Sequence == _lastSequence)
            return false;
        _lastSequence = snap.Sequence;

        var p = snap.Player;
        History.Add(snap.SessionTime, p.Throttle, p.Brake, p.Clutch);
        Throttle = p.Throttle;
        Brake = p.Brake;
        Clutch = p.Clutch;
        ThrottleText = Percent(p.Throttle);
        BrakeText = Percent(p.Brake);
        ClutchText = Percent(p.Clutch);
        // O jogo dá o ângulo positivo para a esquerda; na tela, girar para a esquerda é anti-horário.
        SteeringAngle = -p.SteeringRad * 180 / Math.PI;
        AtLock = SteeringWheel.AtLock(p.SteeringRad, p.SteeringMaxRad);
        if (ShowSteeringDegrees)
        {
            var degrees = SteeringWheel.Degrees(p.SteeringRad);
            if (degrees != _degrees)
            {
                _degrees = degrees;
                SteeringDegrees = (degrees > 0 ? "+" : degrees < 0 ? "−" : "") + Math.Abs(degrees).ToString(CultureInfo.InvariantCulture) + "°";
            }
        }
        // Formato automático: pelo carro do jogador (só recalcula quando o carro muda).
        var car = snap.PlayerCar?.Driver;
        if (!ReferenceEquals(car?.CarName, _wheelCar))
        {
            _wheelCar = car?.CarName;
            _carWheel = SteeringWheel.KindFor(car?.CarName, car?.Class.ShortName);
        }
        Wheel = s.Wheel switch
        {
            WheelStyle.Round => WheelKind.Round,
            WheelStyle.Formula => WheelKind.Formula,
            WheelStyle.Prototype => WheelKind.Prototype,
            _ => _carWheel,
        };
        // Barra de RPM: só com as luzes de troca que o jogo informa para o carro (docs/05 §5.22); sem elas, some.
        var lights = snap.Session.PlayerCar.ShiftLights;
        ShowRpmBar = s.Items.RpmBar && (Part is null or InputsPart.Wheel) && lights is not null;
        if (lights is not null)
        {
            RpmFraction = Core.Calc.ShiftLight.Fraction(p.Rpm, lights);
            ShiftLight = Core.Calc.ShiftLight.StateOf(p.Rpm, lights);
            RpmLit = Core.Calc.ShiftLight.IsLit(ShiftLight, snap.SessionTime);
        }
        Gear = p.Gear switch { < 0 => "R", 0 => "N", var g => GearText(g) };
        AbsActive = p.AbsActive;
        // Nível do TC (a regulagem): o número em cor neutra, ou apagado com o X; o texto só é refeito quando o nível muda.
        TractionControlOn = TractionControl.IsOn(p.TractionControlLevel);
        TractionControlLevel = _tractionControlText.Get(p.TractionControlLevel, 0, 0,
            static (level, _) => TractionControl.LevelText(level));

        var unit = _units().Speed;
        var speed = (int)Math.Round(Units.Speed(Math.Max(0, p.SpeedMs), unit));
        if (speed != _speedValue || unit != _speedUnit)
        {
            _speedValue = speed;
            _speedUnit = unit;
            Speed = speed.ToString(CultureInfo.InvariantCulture) + " " + Units.Symbol(unit);
        }
        return true;
    }

    private void ApplySettings(InputsSettings s)
    {
        var items = s.Items;
        ShowThrottle = items.Throttle;
        ShowBrake = items.Brake;
        ShowClutch = items.Clutch;
        ShowTrace = (Part is null or InputsPart.Trace) && s.ShowsTrace();
        ShowBars = (Part is null or InputsPart.Pedals) && s.ShowsBars();
        ShowWheelColumn = (Part is null or InputsPart.Wheel) && s.ShowsWheelColumn();
        ShowPercent = s.ShowPercent;
        ShowSteering = items.Steering;
        ShowSteeringDegrees = items.Steering && items.SteeringDegrees;
        WheelSize = s.WheelSize == PitWall.Settings.WheelSize.Large ? 72 : 39;
        ShowGear = items.Gear;
        ShowSpeed = items.Speed;
        ShowAbs = items.Abs;
    }

    private static string Percent(double value) => Percents[(int)Math.Round(Math.Clamp(value, 0, 1) * 100)];

    private static readonly string[] Gears = Enumerable.Range(0, 13).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();

    private static string GearText(int gear) => gear < Gears.Length ? Gears[gear] : gear.ToString(CultureInfo.InvariantCulture);

    public static double LineWidth(LineThickness line) => line switch
    {
        LineThickness.Thin => 1.5,
        LineThickness.Thick => 3.3,
        _ => 2.3,
    };
}
