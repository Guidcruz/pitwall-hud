using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.App.Tests;

/// <summary>
/// As 9 telas de configurar, como o MainViewModel as cria, numa pasta de dados de teste e sem janela: o OverlayManager
/// não abre nada (sem Start, sem overlays registrados), e a prévia só nasce no SetActive.
/// </summary>
internal sealed class ConfigScreens
{
    /// <param name="targetMonitor">A tela dos overlays (a do OverlayManager; nula = a principal).</param>
    public ConfigScreens(string dataDir, OverlayPack? pack = OverlayPack.Essential,
        Func<IReadOnlyList<PitWall.Overlays.Native.MonitorInfo>, PitWall.Overlays.Native.MonitorInfo>? targetMonitor = null)
    {
        Settings = new SettingsService(new SettingsStore(new AppPaths(dataDir)));
        if (pack is { } p)
            Settings.UpdateProfile(profile => OverlayPacks.Apply(profile, p));
        Overlays = new OverlayManager(null!, () => Settings.Profile, Settings.SaveProfile, () => Settings.Settings,
            NullLogger.Instance, targetMonitor, () => ClockMs);
        History = new FuelHistoryStore(new AppPaths(dataDir));
    }

    /// <summary>
    /// O relógio do OverlayManager (a tela dos overlays guardada por 5 s): parado até o teste mandar andar, para nenhum
    /// teste depender do relógio de verdade (auditoria de 27/11, C4).
    /// </summary>
    public long ClockMs { get; set; }

    public SettingsService Settings { get; }
    public OverlayManager Overlays { get; }
    public FuelHistoryStore History { get; }
    public int BackCount { get; private set; }

    public OverlayConfigViewModel Create(string id, FakeHotkeys? hotkeys = null)
    {
        OverlayConfigViewModel vm = id switch
        {
            OverlayIds.Standings => new StandingsConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Relative => new RelativeConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Fuel => new FuelConfigViewModel(Settings, Overlays, Back, () => null, History),
            OverlayIds.Inputs => new InputsConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Session => new SessionConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Delta => new DeltaConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Radar => new RadarConfigViewModel(Settings, Overlays, Back),
            OverlayIds.Map => new MapConfigViewModel(Settings, Overlays, Back, () => null),
            _ => new SectorsConfigViewModel(Settings, Overlays, Back),
        };
        vm.HotkeyRecorder = hotkeys;
        return vm;
    }

    private void Back() => BackCount++;

    /// <summary>Uma pasta de dados nova dentro de <paramref name="root"/>.</summary>
    public static string NewDir(string root) => Path.Combine(root, Guid.NewGuid().ToString("N"));
}
