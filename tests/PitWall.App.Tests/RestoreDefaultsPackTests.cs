using System.IO;
using PitWall.App.Services;
using PitWall.Settings;

namespace PitWall.App.Tests;

/// <summary>
/// Configurações › Restaurar padrões (L.16): o perfil novo volta para o pacote do perfil ativo, com os overlays e a
/// configuração dele; um perfil sem pacote (de antes da L.16) volta como antes, só com o Standings.
/// </summary>
public class RestoreDefaultsPackTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-restore-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private SettingsService Open() => new(new SettingsStore(new AppPaths(_root)));

    [Fact]
    public void Complete_profile_comes_back_complete()
    {
        var settings = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Complete));
        settings.UpdateProfile(p => p with { Standings = new StandingsSettings() });

        settings.RestoreDefaults();

        settings.Profile.Pack.Should().Be(OverlayPack.Complete);
        settings.Profile.EnabledCount.Should().Be(9);
        settings.Profile.Standings.Columns.Best.Should().BeTrue("o Completo volta para o tudo ligado");
        settings.Profile.Radar.WarningText.Should().BeTrue();
    }

    [Fact]
    public void Essential_profile_comes_back_essential_with_the_factory_defaults()
    {
        var settings = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Essential) with
        {
            Standings = p.Standings with { Around = 4 },
        });

        settings.RestoreDefaults();

        settings.Profile.Pack.Should().Be(OverlayPack.Essential);
        OverlayPacks.Match(settings.Profile).Should().Be(OverlayPack.Essential);
        settings.Profile.Standings.Should().BeEquivalentTo(new StandingsSettings());
    }

    [Fact]
    public void Profile_without_a_pack_comes_back_as_before()
    {
        var settings = Open();
        settings.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with { Enabled = true }));

        settings.RestoreDefaults();

        settings.Profile.Pack.Should().BeNull();
        OverlayIds.All.Where(id => settings.Profile.Overlay(id).Enabled).Should().Equal(OverlayIds.Standings);
    }

    [Fact]
    public void Bar_options_follow_the_units_and_the_session()
    {
        var settings = Open();
        settings.BarOptions().Should().Be(new Overlays.Common.InfoBarOptions(Core.Formatting.SpeedUnit.Kmh, WindReference.Car));
        settings.Update(s => s with
        {
            Units = s.Units with { Speed = Core.Formatting.SpeedUnit.Mph, Temperature = Core.Formatting.TemperatureUnit.Fahrenheit },
        });
        settings.UpdateProfile(p => p with { Session = p.Session with { Wind = WindReference.North } });
        settings.BarOptions().Should().Be(new Overlays.Common.InfoBarOptions(Core.Formatting.SpeedUnit.Mph, WindReference.North,
            Core.Formatting.TemperatureUnit.Fahrenheit));
    }
}
