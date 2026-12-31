using System.Windows;
using PitWall.App.Services;
using PitWall.Core.Tracking;
using PitWall.Overlays.Delta;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Delta (docs/04 §6, mockup Delta.dc.html): seções Itens exibidos, Referência e escala, Quando aparece e
/// Aparência (a largura). Tudo grátis.
/// </summary>
public sealed class DeltaConfigViewModel : GenericConfigViewModel
{
    public DeltaConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Delta, "Dlt.Cfg.", settings, overlays, back, SampleRace.Delta(SampleRace.DeltaScenarios[0]))
    {
        OptionEntry[] items =
        [
            Item("bar", i => i.Bar, (i, v) => i with { Bar = v }),
            Item("num", i => i.Number, (i, v) => i with { Number = v }),
            Item("ref", i => i.Reference, (i, v) => i with { Reference = v }),
            Item("pred", i => i.Predicted, (i, v) => i with { Predicted = v }),
            Item("sectors", i => i.Sectors, (i, v) => i with { Sectors = v }),
        ];
        SetGroups(
        [
            new ConfigGroup("items", "Cfg.Items", items, () => ActiveItems(items)),
            new ConfigGroup("reference", "Dlt.Cfg.RefGroup",
            [
                PillRow.Of("Dlt.Cfg.Compare", "Dlt.Cfg.Compare.Desc",
                    Enum.GetValues<DeltaReference>().Select(r => (r, "Dlt.Ref." + r)),
                    () => S.Reference, v => Update(s => s with { Reference = v }), line: "delta.reference"),
                PillRow.Of("Dlt.Cfg.Range", "Dlt.Cfg.Range.Desc", [(0.5, "0.5"), (1.0, "1"), (2.0, "2")],
                    () => S.Range, v => Update(s => s with { Range = v }), RangeText, line: "delta.range"),
                new SwitchEntry("colorNum", () => S.ColorNumber, v => Update(s => s with { ColorNumber = v }),
                    line: "delta.colorNumber"),
            ], () => Loc.Instance["Dlt.Ref." + S.Reference]),
            new ConfigGroup(OptionSections.Look, "Std.Cfg.TabLook",
            [
                PillRow.Of("Dlt.Cfg.Width", null,
                    [(DeltaWidth.Narrow, "Dlt.Cfg.Narrow"), (DeltaWidth.Normal, "Dlt.Cfg.Normal"), (DeltaWidth.Wide, "Dlt.Cfg.Wide")],
                    () => S.Width, v => Update(s => s with { Width = v }), line: "delta.width"),
            ]),
        ]);
        SetScenarios(SampleRace.DeltaScenarios, SampleRace.Delta);
    }

    private DeltaSettings S => Settings.Profile.Delta;

    protected override FrameworkElement CreatePreview() => new DeltaView(Preview, () => Settings.Profile.Delta);

    /// <summary>"±0,5 s" na cultura do app.</summary>
    private static string RangeText(string value) =>
        "±" + double.Parse(value, System.Globalization.CultureInfo.InvariantCulture).ToString("0.#", Loc.Instance.Culture) + " s";

    private OptionEntry Item(string key, Func<DeltaItems, bool> get, Func<DeltaItems, bool, DeltaItems> set) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }),
            line: LineKeys.Of("delta.items", get, set));

    private void Update(Func<DeltaSettings, DeltaSettings> change) =>
        Settings.UpdateProfile(p => p with { Delta = change(p.Delta) });
}
