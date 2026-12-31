using PitWall.Settings;

namespace PitWall.Settings.Tests;

public class AutoProfileSwitchTests
{
    private static readonly Profile[] Profiles =
    [
        Profile.CreateDefault("GT3") with { AutoSwitchCars = ["Ferrari 296 GT3", "BMW M4 GT3"] },
        Profile.CreateDefault("Endurance") with { AutoSwitchCars = ["Porsche 963 GTP"] },
        Profile.CreateDefault(),
    ];

    [Theory]
    [InlineData("Ferrari 296 GT3", "GT3")]
    [InlineData("ferrari 296 gt3 ", "GT3")]
    [InlineData("Porsche 963 GTP", "Endurance")]
    [InlineData("Mazda MX-5 Cup", null)]
    [InlineData("", null)]
    public void Finds_the_profile_of_a_car(string car, string? profile) =>
        AutoProfileSwitch.ProfileFor(Profiles, car).Should().Be(profile);

    [Fact]
    public void A_car_belongs_to_one_profile_only()
    {
        var changed = AutoProfileSwitch.AssignCar(Profiles, "Endurance", "BMW M4 GT3");

        changed.Select(p => p.Name).Should().BeEquivalentTo("GT3", "Endurance");
        changed.Single(p => p.Name == "GT3").AutoSwitchCars.Should().Equal("Ferrari 296 GT3");
        changed.Single(p => p.Name == "Endurance").AutoSwitchCars.Should().Equal("Porsche 963 GTP", "BMW M4 GT3");
    }

    [Fact]
    public void Assigning_a_car_already_there_changes_nothing() =>
        AutoProfileSwitch.AssignCar(Profiles, "GT3", "Ferrari 296 GT3").Should().BeEmpty();
}
