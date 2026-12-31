using PitWall.Settings;

namespace PitWall.Settings.Tests;

public sealed class ProfileManagerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public ProfileManagerTests()
    {
        _store = new SettingsStore(new AppPaths(_root));
        _store.SaveProfile(Profile.CreateDefault("Padrão"));
    }

    private ProfileManager Manager => new(_store);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void New_profile_is_a_copy_of_the_active_one_with_a_free_name()
    {
        var active = _store.LoadProfile("Padrão").With(OverlayIds.Fuel, OverlayConfig.Default(OverlayIds.Fuel) with { Enabled = true });
        var (created, error) = Manager.Create(active, "Perfil");

        error.Should().Be(ProfileError.None);
        created!.Name.Should().Be("Perfil 2");
        _store.LoadProfile("Perfil 2").Overlay(OverlayIds.Fuel).Enabled.Should().BeTrue();
        Manager.Create(active, "Perfil").Created!.Name.Should().Be("Perfil 3");
    }

    [Fact]
    public void Six_profiles_and_more_without_a_license()
    {
        // GR-020: tudo grátis. Antes o 6º perfil parava no limite de 5 do gratuito; agora nasce, pelo Novo e pelo Duplicar.
        var active = _store.LoadProfile("Padrão");
        for (var i = 0; i < 5; i++)
            Manager.Create(active, "Perfil").Error.Should().Be(ProfileError.None);
        Manager.All().Should().HaveCount(6);

        Manager.Duplicate("Padrão", "cópia").Error.Should().Be(ProfileError.None);
        Manager.Create(active, "Perfil").Error.Should().Be(ProfileError.None);
        Manager.All().Should().HaveCount(8);
        new SettingsStore(new AppPaths(_root)).LoadAllProfiles().Should().HaveCount(8, "todos gravados no disco");
    }

    [Fact]
    public void Duplicate_rename_and_delete()
    {
        Manager.Duplicate("Padrão", "cópia").Created!.Name.Should().Be("Padrão (cópia)");
        Manager.Duplicate("Padrão", "cópia").Created!.Name.Should().Be("Padrão (cópia 2)");

        Manager.Rename("Padrão (cópia)", "GT3 Sprint").Error.Should().Be(ProfileError.None);
        Manager.Rename("GT3 Sprint", "padrão").Error.Should().Be(ProfileError.NameTaken);
        Manager.Rename("GT3 Sprint", "  ").Error.Should().Be(ProfileError.InvalidName);
        Manager.All().Select(p => p.Name).Should().Equal("GT3 Sprint", "Padrão", "Padrão (cópia 2)");

        Manager.Delete("GT3 Sprint").Should().Be(ProfileError.None);
        Manager.Delete("Padrão (cópia 2)").Should().Be(ProfileError.None);
        Manager.Delete("Padrão").Should().Be(ProfileError.LastProfile);
    }

    [Fact]
    public void Next_profile_goes_round_in_alphabetical_order()
    {
        var active = _store.LoadProfile("Padrão");
        Manager.Create(active, "Perfil");
        Manager.Next("Padrão").Should().Be("Perfil 2");
        Manager.Next("Perfil 2").Should().Be("Padrão");
    }
}
