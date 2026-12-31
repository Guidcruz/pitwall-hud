using PitWall.Core.Rules;

namespace PitWall.Settings.Tests;

/// <summary>
/// Padrões novos de 2026-11-15 (melhorias dos overlays B): o Combustível "Sempre no carro" e o Delta mínimo (sem volta
/// prevista e sem setores). Valem para perfil novo e para perfil sem o campo; um perfil salvo mantém o que tem.
/// </summary>
public class OverlayDefaultsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-defaults-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void New_profile_shows_fuel_in_car_and_the_minimal_delta()
    {
        var profile = Profile.CreateDefault();
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.All);
        // L.19 (decisão de 2026-11-17): as três marcações nos 9, inclusive o Standings (era "Quali e corrida").
        OverlayIds.All.Select(id => profile.Overlay(id).ShowIn).Should().OnlyContain(s => s == ShowIn.All);
        OverlayIds.All.Select(id => OverlayConfig.Default(id).ShowIn).Should().OnlyContain(s => s == ShowIn.All);
        profile.Radar.Appear.Should().Be(RadarAppear.CarsApproaching, "L.16: com carro chegando");

        var items = profile.Delta.Items;
        (items.Bar, items.Number, items.Reference).Should().Be((true, true, true));
        items.Predicted.Should().BeFalse();
        items.Sectors.Should().BeFalse();
    }

    [Fact]
    public void Saved_profile_keeps_race_only_and_the_full_delta()
    {
        // Como o app gravava até 2026-11-14: o perfil traz o "Mostrar em" de cada overlay e os itens todos.
        var profile = Load("""
            {
              "schemaVersion": 2,
              "name": "Padrão",
              "overlays": {
                "fuel": { "enabled": true, "showIn": "RaceOnly", "scale": 1.15, "opacityOverride": null, "placement": null },
                "delta": { "enabled": true, "showIn": "InCar", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "delta": {
                "items": { "bar": true, "number": true, "reference": true, "predicted": true, "sectors": true },
                "reference": "EventBest",
                "range": 2
              },
              "fuel": { "marginLaps": 2 }
            }
            """);

        profile.Name.Should().Be("Padrão");
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.Race, "\"Só em corrida\" vira a marcação Corrida (L.19)");
        profile.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.15);
        profile.Delta.Items.Predicted.Should().BeTrue();
        profile.Delta.Items.Sectors.Should().BeTrue();
        profile.Delta.Reference.Should().Be(Core.Tracking.DeltaReference.EventBest);
        profile.Delta.Range.Should().Be(2);
        profile.Fuel.MarginLaps.Should().Be(2);
    }

    [Fact]
    public void Profile_without_the_fields_gets_the_new_defaults()
    {
        var profile = Load("""
            {
              "schemaVersion": 2,
              "name": "Padrão",
              "overlays": {
                "standings": { "enabled": true, "showIn": "QualifyAndRace", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "delta": { "items": { "bar": false, "number": true, "reference": true }, "range": 0.5 }
            }
            """);

        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.All);
        profile.Delta.Items.Bar.Should().BeFalse("o que estava salvo continua");
        profile.Delta.Items.Predicted.Should().BeFalse();
        profile.Delta.Items.Sectors.Should().BeFalse();
        profile.Delta.Range.Should().Be(0.5);
    }

    [Fact]
    public void New_profile_answers_each_question_once()
    {
        // Padrões dos overlays 1 (2026-11-15): cada overlay responde uma pergunta, sem repetir informação.
        var p = Profile.CreateDefault();

        // PAD-STD-1: tipo de sessão, temp. da pista, temp. do ar e SOF em cima; rodapé vazio.
        Shown(p.Standings.Info, InfoPosition.Top).Should().Equal("stype", "ttemp", "atemp", "sof");
        Shown(p.Standings.Info, InfoPosition.Bottom).Should().BeEmpty();
        Shown(p.Standings.Info, InfoPosition.Hidden).Should()
            .BeEquivalentTo("track", "time", "lap", "laps", "inc", "myir", "wet", "tod", "pitproj", "wind");
        // PAD-REL-1: título, tempo restante, volta e incidentes; sem rodapé.
        p.Relative.Title.Should().BeTrue();
        Shown(p.Relative.Info, InfoPosition.Top).Should().Equal("time", "lap", "inc");
        Shown(p.Relative.Info, InfoPosition.Bottom).Should().BeEmpty();
        // Os 14 itens (13 e o Vento, da L.16, oculto) continuam nas duas listas, uma vez cada (a aba Informações lista
        // todos).
        p.Standings.Info.Select(i => i.Key).Should().OnlyHaveUniqueItems().And.HaveCount(14);
        p.Relative.Info.Select(i => i.Key).Should().BeEquivalentTo(p.Standings.Info.Select(i => i.Key));

        // PAD-STD-2: pneu só o ícone, com o stint em voltas ao lado.
        p.Standings.Tire.Should().Be(TireFormat.Icon);
        p.Standings.Columns.Tire.Should().BeTrue();
        p.Standings.Columns.Stint.Should().BeTrue();
        p.Standings.Stint.Should().Be(StintFormat.Laps);

        // PAD-SES-1: pista, temperaturas com tendência, vento e condição.
        var s = p.Session.Items;
        (s.Track, s.Temperatures, s.Trend, s.Wind, s.Wetness).Should().Be((true, true, true, true, true));
        (s.SessionType, s.TimeRemaining, s.LapsRemaining, s.Sof, s.Humidity, s.TimeOfDay)
            .Should().Be((false, false, false, false, false, false));

        // PAD-FUEL-1: a grade com 4 blocos.
        var f = p.Fuel.Items;
        (f.LapsInTank, f.Average, f.LastLap, f.LapsRemaining).Should().Be((true, true, true, true));
        (f.Stops, f.Stretch).Should().Be((false, false));

        // PAD-INP-1 e PAD-RAD-1/2/3.
        p.Inputs.ShowPercent.Should().BeFalse();
        (p.Radar.WarningText, p.Radar.ClassColors, p.Radar.FasterCarBehind).Should().Be((false, false, false));
        (p.Radar.SideZones, p.Radar.Style).Should().Be((true, RadarStyle.TopView));
        p.Radar.Appear.Should().Be(RadarAppear.CarsApproaching, "L.16: com carro chegando, 3 carros");
        p.Radar.ApproachCars.Should().Be(3);
    }

    [Fact]
    public void Saved_profile_keeps_its_bars_and_items()
    {
        // Como o app gravava até 2026-11-15: todos os campos no arquivo, com os padrões de antes.
        var profile = Load("""
            {
              "schemaVersion": 3,
              "name": "Padrão",
              "standings": {
                "tire": "IconAge",
                "info": [
                  { "key": "track", "position": "Top" }, { "key": "stype", "position": "Top" },
                  { "key": "time", "position": "Top" }, { "key": "lap", "position": "Bottom" },
                  { "key": "inc", "position": "Bottom" }, { "key": "pitproj", "position": "Bottom" }
                ]
              },
              "relative": {
                "info": [ { "key": "lap", "position": "Top" }, { "key": "myir", "position": "Bottom" } ]
              },
              "session": { "items": { "sessionType": true, "timeRemaining": true, "lapsRemaining": true, "sof": true } },
              "fuel": { "items": { "stops": true, "stretch": true } },
              "inputs": { "showPercent": true },
              "radar": { "warningText": true, "classColors": true, "fasterCarBehind": true }
            }
            """);

        profile.Standings.Tire.Should().Be(TireFormat.IconAge);
        Shown(profile.Standings.Info, InfoPosition.Top).Should().Equal("track", "stype", "time");
        Shown(profile.Standings.Info, InfoPosition.Bottom).Should().Equal("lap", "inc", "pitproj");
        Shown(profile.Relative.Info, InfoPosition.Bottom).Should().Equal("myir");
        var s = profile.Session.Items;
        (s.SessionType, s.TimeRemaining, s.LapsRemaining, s.Sof).Should().Be((true, true, true, true));
        (profile.Fuel.Items.Stops, profile.Fuel.Items.Stretch).Should().Be((true, true));
        profile.Inputs.ShowPercent.Should().BeTrue();
        (profile.Radar.WarningText, profile.Radar.ClassColors, profile.Radar.FasterCarBehind).Should().Be((true, true, true));
    }

    [Fact]
    public void Saved_radar_keeps_its_show_in_and_opens_with_three_cars()
    {
        // Como o app gravava antes da L.16: o Radar em "só com carros próximos", sem a distância.
        var profile = SettingsMigrator.Migrate(Load("""
            {
              "schemaVersion": 3,
              "name": "Padrão",
              "overlays": {
                "radar": { "enabled": true, "showIn": "CarsNearby", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "radar": { "style": "TopView", "size": "Medium", "sideZones": true }
            }
            """));

        // Perfil salvo fica com o que tem: desde a L.19, o modo vai para o "Aparecer" e as três sessões ficam marcadas.
        profile.Radar.Appear.Should().Be(RadarAppear.CarsNearby, "perfil salvo fica com o que tem");
        profile.Overlay(OverlayIds.Radar).ShowIn.Should().Be(ShowIn.All);
        profile.Radar.ApproachCars.Should().Be(3);
        (profile.Radar with { ApproachCars = 4 }).ApproachCarsOrDefault.Should().Be(3, "valor fora das escolhas vale o padrão");
        (profile.Radar with { ApproachCars = 5 }).ApproachCarsOrDefault.Should().Be(5);

        // O valor de leitura não vai para o arquivo; a escolha vai.
        var json = System.Text.Json.JsonSerializer.Serialize(new RadarSettings { ApproachCars = 5 }, JsonStore.Options);
        json.Should().Contain("\"approachCars\": 5").And.NotContain("OrDefault");
    }

    [Fact]
    public void Saved_profile_keeps_seeing_the_pit_math()
    {
        // "Mostrar a conta" do Combustível (L.17, PAD-FUEL-2) nasce desligado; um perfil gravado antes da opção (v3) já
        // mostrava a conta e continua mostrando. Um da versão 4 fica com o que gravou.
        Profile.CreateDefault().Fuel.Items.PitMath.Should().BeFalse();
        SettingsMigrator.Migrate(Load("""{ "schemaVersion": 3, "name": "Padrão", "fuel": { "items": { "stops": true } } }"""))
            .Fuel.Items.Should().Match<FuelItems>(i => i.PitMath && i.Stops);
        var current = $$"""{ "schemaVersion": {{Profile.CurrentSchemaVersion}}, "name": "Padrão", "fuel": { "items": { "pitMath": false } } }""";
        SettingsMigrator.Migrate(Load(current)).Fuel.Items.PitMath.Should().BeFalse();
        Profile.CurrentSchemaVersion.Should().Be(5);
    }

    private static IEnumerable<string> Shown(IReadOnlyList<InfoItem> items, InfoPosition position) =>
        items.Where(i => i.Position == position).Select(i => i.Key);

    private Profile Load(string json)
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, "Padrão.json");
        File.WriteAllText(file, json);
        var profile = JsonStore.Load(file, () => new Profile { Name = "padrão do app" });
        File.Exists(file + ".bad").Should().BeFalse("o perfil abre inteiro");
        return profile;
    }
}
