using PitWall.Core.Calc;

namespace PitWall.Settings.Tests;

/// <summary>
/// A "Tela dos overlays" (L.20, decisões do Guilherme de 2026-11-16) mora no settings.json, porque é do PC e não do
/// perfil: "Na tela do jogo" por padrão, também num settings.json de antes dela, e a pergunta ainda não feita.
/// </summary>
public class OverlayScreenSettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-screen-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Settings_from_before_the_choice_start_on_the_game_screen()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{ \"schemaVersion\": 2, \"onboardingDone\": true }");

        var screen = new SettingsStore(new AppPaths(_root)).LoadApp().OverlayScreen;

        screen.Mode.Should().Be(OverlayScreenMode.Game);
        screen.Monitor.Should().BeNull();
        screen.GamePromptDone.Should().BeFalse("quem atualiza também recebe a pergunta, uma vez");
    }

    [Fact]
    public void Chosen_screen_round_trips_in_the_settings_file()
    {
        var store = new SettingsStore(new AppPaths(_root));
        var chosen = new OverlayScreenSettings
        {
            Mode = OverlayScreenMode.Monitor,
            Monitor = new MonitorRef(@"\\.\DISPLAY28", -343, 1440, 5120, 1440, @"\\?\DISPLAY#LGUW#5&1&0&UID4352"),
            GamePromptDone = true,
        };

        store.SaveApp(new AppSettings { OverlayScreen = chosen });

        store.LoadApp().OverlayScreen.Should().Be(chosen);
        File.ReadAllText(Path.Combine(_root, "settings.json")).Should().Contain("\"overlayScreen\"").And.Contain("\"Monitor\"");
    }

    [Fact]
    public void Store_keeps_the_last_settings_it_read_or_wrote()
    {
        // O perfil que nasce na abertura pega a tela dos overlays daqui, sem reler o settings.json.
        var store = new SettingsStore(new AppPaths(_root));
        store.LastApp.Should().BeNull();
        var chosen = new AppSettings { OverlayScreen = new OverlayScreenSettings { Mode = OverlayScreenMode.Monitor } };

        store.SaveApp(chosen);
        store.LastApp.Should().BeSameAs(chosen);
        var other = new SettingsStore(new AppPaths(_root));
        var loaded = other.LoadApp();
        other.LastApp.Should().BeSameAs(loaded);
    }

    [Fact]
    public void New_profile_can_take_the_scale_of_another_screen()
    {
        // Introdução da primeira abertura: o perfil nasceu no ultrawide (100 %) e a pessoa escolheu a 1080p a 125 % (70 %;
        // a regra de 2026-11-27).
        var born = Profile.CreateDefault("Padrão", InitialOverlayScale.For(1440, 1.0));
        born = born.With(OverlayIds.Relative, born.Overlay(OverlayIds.Relative) with { Enabled = true });

        var rescaled = born.WithInitialScale(InitialOverlayScale.For(1080, 1.25));

        foreach (var id in OverlayIds.WithParts)
            rescaled.Overlay(id).Scale.Should().Be(0.70, id + " vai junto, as partes do Inputs também");
        rescaled.Overlay(OverlayIds.Relative).Enabled.Should().BeTrue("só a escala muda");
        rescaled.WithInitialScale(1.0).Overlay(OverlayIds.InputsWheel).Scale.Should().Be(1.0, "e volta, se a pessoa voltar");
    }
}
