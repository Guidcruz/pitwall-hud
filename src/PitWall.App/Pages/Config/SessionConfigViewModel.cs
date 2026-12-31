using System.Windows;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Session;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Sessão e clima (docs/04 §5, mockup Session.dc.html): seções Itens exibidos, Vento e unidades, Quando
/// aparece e Aparência (o layout). Tudo grátis.
/// </summary>
public sealed class SessionConfigViewModel : GenericConfigViewModel
{
    public SessionConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Session, "Ses.Cfg.", settings, overlays, back, SampleRace.Session(SampleRace.SessionScenarios[0]))
    {
        OptionEntry[] items =
        [
            Item("track", i => i.Track, (i, v) => i with { Track = v }),
            Item("session", i => i.SessionType, (i, v) => i with { SessionType = v }),
            Item("time", i => i.TimeRemaining, (i, v) => i with { TimeRemaining = v }),
            Item("laps", i => i.LapsRemaining, (i, v) => i with { LapsRemaining = v }),
            Item("temps", i => i.Temperatures, (i, v) => i with { Temperatures = v }),
            Item("trend", i => i.Trend, (i, v) => i with { Trend = v }),
            Item("wind", i => i.Wind, (i, v) => i with { Wind = v }),
            Item("wet", i => i.Wetness, (i, v) => i with { Wetness = v }),
            Item("humidity", i => i.Humidity, (i, v) => i with { Humidity = v }),
            Item("sof", i => i.Sof, (i, v) => i with { Sof = v }),
            Item("tod", i => i.TimeOfDay, (i, v) => i with { TimeOfDay = v }),
        ];
        SetGroups(
        [
            new ConfigGroup("items", "Cfg.Items", items, () => ActiveItems(items)),
            new ConfigGroup("options", "Ses.Cfg.WindSection",
            [
                PillRow.Of("Ses.Cfg.WindRef", "Ses.Cfg.WindRef.Desc",
                    [(WindReference.Car, "Ses.Cfg.ToCar"), (WindReference.North, "Ses.Cfg.ToNorth")],
                    () => S.Wind, v => Update(s => s with { Wind = v }), line: "session.wind"),
                new InfoRow("Ses.Cfg.Units", () => Loc.Instance["Ses.Cfg.Units.Value"]),
            ], () => Loc.Instance[S.Wind == WindReference.Car ? "Ses.Cfg.ToCar" : "Ses.Cfg.ToNorth"]),
            // O layout é visual: vai para a Aparência (docs/03 §9).
            new ConfigGroup(OptionSections.Look, "Std.Cfg.TabLook",
            [
                PillRow.Of("Ses.Cfg.Layout", "Ses.Cfg.Layout.Desc",
                    [(SessionLayout.Vertical, "Ses.Cfg.Vertical"), (SessionLayout.Horizontal, "Ses.Cfg.Horizontal")],
                    () => S.Layout, v => Update(s => s with { Layout = v }), line: "session.layout"),
            ]),
        ]);
        SetScenarios(SampleRace.SessionScenarios, SampleRace.Session);
    }

    private SessionSettings S => Settings.Profile.Session;

    protected override FrameworkElement CreatePreview() =>
        new SessionView(Preview, () => Settings.Profile.Session, () => Settings.Settings.Units);

    private OptionEntry Item(string key, Func<SessionItems, bool> get, Func<SessionItems, bool, SessionItems> set) =>
        new(key, () => get(S.Items), v => Update(s => s with { Items = set(s.Items, v) }),
            line: LineKeys.Of("session.items", get, set));

    private void Update(Func<SessionSettings, SessionSettings> change) =>
        Settings.UpdateProfile(p => p with { Session = change(p.Session) });
}
