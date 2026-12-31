using PitWall.Core.Calc;

namespace PitWall.Settings.Tests;

/// <summary>
/// Melhorias dos overlays C (2026-11-15): um perfil criado do zero nasce com a escala do monitor principal
/// (docs/05 §5.23) e um perfil salvo mantém a dele; a barra de RPM do Inputs nasce ligada, também num perfil salvo
/// sem o campo.
/// </summary>
public class NewProfileScaleTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-scale-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>O ultrawide 5120×1440 a 100 %, o monitor principal do Guilherme: 100 % (o teto, desde 2026-11-27).</summary>
    private SettingsStore Ultrawide() =>
        new(new AppPaths(_root), () => InitialOverlayScale.For(1440, 1.0));

    /// <summary>Uma 1920×1080 a 100 %: 85 % (a regra de 2026-11-27).</summary>
    private SettingsStore Fhd() =>
        new(new AppPaths(_root), () => InitialOverlayScale.For(1080, 1.0));

    [Fact]
    public void New_profile_on_a_1080_screen_starts_at_85_percent()
    {
        var profile = Fhd().LoadProfile("Padrão");

        foreach (var id in OverlayIds.WithParts)
            profile.Overlay(id).Scale.Should().Be(0.85, id + " nasce com a escala do monitor, as partes do Inputs também");
        profile.Overlay(OverlayIds.Standings).Enabled.Should().BeTrue("o resto do padrão não muda");
        profile.Overlay(OverlayIds.Relative).Enabled.Should().BeFalse();
        profile.Overlay(OverlayIds.InputsWheel).Placement.Should().BeNull();
    }

    [Fact]
    public void New_profile_on_a_1440_screen_stays_at_100_percent()
    {
        // Até 2026-11-27, 115 %; agora nenhum perfil novo passa de 100 % ("Não passar de 100%").
        var profile = Ultrawide().LoadProfile("Padrão");
        foreach (var id in OverlayIds.WithParts)
            profile.Overlay(id).Scale.Should().Be(1.0);
        profile.Overlays.Keys.Should().BeEquivalentTo(OverlayIds.All, "a 100 % o perfil fica igual ao de antes");
    }

    [Fact]
    public void Store_without_a_monitor_keeps_100_percent() =>
        new SettingsStore(new AppPaths(_root)).LoadProfile("Padrão").Overlay(OverlayIds.Relative).Scale.Should().Be(1.0);

    [Fact]
    public void Saved_profile_keeps_its_scale_and_everything_else()
    {
        // Um perfil como o app gravava até 2026-11-15: escalas de 100 % e 90 %, posição salva, Inputs sem "rpmBar".
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(Path.Combine(_root, "profiles", "Corrida.json"), """
            {
              "schemaVersion": 2,
              "name": "Corrida",
              "overlays": {
                "standings": { "enabled": true, "showIn": "QualifyAndRace", "scale": 1, "opacityOverride": null,
                  "placement": { "monitorDevice": "\\\\.\\DISPLAY2", "monitorX": 0, "monitorY": 0, "monitorWidth": 5120,
                    "monitorHeight": 1440, "relX": 0.01, "relY": 0.05, "monitorId": "id-uw" } },
                "relative": { "enabled": true, "showIn": "InCar", "scale": 0.9, "opacityOverride": 0.6, "placement": null },
                "inputs": { "enabled": true, "showIn": "InCar", "scale": 1.15, "opacityOverride": null, "placement": null }
              },
              "inputs": {
                "items": { "throttle": true, "brake": false, "clutch": true, "steering": true, "trace": true,
                  "gear": true, "speed": false, "abs": true, "steeringDegrees": true },
                "traceSeconds": 10
              }
            }
            """);

        // Numa tela em que um perfil novo nasceria a 85 %: o salvo não muda (a regra é só para perfil novo).
        var profile = Fhd().LoadProfile("Corrida");

        File.Exists(Path.Combine(_root, "profiles", "Corrida.json.bad")).Should().BeFalse("o perfil abre inteiro");
        profile.Overlay(OverlayIds.Standings).Scale.Should().Be(1.0, "perfil salvo mantém a escala");
        profile.Overlay(OverlayIds.Standings).Placement!.MonitorId.Should().Be("id-uw");
        profile.Overlay(OverlayIds.Relative).Scale.Should().Be(0.9);
        profile.Overlay(OverlayIds.Relative).OpacityOverride.Should().Be(0.6);
        profile.Overlay(OverlayIds.Inputs).Scale.Should().Be(1.15);
        profile.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.0, "overlay que faltava no arquivo usa o padrão, não a do monitor");
        profile.Overlay(OverlayIds.InputsWheel).Scale.Should().Be(1.0);

        var items = profile.Inputs.Items;
        (items.Brake, items.Speed, items.Clutch, items.SteeringDegrees).Should().Be((false, false, true, true));
        profile.Inputs.TraceSeconds.Should().Be(10);
        items.RpmBar.Should().BeTrue("o campo novo nasce ligado");
    }

    [Fact]
    public void Rpm_bar_is_on_by_default_and_a_saved_choice_stays()
    {
        new InputsSettings().Items.RpmBar.Should().BeTrue();
        Profile.CreateDefault().Inputs.Items.RpmBar.Should().BeTrue();

        var store = Fhd();
        var off = store.LoadProfile("Padrão") with { Inputs = new InputsSettings { Items = new InputsItems { RpmBar = false } } };
        store.SaveProfile(off);
        store.LoadProfile("Padrão").Inputs.Items.RpmBar.Should().BeFalse();
        store.LoadProfile("Padrão").Overlay(OverlayIds.Delta).Scale.Should().Be(0.85, "a escala gravada volta igual");
    }

    [Fact]
    public void Old_profile_without_the_wheel_column_does_not_get_an_empty_one()
    {
        // Perfil da v2 (antes da barra) com volante, marcha, velocidade e ABS/TC desligados: com a barra ligada, a
        // coluna do volante (ou a janela "Inputs · volante") apareceria vazia num carro sem luzes de troca.
        var profile = LoadV2("""
            "items": { "throttle": true, "brake": true, "steering": false, "trace": true,
              "gear": false, "speed": false, "abs": false },
            "separate": true
            """);

        profile.SchemaVersion.Should().Be(Profile.CurrentSchemaVersion);
        profile.Inputs.Items.RpmBar.Should().BeFalse();
        profile.Inputs.ShowsWheelColumn().Should().BeFalse();
        profile.Inputs.ShowsPart(OverlayIds.InputsWheel).Should().BeFalse("a janela do volante continua sem aparecer");
        profile.Inputs.ShowsPart(OverlayIds.InputsTrace).Should().BeTrue();
    }

    [Theory]
    [InlineData("steering")]
    [InlineData("gear")]
    [InlineData("speed")]
    [InlineData("abs")]
    public void Old_profile_with_something_in_the_wheel_column_gets_the_bar(string item)
    {
        var items = string.Join(", ", new[] { "steering", "gear", "speed", "abs" }.Select(i => $"\"{i}\": {(i == item ? "true" : "false")}"));
        var profile = LoadV2($"\"items\": {{ {items} }}");
        profile.Inputs.Items.RpmBar.Should().BeTrue();
        profile.Inputs.ShowsWheelColumn().Should().BeTrue();
    }

    [Fact]
    public void Saved_choice_after_the_migration_stays()
    {
        // Um perfil já na v3 com tudo da coluna desligado e a barra ligada (a pessoa quis só a barra) não é mexido.
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(Path.Combine(_root, "profiles", "V3.json"), """
            { "schemaVersion": 3, "name": "V3", "inputs": { "items": { "steering": false, "gear": false, "speed": false,
              "abs": false, "rpmBar": true } } }
            """);
        Ultrawide().LoadProfile("V3").Inputs.Items.RpmBar.Should().BeTrue();
    }

    private Profile LoadV2(string inputs)
    {
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
        File.WriteAllText(Path.Combine(_root, "profiles", "Antigo.json"),
            "{ \"schemaVersion\": 2, \"name\": \"Antigo\", \"inputs\": { " + inputs + " } }");
        var profile = Ultrawide().LoadProfile("Antigo");
        File.Exists(Path.Combine(_root, "profiles", "Antigo.json.bad")).Should().BeFalse("o perfil abre inteiro");
        return profile;
    }

    [Fact]
    public void Rpm_bar_alone_keeps_the_wheel_column()
    {
        var onlyRpm = new InputsSettings
        {
            Items = new InputsItems { Steering = false, Gear = false, Speed = false, Abs = false, RpmBar = true },
        };
        onlyRpm.ShowsWheelColumn().Should().BeTrue();
        (onlyRpm with { Items = onlyRpm.Items with { RpmBar = false } }).ShowsWheelColumn().Should().BeFalse();
    }
}
