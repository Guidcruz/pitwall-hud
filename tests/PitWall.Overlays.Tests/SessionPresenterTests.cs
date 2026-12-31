using System.Globalization;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Session;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Tests;

/// <summary>Itens do Sessão e clima com os cenários do mockup Session.dc.html.</summary>
[Collection("Loc")]
public class SessionPresenterTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    /// <summary>Os itens do mockup; o padrão de um perfil novo mudou em 2026-11-15 (teste abaixo).</summary>
    private static readonly SessionSettings Mockup = new()
    {
        Items = new SessionItems { SessionType = true, TimeRemaining = true, LapsRemaining = true, Sof = true },
    };

    public SessionPresenterTests()
    {
        Loc.Instance.SetCulture(Pt);
    }

    [Fact]
    public void Defaults_answer_how_the_track_is()
    {
        // PAD-SES-1: pista no cabeçalho, temperaturas com a tendência, vento e condição. O tipo de sessão e o SOF ficam
        // no Standings, o tempo restante no Relative.
        var d = Build(Dry(), settings: new SessionSettings());
        d.Track.Should().Be("Interlagos · GP");
        d.SessionType.Should().BeEmpty();
        d.Tiles.Select(x => x.Key).Should().Equal("track", "air", "wind", "wet");
        d.Tiles[0].Sub.Should().Be("▲ +3° nos últimos 20 min");
    }

    [Fact]
    public void Dry_scenario_matches_the_mockup()
    {
        var d = Build(Dry());
        d.Track.Should().Be("Interlagos · GP");
        d.TrackShort.Should().Be("Interlagos");
        d.SessionType.Should().Be("CORRIDA");

        var t = d.Tiles.ToDictionary(x => x.Key);
        t.Keys.Should().Equal("time", "laps", "track", "air", "wind", "wet", "sof");
        t["time"].Value.Should().Be("1:12:40");
        t["time"].Sub.Should().BeEmpty("a legenda parada \"corrida por tempo\" saiu (PAD-SES-2)");
        t["laps"].Value.Should().Be("~49");
        t["laps"].Sub.Should().Be("estimado pelo ritmo");
        t["track"].Value.Should().Be("38°C");
        t["track"].Sub.Should().Be("▲ +3° nos últimos 20 min");
        t["track"].SubTone.Should().Be(Tone.Warm);
        t["air"].Value.Should().Be("24°C");
        t["wind"].Value.Should().Be("12 km/h");
        t["wind"].Sub.Should().BeEmpty("\"em relação ao seu carro\", o padrão, saiu (PAD-SES-2)");
        t["wind"].WindDegrees.Should().BeApproximately(65, 1e-6);
        t["wet"].Value.Should().Be("Seca");
        t["wet"].Sub.Should().Be("céu limpo");
        t["wet"].ValueTone.Should().Be(Tone.Normal);
        t["sof"].Value.Should().Be("2,9k");
        t["sof"].Sub.Should().Be("32 pilotos");
    }

    [Fact]
    public void Rain_scenario_cools_the_track_and_colors_the_condition()
    {
        var snap = Dry();
        snap = snap with
        {
            Weather = snap.Weather with
            {
                TrackTempC = 29,
                AirTempC = 21,
                WindSpeedMs = 18 / 3.6,
                WindDirRad = Rad(230),
                Wetness = TrackWetness.LightlyWet,
                Skies = 2,
                PrecipitationPct = 60,
                HumidityPct = 88,
            },
        };
        var d = Build(snap, trend: new TempTrend(-4, 20), settings: Mockup with
        {
            Items = Mockup.Items with { Humidity = true },
        });

        var t = d.Tiles.ToDictionary(x => x.Key);
        t["track"].Sub.Should().Be("▼ −4° nos últimos 20 min");
        t["track"].SubTone.Should().Be(Tone.Cool);
        t["wind"].Value.Should().Be("18 km/h");
        t["wind"].WindDegrees.Should().BeApproximately(140, 1e-6);
        t["wet"].Value.Should().Be("Pouco molhada");
        t["wet"].Sub.Should().Be("muito nublado · 60% chuva");
        t["wet"].ValueTone.Should().Be(Tone.Cool);
        t["humidity"].Value.Should().Be("88%");
    }

    [Fact]
    public void Units_follow_the_settings()
    {
        var d = Build(Dry(), units: new UnitSettings { Temperature = TemperatureUnit.Fahrenheit, Speed = SpeedUnit.Mph });
        var t = d.Tiles.ToDictionary(x => x.Key);
        t["track"].Value.Should().Be("100°F");
        t["track"].Sub.Should().Be("▲ +5° nos últimos 20 min");
        t["wind"].Value.Should().Be("7 mph");
    }

    [Fact]
    public void Wind_points_north_when_asked_or_without_the_car_heading()
    {
        var north = Build(Dry(), settings: Mockup with { Wind = WindReference.North });
        var wind = north.Tiles.Single(x => x.Key == "wind");
        wind.WindDegrees.Should().BeApproximately(155, 1e-6);
        wind.Sub.Should().Be("em relação ao norte");

        var snap = Dry();
        var outOfCar = Build(snap with { Player = snap.Player with { YawNorthRad = null } });
        outOfCar.Tiles.Single(x => x.Key == "wind").Sub.Should().Be("em relação ao norte");
    }

    [Fact]
    public void Short_trend_and_steady_track()
    {
        SessionPresenter.Trend(new TempTrend(1.2, 7.4), TemperatureUnit.Celsius, Pt).Text
            .Should().Be("▲ +1° nos últimos 7 min");
        SessionPresenter.Trend(new TempTrend(0.3, 20), TemperatureUnit.Celsius, Pt)
            .Should().Be(("estável nos últimos 20 min", Tone.Muted));
        SessionPresenter.Trend(null, TemperatureUnit.Celsius, Pt).Text.Should().BeEmpty();
    }

    [Fact]
    public void Lap_race_shows_the_laps_left_from_the_game()
    {
        var snap = Dry();
        snap = snap with
        {
            Session = snap.Session with { IsTimed = false, TotalLaps = 30 },
            State = snap.State with { LapsRemaining = 12, TimeRemainingSec = null },
        };
        var t = Build(snap).Tiles.ToDictionary(x => x.Key);
        t.Should().NotContainKey("time");
        t["laps"].Value.Should().Be("12");
        t["laps"].Sub.Should().BeEmpty();
    }

    [Fact]
    public void Hidden_items_are_left_out()
    {
        var settings = Mockup with
        {
            Items = Mockup.Items with { Track = false, SessionType = false, Wind = false, Sof = false, TimeOfDay = true },
        };
        var d = Build(Dry(), settings: settings);
        d.Track.Should().BeEmpty();
        d.SessionType.Should().BeEmpty();
        d.Tiles.Select(x => x.Key).Should().Equal("time", "laps", "track", "air", "wet", "tod");
        d.Tiles.Single(x => x.Key == "tod").Value.Should().Be("14:32");
    }

    private static SessionDisplay Build(RaceSnapshot snap, TempTrend? trend = null, SessionSettings? settings = null,
        UnitSettings? units = null) =>
        SessionPresenter.Build(new SessionContext(snap, trend ?? new TempTrend(3, 20), 48.3, 2912, 32),
            settings ?? Mockup, units ?? new UnitSettings(), Pt);

    private static double Rad(double degrees) => degrees * Math.PI / 180;

    /// <summary>Cenário "Seco" do mockup: corrida por tempo em Interlagos, carro apontando para o leste.</summary>
    private static RaceSnapshot Dry()
    {
        var session = SessionInfo.Empty with
        {
            Kind = SessionKind.Race,
            TrackName = "Interlagos",
            TrackConfig = "GP",
            IsTimed = true,
        };
        var player = new PlayerState(50, 0.5, null, 100, 100, 0, 0, 0, 0, 0, 0, 0, false, 1, 0, 0,
            null, null, null, null, null, null, null, 0, 0, PitServiceRequest.None, true, false, true, NearbyCars.Clear,
            Rad(90), null);
        return new RaceSnapshot(1, 100, DateTime.UnixEpoch, session,
            new SessionState(1, SessionPhase.Racing, RaceFlags.Green, 1 * 3600 + 12 * 60 + 40, null, 14 * 3600 + 32 * 60, false),
            new WeatherState(38, 24, 12 / 3.6, Rad(155), 54, 0, 0, TrackWetness.Dry, 0),
            player, [], 0);
    }
}
