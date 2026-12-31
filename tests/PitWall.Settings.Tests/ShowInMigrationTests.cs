using System.IO.Compression;
using System.Text.Json;
using PitWall.Core.Rules;
using PitWall.Settings.Backups;

namespace PitWall.Settings.Tests;

/// <summary>
/// "Mostrar em" livre (L.19, decisões do Guilherme de 2026-11-17): a versão 5 do perfil troca as três escolhas fixas por
/// três marcações (Treino, Quali, Corrida), e o "Aparecer" do Radar vai para a configuração dele. Um perfil salvo, ou um
/// backup antigo importado, é convertido sem perder nada.
/// </summary>
public class ShowInMigrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-showin-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    // Como o app gravava até a L.18 (versão 4): as cinco escolhas de antes, o Standings no padrão de então e uma parte do
    // Inputs separado.
    private const string Version4 = """
        {
          "schemaVersion": 4,
          "name": "Antigo",
          "overlays": {
            "standings": { "enabled": true, "showIn": "QualifyAndRace", "scale": 1, "opacityOverride": null, "placement": null },
            "relative": { "enabled": true, "showIn": "InCar", "scale": 1, "opacityOverride": null, "placement": null },
            "fuel": { "enabled": true, "showIn": "RaceOnly", "scale": 1.15, "opacityOverride": 0.8, "placement": null },
            "radar": { "enabled": true, "showIn": "CarsApproaching", "scale": 1, "opacityOverride": null, "placement": null },
            "inputs.pedals": { "enabled": false, "showIn": "InCar", "scale": 0.9, "opacityOverride": null, "placement": null }
          },
          "radar": { "style": "SideBars", "approachCars": 5 }
        }
        """;

    [Fact]
    public void Version_4_profile_keeps_what_it_showed()
    {
        var profile = Migrate(Version4);

        profile.SchemaVersion.Should().Be(5);
        profile.Overlay(OverlayIds.Standings).ShowIn.Should().Be(ShowIn.Qualify | ShowIn.Race, "\"Quali e corrida\"");
        profile.Overlay(OverlayIds.Relative).ShowIn.Should().Be(ShowIn.All, "\"Sempre no carro\"");
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.Race, "\"Só em corrida\"");
        profile.Overlay(OverlayIds.InputsPedals).ShowIn.Should().Be(ShowIn.All);
        profile.Overlay(OverlayIds.Radar).ShowIn.Should().Be(ShowIn.All, "o modo do Radar vira as três marcações");
        profile.Radar.Appear.Should().Be(RadarAppear.CarsApproaching);
        profile.Radar.ApproachCars.Should().Be(5);
        profile.Radar.Style.Should().Be(RadarStyle.SideBars);
        profile.Overlay(OverlayIds.Fuel).Should().Be(new OverlayConfig(true, ShowIn.Race, 1.15, 0.8, null), "o resto não muda");
        profile.Overlays.Values.Should().OnlyContain(c => (c.ShowIn & ~ShowIn.All) == 0, "a marca de leitura não fica");
    }

    [Theory]
    [InlineData("InCar", ShowIn.All, RadarAppear.Always)]
    [InlineData("QualifyAndRace", ShowIn.Qualify | ShowIn.Race, RadarAppear.Always)]
    [InlineData("RaceOnly", ShowIn.Race, RadarAppear.Always)]
    [InlineData("CarsNearby", ShowIn.All, RadarAppear.CarsNearby)]
    [InlineData("CarsApproaching", ShowIn.All, RadarAppear.CarsApproaching)]
    public void Each_old_radar_choice_becomes_marks_and_a_mode(string old, ShowIn marks, RadarAppear appear)
    {
        var profile = Migrate($$"""
            {
              "schemaVersion": 4,
              "name": "Radar",
              "overlays": { "radar": { "enabled": true, "showIn": "{{old}}", "scale": 1, "opacityOverride": null, "placement": null } }
            }
            """);

        profile.Overlay(OverlayIds.Radar).ShowIn.Should().Be(marks);
        profile.Radar.Appear.Should().Be(appear);
    }

    [Fact]
    public void Old_only_race_sessions_rule_becomes_the_race_mark_on_all_nine()
    {
        // A regra automática "Mostrar só em sessões de corrida" saiu na L.19 (decisão do Guilherme de 2026-11-17). Quem a
        // tinha ligada via cada overlay só em corrida: os 9 ficam só com Corrida, também os que não estavam no arquivo, e
        // o Radar mantém o modo dele. As outras regras ficam como estavam.
        var profile = Migrate("""
            {
              "schemaVersion": 4,
              "name": "Só corrida",
              "overlays": {
                "standings": { "enabled": true, "showIn": "QualifyAndRace", "scale": 1, "opacityOverride": null, "placement": null },
                "relative": { "enabled": true, "showIn": "InCar", "scale": 1, "opacityOverride": null, "placement": null },
                "radar": { "enabled": true, "showIn": "CarsNearby", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "rules": { "hideOutOfCar": true, "hideInReplay": false, "onlyRaceSessions": true, "hideWhenGameClosed": true }
            }
            """);

        OverlayIds.All.Select(id => profile.Overlay(id).ShowIn).Should().OnlyContain(s => s == ShowIn.Race);
        profile.Overlays.Keys.Should().Contain(OverlayIds.All);
        profile.Radar.Appear.Should().Be(RadarAppear.CarsNearby);
        profile.Rules.Should().Be(new VisibilitySettings { HideInReplay = false });

        // Para cada sessão, aparece onde aparecia antes (a regra e o "Mostrar em" juntos): só na corrida.
        foreach (var kind in Enum.GetValues<Core.Model.SessionKind>().Where(k => k != Core.Model.SessionKind.Unknown))
            VisibilityRules.InSession(profile.Overlay(OverlayIds.Relative).ShowIn, kind).Should().Be(kind == Core.Model.SessionKind.Race);

        // Gravado de novo, o campo antigo não volta, e o perfil v5 não converte outra vez.
        var json = JsonSerializer.Serialize(profile, JsonStore.Options);
        json.Should().NotContain("onlyRaceSessions");
        var reread = SettingsMigrator.Migrate(JsonSerializer.Deserialize<Profile>(json, JsonStore.Options)!);
        reread.Overlay(OverlayIds.Relative).ShowIn.Should().Be(ShowIn.Race);
    }

    [Fact]
    public void Old_profile_with_the_rule_off_keeps_its_marks()
    {
        var profile = Migrate("""
            {
              "schemaVersion": 4,
              "name": "Sem a regra",
              "overlays": { "relative": { "enabled": true, "showIn": "InCar", "scale": 1, "opacityOverride": null, "placement": null } },
              "rules": { "onlyRaceSessions": false }
            }
            """);
        profile.Overlay(OverlayIds.Relative).ShowIn.Should().Be(ShowIn.All);
    }

    [Fact]
    public void Old_profile_without_the_radar_keeps_the_default_mode()
    {
        // Sem o Radar no arquivo, o app de antes já o usava no padrão (com carro chegando).
        var profile = Migrate("""{ "schemaVersion": 4, "name": "Sem radar", "overlays": {} }""");
        profile.Overlay(OverlayIds.Radar).ShowIn.Should().Be(ShowIn.All);
        profile.Radar.Appear.Should().Be(RadarAppear.CarsApproaching);
    }

    [Fact]
    public void Version_5_profile_keeps_its_radar_mode()
    {
        // Na versão 5 o "Aparecer" já está no arquivo: a conversão não roda de novo.
        var profile = Migrate("""
            {
              "schemaVersion": 5,
              "name": "Novo",
              "overlays": { "radar": { "enabled": true, "showIn": "Qualify, Race", "scale": 1, "opacityOverride": null, "placement": null } },
              "radar": { "appear": "CarsNearby" }
            }
            """);
        profile.Overlay(OverlayIds.Radar).ShowIn.Should().Be(ShowIn.Qualify | ShowIn.Race);
        profile.Radar.Appear.Should().Be(RadarAppear.CarsNearby);
    }

    [Fact]
    public void Saved_profile_writes_the_session_names()
    {
        var store = new SettingsStore(new AppPaths(_root));
        var profile = Profile.CreateDefault("Marcas");
        profile = profile.With(OverlayIds.Sectors, profile.Overlay(OverlayIds.Sectors) with { ShowIn = ShowIn.Practice | ShowIn.Qualify });
        profile = profile with { Radar = profile.Radar with { Appear = RadarAppear.CarsNearby } };
        store.SaveProfile(profile);

        var json = File.ReadAllText(store.ProfilePath("Marcas"));
        json.Should().Contain("\"showIn\": \"Practice, Qualify\"").And.Contain("\"showIn\": \"Practice, Qualify, Race\"")
            .And.Contain("\"appear\": \"CarsNearby\"").And.Contain("\"schemaVersion\": 5");
        json.Should().NotContain("\"InCar\"").And.NotContain("\"showIn\": \"All\"");

        var loaded = store.LoadProfile("Marcas");
        loaded.Overlay(OverlayIds.Sectors).ShowIn.Should().Be(ShowIn.Practice | ShowIn.Qualify);
        loaded.Radar.Appear.Should().Be(RadarAppear.CarsNearby);
    }

    [Theory]
    [InlineData("\"Always\"")]
    [InlineData("\"\"")]
    [InlineData("\"None\"")]
    [InlineData("\"Practice, Sometimes\"")]
    [InlineData("3")]
    [InlineData("{ \"x\": 1 }")]
    [InlineData("[ \"Race\" ]")]
    [InlineData("null")]
    public void Unknown_show_in_opens_with_all_three(string value)
    {
        // Um valor que não existe (como o "Always" que o game-screen.ps1 gravava na L.20) não faz o perfil virar ".bad"
        // nem o overlay sumir: abre com as três marcações, e o resto do perfil é lido.
        var profile = Migrate($$"""
            {
              "schemaVersion": 5,
              "name": "Estranho",
              "overlays": { "delta": { "enabled": true, "showIn": {{value}}, "scale": 1.15, "opacityOverride": null, "placement": null } }
            }
            """);
        profile.Overlay(OverlayIds.Delta).ShowIn.Should().Be(ShowIn.All);
        profile.Overlay(OverlayIds.Delta).Scale.Should().Be(1.15);
    }

    [Fact]
    public void Old_backup_is_converted_when_imported()
    {
        // Um .pwhud gravado antes da L.19 passa pelo mesmo migrador (BackupArchive.Read).
        var profile = ReadBackupWith(Version4);
        profile.SchemaVersion.Should().Be(5);
        profile.Overlay(OverlayIds.Standings).ShowIn.Should().Be(ShowIn.Qualify | ShowIn.Race);
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.Race);
        profile.Radar.Appear.Should().Be(RadarAppear.CarsApproaching);
    }

    [Fact]
    public void Old_backup_with_only_race_sessions_is_converted_when_imported()
    {
        // A marca da regra antiga viaja presa à instância das regras lida (VisibilitySettingsJsonConverter) até o
        // migrador: o BackupArchive.Read tem de migrar o mesmo perfil que leu, senão a conversão some sem aviso.
        var profile = ReadBackupWith("""
            {
              "schemaVersion": 4,
              "name": "Antigo só corrida",
              "overlays": {
                "standings": { "enabled": true, "showIn": "QualifyAndRace", "scale": 1, "opacityOverride": null, "placement": null },
                "relative": { "enabled": true, "showIn": "InCar", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "rules": { "onlyRaceSessions": true }
            }
            """);
        profile.SchemaVersion.Should().Be(5);
        OverlayIds.All.Select(id => profile.Overlay(id).ShowIn).Should().OnlyContain(s => s == ShowIn.Race);
    }

    [Fact]
    public void Version_5_profile_ignores_the_old_rule()
    {
        // Um perfil da versão 5 com o campo antigo (arquivo editado à mão): a guarda "< 5" não converte de novo, e as
        // marcações ficam como estão.
        var profile = Migrate("""
            {
              "schemaVersion": 5,
              "name": "Editado",
              "overlays": {
                "relative": { "enabled": true, "showIn": "Practice, Qualify, Race", "scale": 1, "opacityOverride": null, "placement": null },
                "fuel": { "enabled": true, "showIn": "Practice", "scale": 1, "opacityOverride": null, "placement": null }
              },
              "rules": { "onlyRaceSessions": true }
            }
            """);
        profile.Overlay(OverlayIds.Relative).ShowIn.Should().Be(ShowIn.All);
        profile.Overlay(OverlayIds.Fuel).ShowIn.Should().Be(ShowIn.Practice);
        profile.Overlay(OverlayIds.Delta).ShowIn.Should().Be(ShowIn.All);
    }

    private Profile ReadBackupWith(string profileJson)
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".pwhud");
        BackupArchive.Write(path, BackupContents.All, BackupKind.Export, null, "0.1.0", [Profile.CreateDefault("Antigo")],
            new AppSettings(), DateTime.UtcNow);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            zip.GetEntry("profiles/1.json")!.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("profiles/1.json").Open());
            writer.Write(profileJson);
        }
        return BackupArchive.Read(path).Profiles.Single();
    }

    private Profile Migrate(string json)
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(file, json);
        var profile = JsonStore.Load(file, () => new Profile { Name = "padrão do app" });
        File.Exists(file + ".bad").Should().BeFalse("o perfil abre inteiro");
        profile.Name.Should().NotBe("padrão do app");
        return SettingsMigrator.Migrate(profile);
    }

    [Fact]
    public void Format_lists_the_sessions_in_order() =>
        JsonSerializer.Serialize(new OverlayConfig(true, ShowIn.Race | ShowIn.Practice, 1, null, null), JsonStore.Options)
            .Should().Contain("\"showIn\": \"Practice, Race\"");
}
