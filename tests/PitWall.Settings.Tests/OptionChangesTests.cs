using System.Text.Json.Nodes;
using PitWall.Core.Rules;

namespace PitWall.Settings.Tests;

/// <summary>
/// "N alteradas" e "Restaurar esta seção" das telas de configurar (docs/03 §9, L.22): opção por opção contra o padrão do
/// pacote do perfil (no Completo, o "tudo ligado"; sem pacote, os padrões de fábrica).
/// </summary>
public class OptionChangesTests
{
    private static Profile Pack(OverlayPack? pack) =>
        pack is { } p ? OverlayPacks.Apply(Profile.CreateDefault(), p) : Profile.CreateDefault();

    public static TheoryData<string> Overlays()
    {
        var data = new TheoryData<string>();
        foreach (var id in OverlayIds.All)
            data.Add(id);
        return data;
    }

    [Theory]
    [MemberData(nameof(Overlays))]
    public void Every_path_exists_in_the_profile(string id)
    {
        // Um caminho com erro de digitação nunca contaria nada: cada um precisa existir no JSON de um perfil.
        var json = OptionChanges.ToJson(Pack(OverlayPack.Complete), id);
        foreach (var section in OptionSections.For(id))
        {
            foreach (var path in section.Paths)
            {
                var parts = OptionChanges.PathOf(path).Split('.');
                JsonNode? node = json;
                foreach (var part in parts.TakeWhile(p => p != "*"))
                {
                    node.Should().BeOfType<JsonObject>($"{path} existe no perfil");
                    ((JsonObject)node!).ContainsKey(part).Should().BeTrue($"{path} existe no perfil ({part})");
                    node = node![part];
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Overlays))]
    public void Sections_end_with_when_and_look(string id)
    {
        // docs/03 §9: as particulares primeiro, depois "Quando aparece" e, por último, "Aparência".
        var keys = OptionSections.For(id).Select(s => s.Key).ToList();
        keys.Should().HaveCountGreaterThan(2);
        keys[^2].Should().Be(OptionSections.When);
        keys[^1].Should().Be(OptionSections.Look);
        keys.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OverlayPack.Minimal)]
    [InlineData(OverlayPack.Essential)]
    [InlineData(OverlayPack.Complete)]
    public void A_new_profile_has_nothing_changed(OverlayPack? pack)
    {
        var profile = Pack(pack);
        foreach (var id in OverlayIds.All)
            OptionChanges.Total(profile, id).Should().Be(0, $"{id} acabou de nascer do pacote {pack}");
    }

    [Fact]
    public void Columns_count_each_option_against_the_pack()
    {
        // Como no canvas: duas colunas mexidas (o formato da bandeira e o do carro) = "2 alteradas" em Colunas.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Standings = profile.Standings with { Flag = FlagFormat.Code, Car = CarFormat.Model } };
        var counts = OptionChanges.Count(profile, OverlayIds.Standings);
        counts["columns"].Should().Be(2);
        counts.Where(c => c.Key != "columns").Should().OnlyContain(c => c.Value == 0);
        OptionChanges.Total(profile, OverlayIds.Standings).Should().Be(2);

        // Cada coluna ligada ou desligada conta como uma.
        profile = profile with { Standings = profile.Standings with { Columns = profile.Standings.Columns with { Gap = false, Best = true } } };
        OptionChanges.Count(profile, OverlayIds.Standings)["columns"].Should().Be(4);
    }

    [Fact]
    public void The_complete_pack_is_the_reference_of_a_complete_profile()
    {
        var complete = Pack(OverlayPack.Complete);
        // O Completo nasce com a Posição geral ligada; desligar é uma alteração.
        complete.Standings.Columns.Overall.Should().BeTrue();
        var changed = complete with { Standings = complete.Standings with { Columns = complete.Standings.Columns with { Overall = false } } };
        OptionChanges.Count(changed, OverlayIds.Standings)["columns"].Should().Be(1);

        // A mesma configuração num perfil de fábrica não é alteração.
        var factory = Pack(null);
        factory = factory with { Standings = factory.Standings with { Columns = factory.Standings.Columns with { Overall = false } } };
        OptionChanges.Total(factory, OverlayIds.Standings).Should().Be(0, "sem pacote, a referência é a de fábrica");
    }

    [Fact]
    public void Lists_count_as_one_option()
    {
        var profile = Pack(OverlayPack.Essential);
        var info = profile.Standings.Info.Select(i => i.Key == StandingsInfo.Track ? i with { Position = InfoPosition.Bottom } : i).ToList();
        var order = profile.Standings.ColumnOrder.Reverse().ToList();
        profile = profile with { Standings = profile.Standings with { Info = info, ColumnOrder = order } };
        var counts = OptionChanges.Count(profile, OverlayIds.Standings);
        counts["info"].Should().Be(1);
        counts["order"].Should().Be(1);
    }

    [Fact]
    public void When_counts_the_sessions_and_the_radar_appear()
    {
        var profile = Pack(OverlayPack.Essential);
        profile = profile.With(OverlayIds.Radar, profile.Overlay(OverlayIds.Radar) with { ShowIn = ShowIn.Race });
        profile = profile with { Radar = profile.Radar with { Appear = RadarAppear.Always, ApproachCars = 5 } };
        var counts = OptionChanges.Count(profile, OverlayIds.Radar);
        // As sessões e o passo 2 (o Aparecer com a Distância dentro do cartão: uma linha só desde a L.24).
        counts[OptionSections.When].Should().Be(2);
        counts["warnings"].Should().Be(0, "o Aparecer saiu de Avisos");
        OptionChanges.ChangedLines(profile, OverlayIds.Radar).Should()
            .BeEquivalentTo(["overlays.radar.showIn", "radar.appear"]);
    }

    [Fact]
    public void A_column_and_its_format_are_one_line()
    {
        // L.24: o formato é o botão na linha da coluna; as duas mudanças são um "alterada" e contam uma vez.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with
        {
            Standings = profile.Standings with
            {
                Flag = FlagFormat.Code,
                GapDecimals = 3,
                Columns = profile.Standings.Columns with { Flag = false, Gap = false },
            },
        };
        OptionChanges.Count(profile, OverlayIds.Standings)["columns"].Should().Be(2);
        OptionChanges.ChangedLines(profile, OverlayIds.Standings).Should()
            .BeEquivalentTo(["standings.columns.flag", "standings.columns.gap"]);

        var relative = Pack(OverlayPack.Essential);
        relative = relative with { Relative = relative.Relative with { GapDecimals = 3 } };
        OptionChanges.ChangedLines(relative, OverlayIds.Relative).Should().BeEquivalentTo(["relative.columns.gap"]);
    }

    [Fact]
    public void The_map_rotation_and_the_rotation_by_track_are_one_line()
    {
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Map = profile.Map with { Rotation = 90 } };
        profile = profile with { Map = profile.Map.WithRotation("interlagos-gp", 180) };
        OptionChanges.Count(profile, OverlayIds.Map)["view"].Should().Be(1);
        OptionChanges.ChangedLines(profile, OverlayIds.Map).Should().BeEquivalentTo(["map.rotation"]);
    }

    [Fact]
    public void On_the_whole_track_the_highlight_and_near_me_count_in_cars()
    {
        // L.24: na Pista inteira o "Destacar você" e o "Mostrar" (com o "Perto de mim") são linhas de Carros e marcas, e
        // contam lá; o total do overlay é o mesmo nas duas visões.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Map = profile.Map with { Filter = MapFilter.Near, Items = profile.Map.Items with { HighlightMe = false } } };
        var nextTurns = OptionChanges.Count(profile, OverlayIds.Map);
        nextTurns["view"].Should().Be(2);
        nextTurns["cars"].Should().Be(0);

        var whole = profile with { Map = profile.Map with { View = MapView.WholeTrack } };
        var counts = OptionChanges.Count(whole, OverlayIds.Map);
        counts["view"].Should().Be(1, "só a visão mudou na seção Visão");
        counts["cars"].Should().Be(2);
        OptionChanges.ChangedLines(whole, OverlayIds.Map).Should()
            .BeEquivalentTo(["map.view", "map.items.highlightMe", "map.filter"]);
        OptionChanges.Total(whole, OverlayIds.Map).Should().Be(3);

        var restored = OptionChanges.Restore(whole, OverlayIds.Map, "cars");
        restored.Map.Filter.Should().Be(MapFilter.All);
        restored.Map.Items.HighlightMe.Should().BeTrue();
        restored.Map.View.Should().Be(MapView.WholeTrack, "a visão é da seção Visão");

        // "Minha classe" na Pista inteira conta em Carros e marcas, como em Próximas curvas.
        var mine = whole with { Map = whole.Map with { Filter = MapFilter.MyClass, Items = whole.Map.Items with { HighlightMe = true } } };
        OptionChanges.Count(mine, OverlayIds.Map)["cars"].Should().Be(1);
    }

    [Fact]
    public void Restoring_the_view_on_the_whole_track_leaves_the_view_at_zero()
    {
        // Decisão 2b do Guilherme (21/11), o cenário da revisão: na Pista inteira, com o "Destacar você" e o "Perto de mim"
        // mudados, "Restaurar esta seção" da Visão volta a visão para Próximas curvas e também os dois, que lá são guardados
        // da Visão: a Visão fica zerada. A conta não muda: na Pista inteira os dois contam em Carros e marcas.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with
        {
            Map = profile.Map with { View = MapView.WholeTrack, Filter = MapFilter.Near, Items = profile.Map.Items with { HighlightMe = false } },
        };
        var counts = OptionChanges.Count(profile, OverlayIds.Map);
        counts["view"].Should().Be(1, "só a visão conta na Visão");
        counts["cars"].Should().Be(2);

        var restored = OptionChanges.Restore(profile, OverlayIds.Map, "view");
        restored.Map.View.Should().Be(MapView.NextTurns);
        restored.Map.Items.HighlightMe.Should().BeTrue();
        restored.Map.Filter.Should().Be(MapFilter.All);
        OptionChanges.Count(restored, OverlayIds.Map)["view"].Should().Be(0);
        OptionChanges.Total(restored, OverlayIds.Map).Should().Be(0);

        // Só o "Perto de mim" volta pela Visão: o "Minha classe" é de Carros e marcas nas duas visões.
        var mine = profile with { Map = profile.Map with { Filter = MapFilter.MyClass } };
        OptionChanges.Restore(mine, OverlayIds.Map, "view").Map.Filter.Should().Be(MapFilter.MyClass);
        // Carros e marcas continua voltando os dois.
        var cars = OptionChanges.Restore(profile, OverlayIds.Map, "cars");
        cars.Map.Filter.Should().Be(MapFilter.All);
        cars.Map.Items.HighlightMe.Should().BeTrue();
        cars.Map.View.Should().Be(MapView.WholeTrack);
    }

    [Fact]
    public void What_a_section_also_restores_is_counted_in_another_section()
    {
        // Guarda da 2b: o que o "Restaurar" volta sem contar precisa contar em outra seção do mesmo overlay e visão (senão
        // seria uma opção sem "alterada" na tela), e cada caminho existe no perfil.
        foreach (var view in Enum.GetValues<MapView>())
        {
            var profile = Pack(OverlayPack.Complete);
            profile = profile with { Map = profile.Map with { View = view } };
            foreach (var id in OverlayIds.All)
            {
                var sections = OptionSections.For(id, profile);
                foreach (var section in sections.Where(s => s.AlsoRestores is { Count: > 0 }))
                {
                    foreach (var spec in section.AlsoRestores!)
                    {
                        var path = OptionChanges.PathOf(spec);
                        sections.Where(s => s.Key != section.Key).SelectMany(s => s.Paths).Select(OptionChanges.PathOf)
                            .Should().Contain(path, $"{id}/{section.Key}: {spec} conta em outra seção");
                        section.Paths.Select(OptionChanges.PathOf).Should().NotContain(path, $"{spec} não conta duas vezes");
                    }
                }
            }
        }
    }

    [Fact]
    public void The_top_by_class_has_no_line_and_does_not_count()
    {
        // Só existe no arquivo do perfil (a tela mexe na sua classe e nas outras): está em NotOnScreen desde a L.24.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Standings = profile.Standings with { ClassTop = new() { [2708] = 5 } } };
        OptionChanges.Total(profile, OverlayIds.Standings).Should().Be(0);
        OptionSections.NotOnScreen.Should().ContainKey("standings.classTop");
    }

    public static TheoryData<string, OverlayPack, MapView> LineCases()
    {
        var data = new TheoryData<string, OverlayPack, MapView>();
        foreach (var id in OverlayIds.All)
        {
            data.Add(id, OverlayPack.Essential, MapView.NextTurns);
            data.Add(id, OverlayPack.Complete, MapView.NextTurns);
        }
        data.Add(OverlayIds.Map, OverlayPack.Essential, MapView.WholeTrack);
        return data;
    }

    [Theory]
    [MemberData(nameof(LineCases))]
    public void Each_line_belongs_to_one_section_and_counts_once(string id, OverlayPack pack, MapView view)
    {
        // A soma dos "alterada" de uma seção bate com o "N alteradas" dela (critério da L.24): cada linha está numa seção
        // só, e mudar uma linha conta exatamente uma, na seção dela.
        var profile = Pack(pack);
        profile = profile with { Map = profile.Map with { View = view } };
        var lines = OptionChanges.Lines(profile, id);
        var all = lines.SelectMany(s => s.Value).ToList();
        all.Should().OnlyHaveUniqueItems("uma linha não aparece em duas seções");
        var before = OptionChanges.Count(profile, id);
        foreach (var (section, keys) in lines)
        {
            foreach (var line in keys)
            {
                if (line == "map.view")
                    continue; // muda a visão e com ela a seção de outras linhas: o caso tem teste próprio
                var changed = ProfileMutations.Change(profile, id, line);
                var counts = OptionChanges.Count(changed, id);
                counts[section].Should().Be(before[section] + 1, $"{id}: {line} conta uma vez em {section}");
                counts.Where(c => c.Key != section).Should()
                    .OnlyContain(c => c.Value == before[c.Key], $"{id}: {line} não conta em outra seção");
                OptionChanges.ChangedLines(changed, id).Should().Contain(line);
            }
        }
    }

    /// <summary>O perfil Completo na visão do Mapa dada: as seções do Mapa mudam com ela (L.24).</summary>
    private static Profile InView(MapView view)
    {
        var profile = Pack(OverlayPack.Complete);
        return profile with { Map = profile.Map with { View = view } };
    }

    [Theory]
    [InlineData(MapView.NextTurns)]
    [InlineData(MapView.WholeTrack)]
    public void Lines_joined_on_screen_are_in_the_same_section(MapView view)
    {
        var profile = InView(view);
        foreach (var id in OverlayIds.All)
        {
            foreach (var section in OptionSections.For(id, profile))
            {
                var paths = section.Paths.ToHashSet();
                foreach (var (option, line) in OptionSections.SameLine)
                {
                    if (!paths.Contains(option))
                        continue;
                    var inSection = paths.Any(p => p == line
                        || (p.EndsWith(".*", StringComparison.Ordinal) && line.StartsWith(p.TrimEnd('*'), StringComparison.Ordinal)));
                    inSection.Should().BeTrue($"{option} fica na linha de {line}, na mesma seção");
                }
            }
        }
    }

    [Fact]
    public void Look_counts_the_own_opacity_but_not_the_scale_nor_the_position()
    {
        // A escala nasce em 100 ou 115 % conforme a tela (docs/05 §5.23) e muda no modo edição, como a posição.
        var profile = Pack(OverlayPack.Essential).WithInitialScale(1.15);
        var placement = new OverlayPlacement(@"\\.\DISPLAY1", 0, 0, 2560, 1440, 0.1, 0.2);
        profile = profile.With(OverlayIds.Map, profile.Overlay(OverlayIds.Map) with { Placement = placement });
        OptionChanges.Total(profile, OverlayIds.Map).Should().Be(0);

        profile = profile.With(OverlayIds.Map, profile.Overlay(OverlayIds.Map) with { OpacityOverride = 0.6 });
        profile = profile with { Map = profile.Map with { Background = false } };
        OptionChanges.Count(profile, OverlayIds.Map)[OptionSections.Look].Should().Be(2);
    }

    [Fact]
    public void The_map_view_counts_the_options_of_both_views()
    {
        // Como no canvas: Próximas curvas com a forma trocada = "1 alterada"; a rotação guardada da pista inteira também
        // conta (o "Restaurar esta seção" volta todas).
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Map = profile.Map with { Shape = MapShape.Rectangle } };
        OptionChanges.Count(profile, OverlayIds.Map)["view"].Should().Be(1);
        profile = profile with { Map = profile.Map.WithRotation("interlagos-gp", 90) };
        OptionChanges.Count(profile, OverlayIds.Map)["view"].Should().Be(2);
    }

    [Theory]
    [InlineData(MapView.NextTurns)]
    [InlineData(MapView.WholeTrack)]
    public void Every_option_of_the_overlays_is_in_a_section_or_declared_out(MapView view)
    {
        // Guarda: uma opção nova num *Settings precisa entrar numa seção (e contar no "N alteradas") ou na lista
        // OptionSections.NotOnScreen, com o motivo. Nas duas visões do Mapa (as seções dele mudam com a visão, L.24).
        var profile = InView(view);
        var json = OptionChanges.ToJson(profile, OverlayIds.Standings);
        var covered = OverlayIds.All.SelectMany(id => OptionSections.For(id, profile)).SelectMany(s => s.Paths)
            .Select(OptionChanges.PathOf).ToHashSet();
        var missing = new List<string>();
        void Check(string path, JsonNode? node)
        {
            if (covered.Contains(path) || covered.Contains(path + ".*") || OptionSections.NotOnScreen.ContainsKey(path))
                return;
            if (node is JsonObject obj && obj.Count > 0 && covered.Any(c => c.StartsWith(path + ".", StringComparison.Ordinal)))
            {
                foreach (var (name, child) in obj)
                    Check(path + "." + name, child);
                return;
            }
            missing.Add(path);
        }
        foreach (var settings in new[] { "standings", "relative", "fuel", "inputs", "session", "delta", "radar", "map", "sectors" })
        {
            foreach (var (name, child) in json[settings]!.AsObject())
                Check(settings + "." + name, child);
        }
        missing.Should().BeEmpty("toda opção está numa seção ou em OptionSections.NotOnScreen");
        OptionSections.NotOnScreen.Values.Should().OnlyContain(reason => reason.Length > 10);
    }

    [Theory]
    [InlineData(MapView.NextTurns)]
    [InlineData(MapView.WholeTrack)]
    public void A_split_option_names_a_value_of_its_enum(MapView view)
    {
        // "map.filter@Near": o valor depois do "@" ou do "!" precisa existir no enum da opção; digitado errado, nada conta.
        // Na Pista inteira o "Mostrar" conta inteiro em Carros e marcas (L.24): nenhuma opção dividida.
        var profile = InView(view);
        var split = OverlayIds.All.SelectMany(id => OptionSections.For(id, profile)).SelectMany(s => s.Paths)
            .Where(p => p.Contains('@') || p.Contains('!')).ToList();
        if (view == MapView.NextTurns)
            split.Should().NotBeEmpty();
        else
            split.Should().BeEmpty();
        foreach (var spec in split)
        {
            var path = OptionChanges.PathOf(spec);
            var value = spec[(path.Length + 1)..];
            var type = typeof(Profile);
            foreach (var part in path.Split('.'))
            {
                var property = type.GetProperties().SingleOrDefault(p => string.Equals(p.Name, part, StringComparison.OrdinalIgnoreCase));
                property.Should().NotBeNull($"{spec}: {part} existe");
                type = property!.PropertyType;
            }
            type.IsEnum.Should().BeTrue($"{spec} divide uma opção de escolha");
            Enum.GetNames(type).Should().Contain(value, $"{spec}: \"{value}\" é um valor de {type.Name}");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OverlayPack.Minimal)]
    [InlineData(OverlayPack.Essential)]
    [InlineData(OverlayPack.Complete)]
    public void No_pack_starts_the_map_near_me(OverlayPack? pack)
    {
        // A divisão do "Mostrar" do Mapa conta com isto: se o padrão fosse "Perto de mim", um "Minha classe" contaria na
        // Visão e em Carros e marcas ao mesmo tempo.
        PackDefaults.Map(pack).Filter.Should().NotBe(MapFilter.Near);
        Pack(pack).Map.Filter.Should().NotBe(MapFilter.Near);
    }

    [Fact]
    public void The_map_kept_options_count_in_the_view()
    {
        // DEVE 7 da revisão: o "Destacar você" e o "Perto de mim" são da Pista inteira, guardados em Próximas curvas;
        // contam e voltam na Visão (docs/03 §9). Em Carros e marcas, o "Perto de mim" não conta (lá ele vale como "Todos").
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Map = profile.Map with { Filter = MapFilter.Near, Items = profile.Map.Items with { HighlightMe = false } } };
        var counts = OptionChanges.Count(profile, OverlayIds.Map);
        counts["view"].Should().Be(2);
        counts["cars"].Should().Be(0, "em Próximas curvas a linha Mostrar está em \"Todos\": nada visível mudou");

        var restored = OptionChanges.Restore(profile, OverlayIds.Map, "view");
        restored.Map.Filter.Should().Be(MapFilter.All);
        restored.Map.Items.HighlightMe.Should().BeTrue();

        // "Minha classe" vale nas duas visões: é de Carros e marcas, e o "Restaurar" da Visão não mexe nela.
        var mine = profile with { Map = profile.Map with { Filter = MapFilter.MyClass, Items = profile.Map.Items with { HighlightMe = true } } };
        counts = OptionChanges.Count(mine, OverlayIds.Map);
        counts["view"].Should().Be(0);
        counts["cars"].Should().Be(1);
        OptionChanges.Restore(mine, OverlayIds.Map, "view").Map.Filter.Should().Be(MapFilter.MyClass);
        OptionChanges.Restore(mine, OverlayIds.Map, "cars").Map.Filter.Should().Be(MapFilter.All);
        OptionChanges.Restore(profile, OverlayIds.Map, "cars").Map.Filter.Should().Be(MapFilter.Near, "o Perto de mim é da Visão");
    }

    [Fact]
    public void Restoring_a_section_keeps_the_rest()
    {
        var profile = Pack(OverlayPack.Essential).WithInitialScale(1.15);
        var info = profile.Standings.Info.Select(i => i.Key == StandingsInfo.Track ? i with { Position = InfoPosition.Bottom } : i).ToList();
        profile = profile with
        {
            Standings = profile.Standings with
            {
                Flag = FlagFormat.Code,
                Columns = profile.Standings.Columns with { Gap = false },
                Info = info,
                Density = Density.Compact,
            },
        };
        profile = profile.With(OverlayIds.Standings, profile.Overlay(OverlayIds.Standings) with { ShowIn = ShowIn.Race, OpacityOverride = 0.75 });

        var restored = OptionChanges.Restore(profile, OverlayIds.Standings, "columns");
        restored.Standings.Flag.Should().Be(FlagFormat.Flag);
        restored.Standings.Columns.Gap.Should().BeTrue();
        restored.Standings.Info.Should().Equal(info, "Informações é outra seção");
        restored.Standings.Density.Should().Be(Density.Compact);
        restored.Overlay(OverlayIds.Standings).ShowIn.Should().Be(ShowIn.Race);
        restored.Overlay(OverlayIds.Standings).Scale.Should().Be(1.15, "a escala fica");
        restored.Pack.Should().Be(OverlayPack.Essential);
        restored.Name.Should().Be(profile.Name);

        var counts = OptionChanges.Count(restored, OverlayIds.Standings);
        counts["columns"].Should().Be(0);
        counts["info"].Should().Be(1);
        counts[OptionSections.When].Should().Be(1);
        counts[OptionSections.Look].Should().Be(2);

        var when = OptionChanges.Restore(restored, OverlayIds.Standings, OptionSections.When);
        when.Overlay(OverlayIds.Standings).ShowIn.Should().Be(ShowIn.All);
        when.Overlay(OverlayIds.Standings).OpacityOverride.Should().Be(0.75);
        var look = OptionChanges.Restore(when, OverlayIds.Standings, OptionSections.Look);
        look.Overlay(OverlayIds.Standings).OpacityOverride.Should().BeNull();
        look.Standings.Density.Should().Be(Density.Normal);
        look.Overlay(OverlayIds.Standings).Scale.Should().Be(1.15);
    }

    [Fact]
    public void Restoring_the_radar_when_brings_back_the_appear()
    {
        var profile = Pack(OverlayPack.Complete);
        profile = profile with { Radar = profile.Radar with { Appear = RadarAppear.CarsNearby, ApproachCars = 2, Sound = true } };
        var restored = OptionChanges.Restore(profile, OverlayIds.Radar, OptionSections.When);
        restored.Radar.Appear.Should().Be(RadarAppear.CarsApproaching);
        restored.Radar.ApproachCars.Should().Be(3);
        restored.Radar.Sound.Should().BeTrue("o som é de Avisos");
        restored.Radar.ClassColors.Should().BeTrue("o Completo continua com a cor por classe");
    }

    [Fact]
    public void The_mandatory_stop_is_not_an_option_of_the_screen()
    {
        // É por série (docs/04 §3), não uma preferência: não conta e não volta.
        var profile = Pack(OverlayPack.Essential);
        profile = profile with { Fuel = profile.Fuel with { MandatoryStopBySeries = new() { [42] = true }, AverageLaps = 10 } };
        OptionChanges.Total(profile, OverlayIds.Fuel).Should().Be(1);
        var restored = OptionChanges.Restore(profile, OverlayIds.Fuel, "calc");
        restored.Fuel.AverageLaps.Should().Be(5);
        restored.Fuel.MandatoryStopFor(42).Should().BeTrue();
    }

    [Fact]
    public void Restoring_an_unchanged_profile_changes_nothing()
    {
        var profile = Pack(OverlayPack.Complete).WithInitialScale(1.15);
        foreach (var id in OverlayIds.All)
        {
            foreach (var section in OptionSections.For(id))
            {
                var restored = OptionChanges.Restore(profile, id, section.Key);
                JsonNode.DeepEquals(OptionChanges.ToJson(restored, id), OptionChanges.ToJson(profile, id))
                    .Should().BeTrue($"{id}/{section.Key} sem mudança volta igual");
            }
        }
    }
}
