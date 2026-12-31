using System.IO;
using PitWall.App.Services;
using PitWall.Settings;

namespace PitWall.App.Tests;

/// <summary>
/// O resumo da introdução só diz "pela altura da sua tela" quando o perfil nasceu nesta abertura (docs/05 §5.23): com
/// um perfil que já existia (só o settings.json foi apagado), a escala é a salva.
/// </summary>
public class NewProfileStartTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-newstart-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private SettingsService Open() => new(new SettingsStore(new AppPaths(_root), () => 1.15));

    [Fact]
    public void First_start_creates_the_profile_with_the_monitor_scale()
    {
        var settings = Open();
        settings.StartedWithNewProfile.Should().BeTrue();
        settings.Profile.Overlay(OverlayIds.Relative).Scale.Should().Be(1.15);
    }

    [Fact]
    public void Existing_profile_without_settings_json_is_not_new()
    {
        var first = Open();
        first.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with { Scale = 0.9 }));
        // O construtor não grava o settings.json: grava aqui, para o cenário ser o de verdade (o arquivo existia e foi
        // apagado, com o perfil ainda na pasta).
        first.Update(s => s);
        var settingsFile = new AppPaths(_root).SettingsFile;
        File.Exists(settingsFile).Should().BeTrue();
        File.Delete(settingsFile);
        File.Exists(settingsFile).Should().BeFalse();

        var settings = Open();
        settings.Settings.OnboardingDone.Should().BeFalse("a introdução volta, como numa primeira abertura");
        settings.StartedWithNewProfile.Should().BeFalse();
        settings.Profile.Overlay(OverlayIds.Relative).Scale.Should().Be(0.9, "a escala salva fica");
    }
}
