using PitWall.Settings;

namespace PitWall.Settings.Tests;

/// <summary>
/// Pacotes da introdução (L.16, decisões de 2026-11-15 e 2026-11-16): Mínimo = Standings, Relative e Radar; Essencial =
/// Standings, Relative, Combustível, Radar e Mapa; Completo = os 9, com o "tudo ligado". O perfil lembra o pacote, e o
/// "Restaurar padrão" volta para a configuração dele.
/// </summary>
public class OverlayPacksTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-packs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Packs_turn_on_their_overlays()
    {
        var profile = Profile.CreateDefault();
        Enabled(OverlayPacks.Apply(profile, OverlayPack.Minimal)).Should()
            .Equal(OverlayIds.Standings, OverlayIds.Relative, OverlayIds.Radar);
        Enabled(OverlayPacks.Apply(profile, OverlayPack.Essential)).Should()
            .Equal(OverlayIds.Standings, OverlayIds.Relative, OverlayIds.Fuel, OverlayIds.Radar, OverlayIds.Map);
        Enabled(OverlayPacks.Apply(profile, OverlayPack.Complete)).Should().Equal(OverlayIds.All);
        foreach (var pack in Enum.GetValues<OverlayPack>())
        {
            OverlayPacks.Match(OverlayPacks.Apply(profile, pack)).Should().Be(pack);
            OverlayPacks.Apply(profile, pack).Pack.Should().Be(pack, "o perfil lembra o pacote");
        }
        // O padrão (só o Standings) não é nenhum dos conjuntos, e um perfil novo não tem pacote.
        OverlayPacks.Match(profile).Should().BeNull();
        profile.Pack.Should().BeNull();
        // O Sessão só no Completo (decisão de 2026-11-15).
        OverlayPacks.Ids(OverlayPack.Essential).Should().NotContain(OverlayIds.Session);
    }

    [Fact]
    public void Essential_keeps_what_the_person_already_set()
    {
        var profile = Profile.CreateDefault();
        profile = profile.With(OverlayIds.Fuel, profile.Overlay(OverlayIds.Fuel) with { Scale = 1.15 }) with
        {
            Standings = profile.Standings with { Around = 3 },
        };

        var applied = OverlayPacks.Apply(profile, OverlayPack.Essential);

        applied.Overlay(OverlayIds.Fuel).Scale.Should().Be(1.15);
        applied.Standings.Around.Should().Be(3, "Mínimo e Essencial usam os padrões de fábrica, e não desfazem um ajuste");
        OverlayPacks.Apply(applied, OverlayPack.Minimal).Standings.Around.Should().Be(3);
    }

    [Fact]
    public void Minimal_and_essential_use_the_factory_defaults()
    {
        foreach (var pack in new OverlayPack?[] { null, OverlayPack.Minimal, OverlayPack.Essential })
        {
            PackDefaults.Standings(pack).Should().BeEquivalentTo(new StandingsSettings());
            PackDefaults.Relative(pack).Should().BeEquivalentTo(new RelativeSettings());
            PackDefaults.Inputs(pack).Should().BeEquivalentTo(new InputsSettings());
            PackDefaults.Fuel(pack).Should().BeEquivalentTo(new FuelSettings());
            PackDefaults.Session(pack).Should().BeEquivalentTo(new SessionSettings());
            PackDefaults.Delta(pack).Should().BeEquivalentTo(new DeltaSettings());
            PackDefaults.Radar(pack).Should().BeEquivalentTo(new RadarSettings());
            PackDefaults.Map(pack).Should().BeEquivalentTo(new TrackMapSettings());
            PackDefaults.Sectors(pack).Should().BeEquivalentTo(new SectorsSettings());
        }
    }

    [Fact]
    public void Complete_turns_everything_on()
    {
        var p = OverlayPacks.Apply(Profile.CreateDefault(), OverlayPack.Complete);

        // Standings: todas as colunas (a Tendência segue a regra de apoiador de sempre); pneu só com o ícone.
        var c = p.Standings.Columns;
        new[] { c.Status, c.Overall, c.Gained, c.Number, c.Flag, c.Car, c.IRating, c.IRatingDelta, c.License, c.Pit, c.Tire,
            c.Stint, c.Last, c.Best, c.Gap, c.Interval, c.Trend }.Should().AllBeEquivalentTo(true);
        p.Standings.Tire.Should().Be(TireFormat.Icon);
        // Barras: topo e rodapé do Standings e do Relative, sem repetir entre os dois.
        Shown(p.Standings.Info, InfoPosition.Top).Should().Equal("stype", "ttemp", "atemp", "wet", "wind", "sof");
        Shown(p.Standings.Info, InfoPosition.Bottom).Should().Equal("track", "tod", "pitproj");
        Shown(p.Relative.Info, InfoPosition.Top).Should().Equal("time", "lap", "inc");
        Shown(p.Relative.Info, InfoPosition.Bottom).Should().Equal("laps", "myir");
        p.Relative.Title.Should().BeTrue();
        p.Relative.Columns.Trend.Should().BeTrue();
        p.Standings.Info.Select(i => i.Key).Should().BeEquivalentTo(StandingsInfo.Defaults().Select(i => i.Key));
        p.Relative.Info.Select(i => i.Key).Should().BeEquivalentTo(StandingsInfo.Defaults().Select(i => i.Key));

        // Sessão: todos os itens.
        var s = p.Session.Items;
        new[] { s.Track, s.SessionType, s.TimeRemaining, s.LapsRemaining, s.Temperatures, s.Trend, s.Wind, s.Wetness,
            s.Humidity, s.Sof, s.TimeOfDay }.Should().AllBeEquivalentTo(true);

        // Inputs: com o %, a embreagem e os graus; o volante pequeno.
        p.Inputs.ShowPercent.Should().BeTrue();
        var i = p.Inputs.Items;
        new[] { i.Throttle, i.Brake, i.Clutch, i.Steering, i.Trace, i.Gear, i.Speed, i.Abs, i.SteeringDegrees, i.RpmBar }
            .Should().AllBeEquivalentTo(true);
        p.Inputs.WheelSize.Should().Be(WheelSize.Small);

        // Delta: com a volta prevista e os setores.
        var d = p.Delta.Items;
        (d.Bar, d.Number, d.Reference, d.Predicted, d.Sectors).Should().Be((true, true, true, true, true));

        // Combustível: os 6 blocos (e todos os outros itens).
        var f = p.Fuel.Items;
        new[] { f.Bar, f.LapsInTank, f.Average, f.LastLap, f.LapsRemaining, f.Stops, f.Add, f.Window, f.PositionAfterPit,
            f.Stretch, f.Strategy }.Should().AllBeEquivalentTo(true);

        // Radar: cor por classe, texto de aviso e seta de trás; sem som.
        (p.Radar.ClassColors, p.Radar.WarningText, p.Radar.FasterCarBehind, p.Radar.Sound).Should().Be((true, true, true, false));

        // Mapa: com o número nos carros (e as marcas de setor).
        var m = p.Map.Items;
        new[] { m.HighlightMe, m.ClassColors, m.Numbers, m.PitLane, m.FinishLine, m.Sectors }.Should().AllBeEquivalentTo(true);

        // Setores: todas as linhas.
        var t = p.Sectors.Items;
        new[] { t.Current, t.Last, t.Best, t.Fastest, t.LapColumn, t.Ideal }.Should().AllBeEquivalentTo(true);
    }

    [Fact]
    public void Leaving_complete_goes_back_to_the_factory_defaults()
    {
        var complete = OverlayPacks.Apply(Profile.CreateDefault(), OverlayPack.Complete);
        // Na volta (rever a introdução e escolher outro), a família dos padrões muda: a configuração volta à de fábrica.
        var essential = OverlayPacks.Apply(complete, OverlayPack.Essential);
        essential.Standings.Should().BeEquivalentTo(new StandingsSettings());
        essential.Radar.Should().BeEquivalentTo(new RadarSettings());
        essential.Pack.Should().Be(OverlayPack.Essential);
        // Escolher o Completo de novo num perfil Completo não desfaz um ajuste.
        var tweaked = complete with { Standings = complete.Standings with { Around = 0 } };
        OverlayPacks.Apply(tweaked, OverlayPack.Complete).Standings.Around.Should().Be(0);
    }

    [Fact]
    public void Restore_goes_back_to_the_pack_of_the_profile()
    {
        var complete = OverlayPacks.Apply(Profile.CreateDefault(), OverlayPack.Complete);
        var tweaked = complete with
        {
            Standings = complete.Standings with { Columns = new StandingsColumns() },
            Radar = complete.Radar with { WarningText = false },
            Fuel = complete.Fuel with { Items = new FuelItems(), MandatoryStopBySeries = new() { [42] = true } },
        };

        var restored = PackDefaults.Reset(tweaked, OverlayIds.Standings);
        restored.Standings.Columns.Best.Should().BeTrue("o Completo volta para o tudo ligado");
        restored.Radar.WarningText.Should().BeFalse("só o overlay restaurado muda");
        PackDefaults.Reset(tweaked, OverlayIds.Radar).Radar.WarningText.Should().BeTrue();
        var fuel = PackDefaults.Reset(tweaked, OverlayIds.Fuel).Fuel;
        (fuel.Items.Stops, fuel.Items.Stretch).Should().Be((true, true));
        fuel.MandatoryStopFor(42).Should().BeTrue("a parada obrigatória é por série, não aparência");

        // Mínimo, Essencial e perfil sem pacote: os padrões de fábrica.
        foreach (var pack in new OverlayPack?[] { null, OverlayPack.Minimal, OverlayPack.Essential })
        {
            var other = tweaked with { Pack = pack };
            PackDefaults.Reset(other, OverlayIds.Standings).Standings.Should().BeEquivalentTo(new StandingsSettings());
            PackDefaults.Reset(other, OverlayIds.Radar).Radar.Should().BeEquivalentTo(new RadarSettings());
        }
        PackDefaults.Reset(tweaked, "desconhecido").Should().BeSameAs(tweaked);
    }

    [Fact]
    public void Profile_remembers_its_pack_on_disk()
    {
        var store = new SettingsStore(new AppPaths(_root));
        store.SaveProfile(OverlayPacks.Apply(Profile.CreateDefault("Testes"), OverlayPack.Complete));
        store.LoadProfile("Testes").Pack.Should().Be(OverlayPack.Complete);

        // Perfil salvo sem o campo: nulo, os padrões de fábrica.
        Directory.CreateDirectory(Path.GetDirectoryName(store.ProfilePath("Antigo"))!);
        File.WriteAllText(store.ProfilePath("Antigo"), """{ "schemaVersion": 3, "name": "Antigo" }""");
        store.LoadProfile("Antigo").Pack.Should().BeNull();
    }

    [Fact]
    public void Saved_profile_gets_the_wind_item_hidden()
    {
        // Perfil gravado antes do Vento (L.16): a lista de 13 itens ganha o Vento no fim, oculto, e o resto não muda;
        // sem ele, a aba Informações não teria como ligá-lo. Uma lista nula vira a de fábrica do overlay.
        var store = new SettingsStore(new AppPaths(_root));
        Directory.CreateDirectory(Path.GetDirectoryName(store.ProfilePath("Antigo"))!);
        File.WriteAllText(store.ProfilePath("Antigo"), """
            {
              "schemaVersion": 3,
              "name": "Antigo",
              "standings": { "info": [ { "key": "track", "position": "Top" }, { "key": "sof", "position": "Bottom" } ] },
              "relative": { "info": null }
            }
            """);

        var profile = store.LoadProfile("Antigo");

        profile.Standings.Info.Take(2).Should().Equal(new InfoItem("track", InfoPosition.Top), new InfoItem("sof", InfoPosition.Bottom));
        profile.Standings.Info.Should().Contain(new InfoItem(StandingsInfo.Wind, InfoPosition.Hidden));
        profile.Standings.Info.Skip(2).Should().OnlyContain(i => i.Position == InfoPosition.Hidden);
        profile.Standings.Info.Select(i => i.Key).Should().OnlyHaveUniqueItems().And.HaveCount(14);
        profile.Relative.Info.Should().Equal(RelativeSettings.Defaults());

        // Já com todos, a lista é a mesma.
        var full = StandingsInfo.Defaults();
        StandingsInfo.WithMissing(full, full).Should().BeSameAs(full);
    }

    [Fact]
    public void New_profile_copies_the_pack_of_the_active_one()
    {
        var store = new SettingsStore(new AppPaths(_root));
        var active = OverlayPacks.Apply(Profile.CreateDefault(), OverlayPack.Complete);
        store.SaveProfile(active);
        var (created, error) = new ProfileManager(store).Create(active, "Perfil");
        error.Should().Be(ProfileError.None);
        created!.Pack.Should().Be(OverlayPack.Complete);
    }

    [Fact]
    public void Edit_mode_script_writes_the_same_packs()
    {
        // tools/qa/edit-mode.ps1 -Pack monta o perfil sem o app: os overlays de cada pacote e, no Completo, o
        // pack-complete.json. Os dois precisam bater com o código, senão a conferência na tela mede outra coisa.
        var qa = Path.Combine(RepoRoot(), "tools", "qa");
        var script = File.ReadAllText(Path.Combine(qa, "edit-mode.ps1"));
        foreach (var (name, pack) in new[] { ("Minimal", OverlayPack.Minimal), ("Essential", OverlayPack.Essential), ("Complete", OverlayPack.Complete) })
            script.Should().Contain($"\"{name}\" = @({string.Join(", ", OverlayPacks.Ids(pack).Select(id => $"\"{id}\""))})");
        // O perfil na versão atual (Qa_scripts_write_profiles_in_the_current_version) e o app recompilado antes da foto
        // (L.17).
        script.Should().Contain("\"\"schemaVersion\"\": $profileSchema, \"\"name\"\": \"\"Padrão\"\"");
        script.Should().Contain("dotnet build").And.Contain("-c $Config");

        var json = File.ReadAllText(Path.Combine(qa, "pack-complete.json"));
        var fromScript = SettingsMigrator.Migrate(System.Text.Json.JsonSerializer.Deserialize<Profile>(json, JsonStore.Options)!);
        var expected = OverlayPacks.Apply(Profile.CreateDefault(), OverlayPack.Complete);
        fromScript.Standings.Should().BeEquivalentTo(expected.Standings, o => o.WithStrictOrdering());
        fromScript.Relative.Should().BeEquivalentTo(expected.Relative, o => o.WithStrictOrdering());
        fromScript.Inputs.Should().BeEquivalentTo(expected.Inputs);
        fromScript.Fuel.Should().BeEquivalentTo(expected.Fuel);
        fromScript.Session.Should().BeEquivalentTo(expected.Session);
        fromScript.Delta.Should().BeEquivalentTo(expected.Delta);
        fromScript.Radar.Should().BeEquivalentTo(expected.Radar);
        fromScript.Map.Should().BeEquivalentTo(expected.Map);
        fromScript.Sectors.Should().BeEquivalentTo(expected.Sectors);
    }

    [Fact]
    public void Qa_scripts_write_profiles_in_the_current_version()
    {
        // Os roteiros de tools/qa gravam o perfil na versão atual: numa antiga, a migração mudaria os padrões de fábrica
        // (a v4 liga a conta do Combustível), e o passo "perfil migrado" do backup-profiles-updates.ps1 conferia o 3 fixo.
        // Cada roteiro declara "$profileSchema = N" e nenhuma linha de perfil (com "name") escreve o número à mão; o
        // perfil antigo de propósito (o "Antigo", versão 1, do teste de importar) passa a versão como argumento.
        var qa = Path.Combine(RepoRoot(), "tools", "qa");
        var scripts = Directory.EnumerateFiles(qa, "*.ps1").ToDictionary(f => Path.GetFileName(f), File.ReadAllLines);
        var declared = scripts.Where(s => s.Value.Any(l => l.StartsWith("$profileSchema = ", StringComparison.Ordinal))).ToList();
        declared.Select(s => s.Key).Should().Contain(["edit-mode.ps1", "backup-profiles-updates.ps1", "perf.ps1", "overlay-shot.ps1",
            "special-cases.ps1", "app-screens.ps1", "map-shot.ps1", "inputs-split.ps1", "game-screen.ps1"]);
        foreach (var (name, lines) in declared)
            lines.Single(l => l.StartsWith("$profileSchema = ", StringComparison.Ordinal))
                .Should().Be($"$profileSchema = {Profile.CurrentSchemaVersion}", name);

        var literal = new System.Text.RegularExpressions.Regex("""schemaVersion"*:\s*\d""");
        var profileName = new System.Text.RegularExpressions.Regex("""(?<!\w)"+name"+\s*:""");
        foreach (var (name, lines) in scripts)
        {
            lines.Where(l => literal.IsMatch(l) && profileName.IsMatch(l))
                .Should().BeEmpty($"{name} grava o perfil com $profileSchema, não com o número à mão");
        }
        scripts["backup-profiles-updates.ps1"].Should().Contain(l => l.Contains("$j.schemaVersion -eq $profileSchema"));
    }

    [Fact]
    public void Qa_scripts_write_show_in_values_that_exist()
    {
        // 2026-11-16 (L.20): o game-screen.ps1 gravava "showIn": "Always", que não existe; o perfil não abria, o app criava
        // um do zero (só o Standings, sem posição salva) e a faixa da tela do jogo não tinha o que perguntar.
        var qa = Path.Combine(RepoRoot(), "tools", "qa");
        // Desde a L.19 (versão 5 do perfil), o "Mostrar em" são as sessões marcadas ("Practice, Qualify, Race"); as escolhas
        // fixas de antes ("InCar", "QualifyAndRace"…) só são lidas para converter um perfil antigo, e um roteiro que as
        // gravasse mediria outra coisa que o app grava hoje.
        var value = new System.Text.RegularExpressions.Regex("""showIn"+:\s*"+([A-Za-z][A-Za-z, ]*)""");
        var found = Directory.EnumerateFiles(qa, "*.ps1")
            .SelectMany(f => value.Matches(File.ReadAllText(f)).Select(m => (Script: Path.GetFileName(f), Value: m.Groups[1].Value)))
            .ToList();
        found.Should().Contain(f => f.Script == "game-screen.ps1");
        found.Where(f => !IsSessionList(f.Value))
            .Select(f => $"{f.Script}: {f.Value}")
            .Should().BeEmpty("o \"Mostrar em\" do perfil atual são as sessões marcadas, pelos nomes");

        static bool IsSessionList(string text) => text.Split(',', StringSplitOptions.TrimEntries).All(part =>
            part is nameof(PitWall.Core.Rules.ShowIn.Practice) or nameof(PitWall.Core.Rules.ShowIn.Qualify)
                or nameof(PitWall.Core.Rules.ShowIn.Race));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CLAUDE.md) não encontrada");
    }

    private static IEnumerable<string> Enabled(Profile profile) => OverlayIds.All.Where(id => profile.Overlay(id).Enabled);

    private static IEnumerable<string> Shown(IReadOnlyList<InfoItem> items, InfoPosition position) =>
        items.Where(i => i.Position == position).Select(i => i.Key);
}
