using System.Windows;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Sectors;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Setores (docs/04 §9): seções Itens exibidos (as linhas), Comparação, Quando aparece e Aparência (o
/// layout). Tudo grátis.
/// </summary>
public sealed class SectorsConfigViewModel : GenericConfigViewModel
{
    public SectorsConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Sectors, "Sec.Cfg.", settings, overlays, back, SampleRace.Sectors(SampleRace.SectorsScenarios[0]))
    {
        OptionEntry[] items =
        [
            Item("cur", i => i.Current, (i, v) => i with { Current = v }),
            Item("last", i => i.Last, (i, v) => i with { Last = v }),
            Item("best", i => i.Best, (i, v) => i with { Best = v }),
            Item("fastest", i => i.Fastest, (i, v) => i with { Fastest = v }),
            Item("lap", i => i.LapColumn, (i, v) => i with { LapColumn = v }),
            Item("ideal", i => i.Ideal, (i, v) => i with { Ideal = v }),
        ];
        SetGroups(
        [
            new ConfigGroup("items", "Cfg.Items", items, () => ActiveItems(items)),
            new ConfigGroup("compare", "Sec.Cfg.CompareGroup",
            [
                PillRow.Of("Sec.Cfg.Compare", "Sec.Cfg.Compare.Desc",
                    [(SectorsCompare.Class, "Sec.Cfg.Compare.Class"), (SectorsCompare.Session, "Sec.Cfg.Compare.Session")],
                    () => S.Compare, v => Update(s => s with { Compare = v }), line: "sectors.compare"),
                PillRow.Of("Sec.Cfg.Values", "Sec.Cfg.Values.Desc",
                    [(SectorsValues.Times, "Sec.Cfg.Values.Times"), (SectorsValues.Differences, "Sec.Cfg.Values.Differences")],
                    () => S.Values, v => Update(s => s with { Values = v }), line: "sectors.values"),
            ], () => Loc.Instance["Sec.Cfg.Compare." + S.Compare].ToLowerInvariant() + " · "
                     + Loc.Instance["Sec.Cfg.Values." + S.Values].ToLowerInvariant()),
            new ConfigGroup(OptionSections.Look, "Std.Cfg.TabLook",
            [
                PillRow.Of("Sec.Cfg.Layout", "Sec.Cfg.Layout.Desc",
                    [(SectorsLayout.Vertical, "Sec.Cfg.Vertical"), (SectorsLayout.Horizontal, "Sec.Cfg.Horizontal")],
                    () => S.Layout, v => Update(s => s with { Layout = v }), line: "sectors.layout"),
            ]),
        ]);
        SetScenarios(SampleRace.SectorsScenarios, SampleRace.Sectors);
    }

    private SectorsSettings S => Settings.Profile.Sectors;

    protected override FrameworkElement CreatePreview() => new SectorsView(Preview, () => Settings.Profile.Sectors);

    private OptionEntry Item(string key, Func<SectorsItems, bool> get, Func<SectorsItems, bool, SectorsItems> set) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }),
            line: LineKeys.Of("sectors.items", get, set));

    private void Update(Func<SectorsSettings, SectorsSettings> change) =>
        Settings.UpdateProfile(p => p with { Sectors = change(p.Sectors) });
}
