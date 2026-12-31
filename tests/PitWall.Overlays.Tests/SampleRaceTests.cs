using PitWall.Core.Model;
using PitWall.Overlays.Preview;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>A corrida de exemplo das prévias tem os números do mockup do Combustível.</summary>
public class SampleRaceTests
{
    [Fact]
    public void Fuel_laps_average_like_the_mockup()
    {
        var laps = SampleRace.Fuel("normal").PlayerLaps;
        laps.Last!.FuelUsed.Should().Be(2.91);
        laps.AverageFuel(3, true).Should().BeApproximately(2.88, 0.0001);
        laps.AverageFuel(5, true).Should().BeApproximately(2.84, 0.0001);
        laps.AverageFuel(10, true).Should().BeApproximately(2.86, 0.0001);
        laps.AverageFuel(0, true).Should().BeApproximately(2.90, 0.0005);
    }

    [Theory]
    [InlineData("normal", 41, 90, 61.4)]
    [InlineData("low", 59, 90, 5.2)]
    [InlineData("sprint", 12, 30, 60.2)]
    [InlineData("tight", 12, 30, 51.0)]
    public void Fuel_scenes_match_the_mockup(string scenario, int lap, int totalLaps, double fuel)
    {
        var scene = SampleRace.Fuel(scenario);
        scene.Snapshot.Player.Lap.Should().Be(lap);
        scene.Snapshot.Player.LapDistPct.Should().Be(0.4);
        scene.Snapshot.Player.FuelLiters.Should().Be(fuel);
        scene.Snapshot.Session.TotalLaps.Should().Be(totalLaps);
        scene.Snapshot.Session.IsTimed.Should().BeFalse();
        scene.PlayerLaps.Laps.Should().HaveCount(lap - 1);
    }

    [Fact]
    public void Edit_mode_shows_one_race_in_all_nine_overlays()
    {
        // PAD-GER-3: no modo edição, as tabelas mostravam "Volta 40" numa corrida por tempo, o Combustível "Volta 41 / 90"
        // e o Sessão "~59 voltas restantes" contra 49,6 no Combustível. As cenas de cada overlay no modo edição (as de
        // App.xaml.cs) são agora a mesma corrida: 90 voltas, você na volta 41, 50 restantes pelo jogo, 1:12:40 no relógio.
        var scenes = new (string Overlay, PreviewScene Scene)[]
        {
            ("standings", SampleRace.Race()),
            ("relative", SampleRace.Relative()),
            ("inputs", SampleRace.Inputs(SampleRace.InputsScenarios[0])),
            ("fuel", SampleRace.Fuel(SampleRace.FuelScenarios[0])),
            ("session", SampleRace.Session(SampleRace.SessionScenarios[0])),
            ("delta", SampleRace.Delta(SampleRace.DeltaScenarios[0])),
            ("radar", SampleRace.Radar(SampleRace.RadarScenarios[^1])),
            ("map", SampleRace.Map(SampleRace.MapScenarios[0])),
            ("sectors", SampleRace.Sectors(SampleRace.SectorsScenarios[0])),
        };
        foreach (var (overlay, scene) in scenes)
        {
            var snap = scene.Snapshot;
            (snap.Player.Lap, snap.Player.LapCompleted).Should().Be((41, 40), overlay);
            snap.PlayerCar!.Lap.Should().Be(41, overlay);
            (snap.Session.IsTimed, snap.Session.TotalLaps).Should().Be((false, 90), overlay);
            (snap.State.LapsRemaining, snap.State.TimeRemainingSec).Should().Be((50, 1 * 3600 + 12 * 60 + 40), overlay);
        }

        // O Sessão mostra as 50 do jogo; o Combustível, a distância até a bandeirada: as 50 menos os 40 % da volta 41.
        var fuel = SampleRace.Fuel("normal").Snapshot;
        (fuel.Session.TotalLaps!.Value - fuel.Player.LapCompleted - fuel.Player.LapDistPct).Should().BeApproximately(49.6, 1e-9);
        var session = Session.SessionPresenter.Build(new Session.SessionContext(SampleRace.Session("dry").Snapshot, null, null, 0, 0),
            new SessionSettings { Items = new SessionItems { LapsRemaining = true } }, new UnitSettings(),
            System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        session.Tiles.Single(t => t.Key == Session.SessionPresenter.Laps).Value.Should().Be("50");
    }

    [Fact]
    public void Previews_use_the_name_from_the_onboarding()
    {
        try
        {
            SampleRace.PlayerName = "Marina da Costa";
            var me = SampleRace.Race().Snapshot.PlayerCar!.Driver;
            me.Name.Should().Be("Marina da Costa");
            me.ShortName.Should().Be("M. da Costa");

            SampleRace.PlayerName = "Alex";
            SampleRace.Race().Snapshot.PlayerCar!.Driver.Name.Should().Be("Alex");

            SampleRace.PlayerName = "";
            SampleRace.Race().Snapshot.PlayerCar!.Driver.Name.Should().Be(SampleRace.DefaultPlayerName);
        }
        finally
        {
            SampleRace.PlayerName = SampleRace.DefaultPlayerName;
        }
    }

    [Fact]
    public void Pre_race_has_no_laps_yet()
    {
        var scene = SampleRace.Fuel("pre");
        scene.PlayerLaps.Laps.Should().BeEmpty();
        scene.Snapshot.State.Phase.Should().Be(SessionPhase.ParadeLaps);
    }
}
