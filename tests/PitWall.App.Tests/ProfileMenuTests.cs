using System.Globalization;
using System.IO;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// O menu do seletor de perfil (docs/03 §Estrutura geral, decisão de 2026-11-18; docs/11 §Perfis): a lista com o
/// "último uso", Novo, Duplicar, Renomear e Excluir sobre o perfil ativo, o contador (sem limite desde o GR-020) e a
/// janelinha "Editar perfil…" com os carros da troca automática. As regras são as do ProfileManager, que não mudou.
/// </summary>
[Collection("Loc")]
public class ProfileMenuTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-profilemenu-" + Guid.NewGuid().ToString("N"));
    private string? _car;

    public ProfileMenuTests() => Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private (ProfileMenuViewModel Menu, SettingsService Settings) Open()
    {
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        // O relógio do menu é o instante em que o perfil foi aberto: "usado hoje" não depende de virar a meia-noite.
        var now = settings.Profile.LastUsedUtc!.Value.ToLocalTime();
        return (new ProfileMenuViewModel(settings, () => _car, () => now), settings);
    }

    private static string[] Names(ProfileMenuViewModel menu) => menu.Profiles.Select(p => p.Name).ToArray();

    [Fact]
    public void Lists_the_profiles_with_the_last_use_and_the_active_one_marked()
    {
        var (menu, settings) = Open();
        menu.Profiles.Should().ContainSingle();
        menu.ActiveName.Should().Be(settings.Profile.Name);
        menu.Profiles[0].IsActive.Should().BeTrue();
        menu.Profiles[0].LastUsed.Should().Be("usado hoje", "abrir o app grava o último uso do perfil ativo");
        menu.CountText.Should().Be("Perfis: 1");
        menu.Message.Should().BeEmpty();
        menu.SelectorName.Should().Be($"Perfil: {settings.Profile.Name}", "o leitor de tela diz que é o seletor de perfil");
    }

    [Theory]
    [InlineData(0, "usado hoje")]
    [InlineData(1, "usado ontem")]
    [InlineData(3, "usado há 3 dias")]
    [InlineData(13, "usado há 13 dias")]
    [InlineData(14, "usado há 2 semanas")]
    public void Last_use_reads_in_days_then_weeks(int daysAgo, string expected)
    {
        var now = new DateTime(2026, 11, 18, 15, 0, 0, DateTimeKind.Local);
        ProfileMenuViewModel.LastUsed(now.AddDays(-daysAgo).ToUniversalTime(), now).Should().Be(expected);
        ProfileMenuViewModel.LastUsed(null, now).Should().Be("nunca usado");
    }

    [Fact]
    public void New_profile_copies_the_active_one_and_becomes_active()
    {
        var (menu, settings) = Open();
        var first = settings.Profile.Name;
        menu.IsOpen = true;
        menu.NewProfileCommand.Execute(null);
        settings.Profile.Name.Should().NotBe(first);
        Names(menu).Should().HaveCount(2).And.Contain(first);
        menu.ActiveName.Should().Be(settings.Profile.Name);
        menu.CountText.Should().Be("Perfis: 2");
    }

    [Fact]
    public void Profiles_have_no_limit_without_a_license()
    {
        // GR-020: tudo grátis. O 6º perfil (o antigo limite era 5) e os seguintes nascem, pelo Novo e pelo Duplicar.
        var (menu, settings) = Open();
        menu.IsOpen = true;
        for (var i = 0; i < 6; i++)
            menu.NewProfileCommand.Execute(null);
        menu.DuplicateCommand.Execute(null);
        settings.Profiles.All().Should().HaveCount(8);
        menu.Profiles.Should().HaveCount(8);
        menu.CountText.Should().Be("Perfis: 8");
        menu.Message.Should().BeEmpty();
    }

    [Fact]
    public void Duplicate_copies_the_active_profile()
    {
        var (menu, settings) = Open();
        var name = settings.Profile.Name;
        menu.DuplicateCommand.Execute(null);
        Names(menu).Should().BeEquivalentTo([name, $"{name} (cópia)"]);
        settings.Profile.Name.Should().Be(name, "duplicar não troca o perfil ativo");
    }

    [Fact]
    public void Rename_keeps_the_profile_active_and_refuses_taken_and_empty_names()
    {
        var (menu, settings) = Open();
        var first = settings.Profile.Name;
        menu.DuplicateCommand.Execute(null);

        menu.StartRenameCommand.Execute(null);
        menu.IsRenaming.Should().BeTrue();
        menu.EditName.Should().Be(first);
        menu.EditName = "GT3 Sprint";
        menu.ConfirmRenameCommand.Execute(null);
        menu.IsRenaming.Should().BeFalse();
        settings.Profile.Name.Should().Be("GT3 Sprint");
        menu.ActiveName.Should().Be("GT3 Sprint");
        Names(menu).Should().Contain("GT3 Sprint").And.NotContain(first);

        menu.StartRenameCommand.Execute(null);
        menu.EditName = $"{first} (cópia)";
        menu.ConfirmRenameCommand.Execute(null);
        menu.Message.Should().Be("Já existe um perfil com esse nome.");
        menu.IsRenaming.Should().BeTrue("o campo fica aberto para corrigir");
        settings.Profile.Name.Should().Be("GT3 Sprint");

        menu.EditName = "   ";
        menu.ConfirmRenameCommand.Execute(null);
        menu.Message.Should().Be("Use de 1 a 40 caracteres.");

        menu.CancelRenameCommand.Execute(null);
        menu.IsRenaming.Should().BeFalse();
    }

    [Fact]
    public void The_last_profile_cannot_be_deleted()
    {
        var (menu, settings) = Open();
        menu.CanDelete.Should().BeFalse();
        menu.DeleteCommand.CanExecute(null).Should().BeFalse();
        // Mesmo chamado direto (o botão está desabilitado): nada sai, e o rodapé diz por quê.
        menu.DeleteCommand.Execute(null);
        menu.DeleteCommand.Execute(null);
        menu.IsConfirmingDelete.Should().BeFalse();
        menu.Message.Should().Be("É preciso ter pelo menos um perfil.");
        settings.Profiles.All().Should().ContainSingle();
    }

    [Fact]
    public void Delete_asks_first_and_then_activates_the_one_left()
    {
        var (menu, settings) = Open();
        var first = settings.Profile.Name;
        menu.NewProfileCommand.Execute(null);
        var second = settings.Profile.Name;
        menu.CanDelete.Should().BeTrue();

        menu.DeleteCommand.Execute(null);
        menu.IsConfirmingDelete.Should().BeTrue();
        settings.Profiles.All().Should().HaveCount(2, "nada é excluído antes de confirmar");
        menu.CancelDeleteCommand.Execute(null);
        menu.IsConfirmingDelete.Should().BeFalse();

        menu.DeleteCommand.Execute(null);
        menu.DeleteCommand.Execute(null);
        Names(menu).Should().Equal(first);
        settings.Profile.Name.Should().Be(first);
        Names(menu).Should().NotContain(second);
        menu.DeleteCommand.CanExecute(null).Should().BeFalse("sobrou um");
    }

    [Fact]
    public void A_switch_outside_the_menu_updates_the_selector_and_the_list_on_open()
    {
        // Ctrl+Shift+P ou a troca por carro, com o menu fechado: o nome do seletor muda na hora; a lista é lida ao abrir.
        var (menu, settings) = Open();
        var first = settings.Profile.Name;
        menu.NewProfileCommand.Execute(null);
        settings.Profiles.Create(settings.Profile, "Fora do menu");
        settings.SwitchProfile(first);
        menu.ActiveName.Should().Be(first);
        menu.SelectorName.Should().Be($"Perfil: {first}");

        menu.IsOpen = true;
        menu.Profiles.Should().HaveCount(3);
        menu.Profiles.Single(p => p.IsActive).Name.Should().Be(first);
        menu.CountText.Should().Be("Perfis: 3");
    }

    [Fact]
    public void Picking_a_profile_switches_and_closes_the_menu()
    {
        var (menu, settings) = Open();
        var first = settings.Profile.Name;
        menu.NewProfileCommand.Execute(null);
        menu.IsOpen = true;
        menu.Profiles.Single(p => p.Name == first).SelectCommand.Execute(null);
        settings.Profile.Name.Should().Be(first);
        menu.IsOpen.Should().BeFalse();
        menu.Profiles.Single(p => p.IsActive).Name.Should().Be(first);
    }

    [Fact]
    public void Edit_profile_opens_the_cars_of_the_active_profile()
    {
        _car = "Ferrari 296 GT3";
        var (menu, settings) = Open();
        ProfileCarsViewModel? cars = null;
        menu.EditRequested += c => cars = c;
        menu.IsOpen = true;
        menu.EditCommand.Execute(null);
        menu.IsOpen.Should().BeFalse();
        cars.Should().NotBeNull();
        cars!.ProfileName.Should().Be(settings.Profile.Name);
        cars.Cars.Should().Be("—");
        cars.CanAddCar.Should().BeTrue();

        cars.AddCarCommand.Execute(null);
        settings.Profile.AutoSwitchCars.Should().Equal("Ferrari 296 GT3");
        cars.Cars.Should().Be("Ferrari 296 GT3");
        cars.CanAddCar.Should().BeFalse("o carro já está no perfil");
        cars.HasCars.Should().BeTrue();

        cars.ClearCarsCommand.Execute(null);
        settings.Profile.AutoSwitchCars.Should().BeEmpty();
        cars.Detach();
    }

    [Fact]
    public void Cars_need_only_a_car_in_the_game()
    {
        // GR-020: a troca por carro é de todos; o "+ Carro atual" só some sem carro no jogo.
        var (menu, _) = Open();
        ProfileCarsViewModel? cars = null;
        menu.EditRequested += c => cars = c;
        menu.EditCommand.Execute(null);
        cars!.CanAddCar.Should().BeFalse("sem jogo aberto não há carro atual");
        cars.Detach();
    }
}
