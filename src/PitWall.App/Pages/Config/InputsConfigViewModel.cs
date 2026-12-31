using System.Windows;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Inputs;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Inputs (docs/04 §4, mockup Inputs.dc.html): seções Itens exibidos, Gráfico e barras, Volante, Quando
/// aparece e Aparência (a taxa de atualização). Tudo grátis.
/// </summary>
public sealed class InputsConfigViewModel : GenericConfigViewModel
{
    public InputsConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Inputs, "Inp.Cfg.", settings, overlays, back, SampleRace.Inputs(SampleRace.InputsScenarios[0]))
    {
        OptionEntry[] items =
        [
            Item("thr", i => i.Throttle, (i, v) => i with { Throttle = v }),
            Item("brk", i => i.Brake, (i, v) => i with { Brake = v }),
            Item("clu", i => i.Clutch, (i, v) => i with { Clutch = v }),
            Item("steer", i => i.Steering, (i, v) => i with { Steering = v }),
            Item("steerDeg", i => i.SteeringDegrees, (i, v) => i with { SteeringDegrees = v }),
            Item("trace", i => i.Trace, (i, v) => i with { Trace = v }),
            Item("rpm", i => i.RpmBar, (i, v) => i with { RpmBar = v }),
            Item("gear", i => i.Gear, (i, v) => i with { Gear = v }),
            Item("speed", i => i.Speed, (i, v) => i with { Speed = v }),
            Item("abs", i => i.Abs, (i, v) => i with { Abs = v }),
        ];
        SetGroups(
        [
            new ConfigGroup("items", "Cfg.Items", items, () => ActiveItems(items)),
            new ConfigGroup("graph", "Inp.Cfg.Graph",
            [
                PillRow.Of("Inp.Cfg.Arrange", "Inp.Cfg.Arrange.Desc",
                    [(false, "Inp.Cfg.Together"), (true, "Inp.Cfg.Separate")],
                    () => S.Separate, v => Update(s => s with { Separate = v }), line: "inputs.separate"),
                PillRow.Of("Inp.Cfg.Layout", "Inp.Cfg.Layout.Desc",
                    [(InputsLayout.Both, "Inp.Cfg.Both"), (InputsLayout.Bars, "Inp.Cfg.Bars"), (InputsLayout.Trace, "Inp.Cfg.TraceOnly")],
                    () => S.Layout, v => Update(s => s with { Layout = v }), line: "inputs.layout"),
                PillRow.Of("Inp.Cfg.TraceLen", "Inp.Cfg.TraceLen.Desc", [(3, "3 s"), (5, "5 s"), (10, "10 s")],
                    () => S.TraceSeconds, v => Update(s => s with { TraceSeconds = v }), line: "inputs.traceSeconds"),
                PillRow.Of("Inp.Cfg.Line", null,
                    [(LineThickness.Thin, "Inp.Cfg.Thin"), (LineThickness.Normal, "Inp.Cfg.Normal"), (LineThickness.Thick, "Inp.Cfg.Thick")],
                    () => S.Line, v => Update(s => s with { Line = v }), line: "inputs.line"),
                new SwitchEntry("showPct", () => S.ShowPercent, v => Update(s => s with { ShowPercent = v }),
                    line: "inputs.showPercent"),
            ], () => Loc.Instance.Format("Inp.Cfg.GraphSummary", S.TraceSeconds, Loc.Instance["Inp.Cfg." + S.Line].ToLowerInvariant())),
            new ConfigGroup("wheel", "Inp.Cfg.Wheel",
            [
                PillRow.Of("Inp.Cfg.WheelStyle", "Inp.Cfg.WheelStyle.Desc",
                    [(WheelStyle.Auto, "Inp.Cfg.Wheel.Auto"), (WheelStyle.Round, "Inp.Cfg.Wheel.Round"),
                     (WheelStyle.Formula, "Inp.Cfg.Wheel.Formula"), (WheelStyle.Prototype, "Inp.Cfg.Wheel.Prototype")],
                    () => S.Wheel, v => Update(s => s with { Wheel = v }), line: "inputs.wheel"),
                PillRow.Of("Inp.Cfg.WheelSize", null,
                    [(WheelSize.Small, "Inp.Cfg.Wheel.Small"), (WheelSize.Large, "Inp.Cfg.Wheel.Large")],
                    () => S.WheelSize, v => Update(s => s with { WheelSize = v }), line: "inputs.wheelSize"),
            ], () => Loc.Instance["Inp.Cfg.Wheel." + S.Wheel] + " · " + Loc.Instance["Inp.Cfg.Wheel." + S.WheelSize].ToLowerInvariant()),
            new ConfigGroup(OptionSections.Look, "Std.Cfg.TabLook",
            [
                PillRow.Of("Cfg.RefreshRate", "Inp.Cfg.Rate.Desc", [(30, "30 Hz"), (60, "60 Hz")],
                    () => S.RefreshHz, v => Update(s => s with { RefreshHz = v }), line: "inputs.refreshHz"),
            ]),
        ]);
        SetScenarios(SampleRace.InputsScenarios, SampleRace.Inputs);
    }

    private InputsSettings S => Settings.Profile.Inputs;

    protected override FrameworkElement CreatePreview() =>
        new InputsView(Preview, () => Settings.Profile.Inputs, () => Settings.Settings.Units, () => Settings.Settings.Performance);

    private OptionEntry Item(string key, Func<InputsItems, bool> get, Func<InputsItems, bool, InputsItems> set) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }),
            line: LineKeys.Of("inputs.items", get, set));

    private void Update(Func<InputsSettings, InputsSettings> change) =>
        Settings.UpdateProfile(p => p with { Inputs = change(p.Inputs) });
}
