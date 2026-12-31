using System.Text.Json;
using System.Text.Json.Nodes;

namespace PitWall.Settings;

/// <summary>
/// Uma seção da tela de configurar um overlay (docs/03 §9, L.22) e as opções do perfil que ela mostra, pelo caminho no
/// JSON do perfil ("standings.columns.gap", "overlays.radar.showIn"). Um caminho que termina em ".*" vale por cada
/// propriedade do objeto (cada coluna, cada item). Uma lista (ordem das colunas, itens de informação) conta como uma
/// opção. Uma opção dividida entre duas seções leva o valor que separa: "map.filter@Near" é só o valor "Perto de mim"
/// (conta quando um dos dois perfis o tem; volta ao padrão quando está nele), e "map.filter!Near" é a opção sem esse
/// valor (o "Perto de mim" conta como o padrão, e fica como está ao restaurar).
/// </summary>
/// <param name="AlsoRestores">
/// O que o "Restaurar esta seção" também volta, sem contar nela (decisão 2b do Guilherme, 2026-11-21): na Pista inteira, a
/// Visão volta o "Destacar você" e o "Perto de mim", que contam em Carros e marcas, para a Visão ficar zerada mesmo quando a
/// visão volta para Próximas curvas (onde os dois são guardados da Visão).
/// </param>
public sealed record OptionSection(string Key, IReadOnlyList<string> Paths, IReadOnlyList<string>? AlsoRestores = null);

/// <summary>O "N alteradas" de cada seção (chave → N) e as linhas alteradas (<see cref="OptionSections.LineOf"/>).</summary>
public sealed record OptionChangeSummary(IReadOnlyDictionary<string, int> Counts, IReadOnlySet<string> Lines);

/// <summary>
/// As seções de cada overlay, na ordem da tela: as particulares, "Quando aparece" e, por último, "Aparência" (docs/03
/// §9). Ficam aqui, longe da tela, para o "N alteradas", o "alterada" de cada linha e o "Restaurar esta seção" serem
/// contas testáveis (<see cref="OptionChanges"/>). Fora das contas, de propósito: a escala (nasce conforme a altura lógica
/// da tela, de uns 60 a 100 %, docs/05 §5.23, e muda no modo edição, como a posição), o atalho (é dos "Atalhos globais", com o resumo próprio)
/// e o que não tem opção na tela (<see cref="NotOnScreen"/>).
/// </summary>
/// <remarks>
/// Desde a L.24 a conta é por <b>linha</b> da tela (<see cref="LineOf"/>): o que uma linha mostra junto conta uma vez, para
/// a soma dos "alterada" de uma seção bater com o "N alteradas" dela. Uma coluna e o formato dela (o botão na mesma linha)
/// são uma linha; o Aparecer do Radar e a Distância (dentro do cartão marcado) também; a rotação do Mapa e a rotação por
/// pista, idem.
/// </remarks>
public static class OptionSections
{
    public const string When = "when";
    public const string Look = "look";

    /// <param name="profile">
    /// O perfil, para o Mapa: o "Destacar você" e o "Perto de mim" contam onde a linha deles está (L.24). Em Próximas
    /// curvas, na Visão, entre as guardadas; na Pista inteira, em Carros e marcas, com a linha. Sem perfil, Próximas curvas.
    /// </param>
    public static IReadOnlyList<OptionSection> For(string overlayId, Profile? profile = null) => overlayId switch
    {
        OverlayIds.Standings =>
        [
            new("classes", ["standings.mode", "standings.myClassTop", "standings.otherClassesTop", "standings.around"]),
            new("columns", ["standings.columns.*", "standings.name", "standings.teamName", "standings.flag", "standings.car",
                "standings.iRating", "standings.license", "standings.tire", "standings.stint", "standings.ratingGrouping",
                "standings.gapDecimals", "standings.bestOutsideRace"]),
            new("order", ["standings.columnOrder"]),
            new("info", ["standings.info"]),
            new("highlights", ["standings.highlightMe", "standings.highlightFastestLap"]),
            WhenOf(overlayId),
            LookOf(overlayId, "standings.density"),
        ],
        OverlayIds.Relative =>
        [
            new("cars", ["relative.ahead", "relative.behind", "relative.showPitCars", "relative.hideDisconnected"]),
            new("columns", ["relative.columnNames", "relative.columns.*", "relative.name", "relative.gapDecimals"]),
            new("order", ["relative.columnOrder"]),
            new("colors", ["relative.lapColors", "relative.fasterClassWarning", "relative.fasterClassWarningSec", "relative.dimPitCars"]),
            new("info", ["relative.title", "relative.info"]),
            WhenOf(overlayId),
            LookOf(overlayId, "relative.refreshHz"),
        ],
        OverlayIds.Fuel =>
        [
            new("items", ["fuel.items.*"]),
            new("calc", ["fuel.averageLaps", "fuel.marginLaps", "fuel.serviceMode", "fuel.ignoreAtypicalLaps"]),
            new("strategy", ["fuel.hideStrategyWithoutStop", "fuel.strategyEarly", "fuel.strategyLate", "fuel.strategySave",
                "fuel.strategyPlacement", "fuel.saveLitersPerLap"]),
            new("alerts", ["fuel.warnLapsInTank", "fuel.redBar", "fuel.boxBanner", "fuel.sound"]),
            new("planner", ["fuel.saveConsumption", "fuel.showPlanner"]),
            WhenOf(overlayId),
            LookOf(overlayId, "fuel.layout"),
        ],
        OverlayIds.Inputs =>
        [
            new("items", ["inputs.items.*"]),
            new("graph", ["inputs.separate", "inputs.layout", "inputs.traceSeconds", "inputs.line", "inputs.showPercent"]),
            new("wheel", ["inputs.wheel", "inputs.wheelSize"]),
            WhenOf(overlayId),
            LookOf(overlayId, "inputs.refreshHz"),
        ],
        OverlayIds.Session =>
        [
            new("items", ["session.items.*"]),
            new("options", ["session.wind"]),
            WhenOf(overlayId),
            LookOf(overlayId, "session.layout"),
        ],
        OverlayIds.Delta =>
        [
            new("items", ["delta.items.*"]),
            new("reference", ["delta.reference", "delta.range", "delta.colorNumber"]),
            WhenOf(overlayId),
            LookOf(overlayId, "delta.width"),
        ],
        OverlayIds.Radar =>
        [
            new("style", ["radar.style", "radar.sideZones", "radar.size"]),
            new("warnings", ["radar.warningText", "radar.classColors", "radar.fasterCarBehind", "radar.sound"]),
            // O "Aparecer" e a "Distância" saíram de Avisos (redesenho de 2026-11-18): passo 2 do "Quando aparece".
            WhenOf(overlayId, "radar.appear", "radar.approachCars"),
            LookOf(overlayId),
        ],
        OverlayIds.Map when profile?.Map.View == MapView.WholeTrack =>
        [
            // Na Pista inteira, o "Destacar você" e o "Mostrar" inteiro (com o "Perto de mim") são linhas de Carros e marcas
            // e contam lá; o "Restaurar" da Visão também os volta (o "Perto de mim", só ele), para a Visão ficar zerada em
            // Próximas curvas (decisão 2b).
            new("view", ["map.view", "map.aheadMeters", "map.shape", "map.sideBorder", "map.rotation", "map.rotationByTrack"],
                AlsoRestores: ["map.items.highlightMe", "map.filter@Near"]),
            new("cars", ["map.items.highlightMe", "map.items.classColors", "map.items.numbers", "map.items.pitLane",
                "map.items.finishLine", "map.items.sectors", "map.filter", "map.dots"]),
            WhenOf(overlayId),
            LookOf(overlayId, "map.size", "map.background"),
        ],
        OverlayIds.Map =>
        [
            // As opções das duas visões, também as guardadas (docs/03 §9): em Próximas curvas, o "Destacar você" e o "Perto de
            // mim" são da Pista inteira, guardados, e a Visão os lista (e os marca) na nota das guardadas.
            new("view", ["map.view", "map.aheadMeters", "map.shape", "map.sideBorder", "map.rotation", "map.rotationByTrack",
                "map.items.highlightMe", "map.filter@Near"]),
            new("cars", ["map.items.classColors", "map.items.numbers", "map.items.pitLane", "map.items.finishLine",
                "map.items.sectors", "map.filter!Near", "map.dots"]),
            WhenOf(overlayId),
            LookOf(overlayId, "map.size", "map.background"),
        ],
        OverlayIds.Sectors =>
        [
            new("items", ["sectors.items.*"]),
            new("compare", ["sectors.compare", "sectors.values"]),
            WhenOf(overlayId),
            LookOf(overlayId, "sectors.layout"),
        ],
        _ => [],
    };

    /// <summary>
    /// O que a tela mostra junto, numa linha só (L.24): a opção da chave aparece na linha da opção do valor e conta com ela
    /// (o "alterada" da linha vale pelas duas). Uma coluna e o formato dela (o botão na linha); o Aparecer do Radar e a
    /// Distância, dentro do cartão "Com carro chegando"; a rotação do Mapa e a rotação guardada por pista.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SameLine { get; } = new Dictionary<string, string>
    {
        ["standings.flag"] = "standings.columns.flag",
        ["standings.car"] = "standings.columns.car",
        ["standings.iRating"] = "standings.columns.iRating",
        ["standings.license"] = "standings.columns.license",
        ["standings.tire"] = "standings.columns.tire",
        ["standings.stint"] = "standings.columns.stint",
        ["standings.gapDecimals"] = "standings.columns.gap",
        ["relative.gapDecimals"] = "relative.columns.gap",
        ["radar.approachCars"] = "radar.appear",
        ["map.rotationByTrack"] = "map.rotation",
    };

    /// <summary>A linha da tela de uma opção (o caminho, com o "@"/"!" quando há): ela mesma, ou a de <see cref="SameLine"/>.</summary>
    public static string LineOf(string spec) => SameLine.TryGetValue(spec, out var line) ? line : spec;

    /// <summary>
    /// O que está nos perfis e não é opção de nenhuma seção, com o motivo (o teste-guarda confere que toda propriedade da
    /// configuração de cada overlay está numa seção ou aqui).
    /// </summary>
    public static IReadOnlyDictionary<string, string> NotOnScreen { get; } = new Dictionary<string, string>
    {
        ["standings.refreshHz"] = "sem opção própria na tela: a taxa das tabelas se ajusta em Configurações › Desempenho (docs/04 §1)",
        ["standings.classTop"] = "sem opção na tela: o Top por classe só existe no arquivo do perfil (a tela mexe no da sua classe e no das outras)",
        ["fuel.refreshHz"] = "sem opção na tela: o Combustível atualiza na taxa do perfil (5 Hz no padrão)",
        ["map.aheadOrDefault"] = "não é opção: é o map.aheadMeters com o padrão no lugar de um valor fora das escolhas, gravado junto",
        ["fuel.mandatoryStopBySeries"] = "é por série, não uma preferência: o \"Restaurar\" não mexe (L.16)",
        ["standings.columns.trend"] = "a tendência de ritmo (cálculo 2.6) ainda não existe: fica no roadmap, fora da tela (GR-020, decisão 3)",
        ["relative.columns.trend"] = "a tendência de ritmo (cálculo 2.6) ainda não existe: fica no roadmap, fora da tela (GR-020, decisão 3)",
    };

    /// <summary>"Quando aparece", igual nos 9: o "Mostrar em" (e, no Radar, o Aparecer e a Distância).</summary>
    private static OptionSection WhenOf(string id, params string[] more) => new(When, [$"overlays.{id}.showIn", .. more]);

    /// <summary>"Aparência": a opacidade própria e o que for visual do overlay (a escala fica de fora, veja a classe).</summary>
    private static OptionSection LookOf(string id, params string[] more) => new(Look, [.. more, $"overlays.{id}.opacityOverride"]);
}

/// <summary>
/// "N alteradas", o "alterada" de cada linha e "Restaurar esta seção" (docs/03 §9, L.22 e L.24): compara o perfil com o
/// padrão do pacote dele (<see cref="PackDefaults"/>; sem pacote, os padrões de fábrica) linha por linha, pelo JSON do
/// perfil. A referência do "Quando aparece" e da "Aparência" é a de um perfil novo: as três sessões marcadas e a
/// opacidade geral.
/// </summary>
public static class OptionChanges
{
    /// <summary>O perfil com as opções do overlay como no padrão do pacote; o resto (posição, escala, ligado) igual.</summary>
    public static Profile Reference(Profile profile, string overlayId)
    {
        var reset = PackDefaults.Reset(profile, overlayId);
        var config = profile.Overlay(overlayId);
        var defaults = OverlayConfig.Default(overlayId);
        return reset.With(overlayId, config with { ShowIn = defaults.ShowIn, OpacityOverride = null });
    }

    /// <summary>Quantas linhas de cada seção do overlay estão diferentes do padrão do pacote (chave da seção → N).</summary>
    public static IReadOnlyDictionary<string, int> Count(Profile profile, string overlayId)
    {
        var current = ToJson(profile, overlayId);
        var reference = ToJson(Reference(profile, overlayId), overlayId);
        return OptionSections.For(overlayId, profile).ToDictionary(s => s.Key, s => Count(current, reference, s.Paths));
    }

    /// <summary>O total do overlay (a barra de cima: "3 opções alteradas").</summary>
    public static int Total(Profile profile, string overlayId) => Count(profile, overlayId).Values.Sum();

    /// <summary>Quantas linhas (os caminhos com os ".*" abertos, juntos por <see cref="OptionSections.LineOf"/>) mudaram.</summary>
    public static int Count(JsonObject current, JsonObject reference, IEnumerable<string> paths) =>
        ChangedLines(current, reference, paths).Count;

    /// <summary>
    /// As linhas alteradas do overlay, de todas as seções ("standings.columns.flag", "map.filter@Near"): a tela põe o
    /// "alterada" em cada uma (docs/03 §9). A chave é a de <see cref="OptionSections.LineOf"/>.
    /// </summary>
    public static IReadOnlySet<string> ChangedLines(Profile profile, string overlayId)
    {
        var current = ToJson(profile, overlayId);
        var reference = ToJson(Reference(profile, overlayId), overlayId);
        var lines = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in OptionSections.For(overlayId, profile))
            lines.UnionWith(ChangedLines(current, reference, section.Paths));
        return lines;
    }

    /// <summary>
    /// O que a tela de configurar mostra de uma vez: o "N alteradas" de cada seção e as linhas com "alterada" (um JSON só
    /// do perfil e um da referência; a tela refaz a cada mudança do perfil, nunca por quadro).
    /// </summary>
    public static OptionChangeSummary Summary(Profile profile, string overlayId)
    {
        var current = ToJson(profile, overlayId);
        var reference = ToJson(Reference(profile, overlayId), overlayId);
        var lines = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>();
        foreach (var section in OptionSections.For(overlayId, profile))
        {
            var changed = ChangedLines(current, reference, section.Paths);
            counts[section.Key] = changed.Count;
            lines.UnionWith(changed);
        }
        return new OptionChangeSummary(counts, lines);
    }

    /// <summary>As linhas de cada seção (chave da seção → as chaves das linhas, na ordem dos caminhos).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Lines(Profile profile, string overlayId)
    {
        var current = ToJson(profile, overlayId);
        var reference = ToJson(Reference(profile, overlayId), overlayId);
        return OptionSections.For(overlayId, profile).ToDictionary(s => s.Key,
            s => (IReadOnlyList<string>)Leaves(current, reference, s.Paths).Select(OptionSections.LineOf).Distinct().ToList());
    }

    private static HashSet<string> ChangedLines(JsonObject current, JsonObject reference, IEnumerable<string> paths) =>
        Leaves(current, reference, paths).Where(spec => Changed(current, reference, spec))
            .Select(OptionSections.LineOf).ToHashSet(StringComparer.Ordinal);

    /// <summary>A opção difere do padrão (com "@" e "!", só a parte dela; veja <see cref="OptionSection"/>).</summary>
    private static bool Changed(JsonObject current, JsonObject reference, string spec)
    {
        var (path, mode, value) = Split(spec);
        var now = Find(current, path);
        var standard = Find(reference, path);
        return mode switch
        {
            '@' => Is(now, value) != Is(standard, value),
            '!' => !JsonNode.DeepEquals(Is(now, value) ? standard : now, standard),
            _ => !JsonNode.DeepEquals(now, standard),
        };
    }

    /// <summary>Se a opção volta ao padrão no "Restaurar" desta seção (com "@" e "!", só quando a parte é dela).</summary>
    private static bool Restores(JsonObject current, JsonObject reference, string spec)
    {
        var (path, mode, value) = Split(spec);
        var now = Find(current, path);
        return mode switch
        {
            '@' => Is(now, value) || Is(Find(reference, path), value),
            '!' => !Is(now, value),
            _ => true,
        };
    }

    /// <summary>"map.filter@Near" → ("map.filter", '@', "Near"); sem o sinal, o modo é ' '.</summary>
    private static (string Path, char Mode, string Value) Split(string spec)
    {
        var at = spec.IndexOfAny(['@', '!']);
        return at < 0 ? (spec, ' ', "") : (spec[..at], spec[at], spec[(at + 1)..]);
    }

    private static bool Is(JsonNode? node, string value) =>
        node is JsonValue v && v.TryGetValue<string>(out var text) && text == value;

    /// <summary>O caminho no JSON, sem a parte do valor ("map.filter@Near" → "map.filter").</summary>
    public static string PathOf(string spec) => Split(spec).Path;

    /// <summary>
    /// "Restaurar esta seção": as opções da seção (e as de <see cref="OptionSection.AlsoRestores"/>) voltam para o padrão
    /// do pacote; as outras seções, a escala e a posição ficam como estão.
    /// </summary>
    public static Profile Restore(Profile profile, string overlayId, string sectionKey)
    {
        var section = OptionSections.For(overlayId, profile).FirstOrDefault(s => s.Key == sectionKey);
        if (section is null)
            return profile;
        var current = ToJson(profile, overlayId);
        var reference = ToJson(Reference(profile, overlayId), overlayId);
        foreach (var spec in Leaves(current, reference, [.. section.Paths, .. section.AlsoRestores ?? []]).ToList())
        {
            if (!Restores(current, reference, spec))
                continue;
            var path = Split(spec).Path;
            var (parent, name) = Parent(current, path, create: true);
            if (parent is null)
                continue;
            var value = Find(reference, path);
            if (value is null)
                parent.Remove(name);
            else
                parent[name] = value.DeepClone();
        }
        return current.Deserialize<Profile>(JsonStore.Options) ?? profile;
    }

    /// <summary>O perfil em JSON, com a configuração do overlay mesmo quando ainda não foi gravada (a padrão).</summary>
    public static JsonObject ToJson(Profile profile, string overlayId) =>
        JsonSerializer.SerializeToNode(profile.With(overlayId, profile.Overlay(overlayId)), JsonStore.Options)!.AsObject();

    /// <summary>Os caminhos de folha: "a.b.*" vira um caminho por propriedade de "a.b", nos dois JSON.</summary>
    private static IEnumerable<string> Leaves(JsonObject current, JsonObject reference, IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (!path.EndsWith(".*", StringComparison.Ordinal))
            {
                yield return path;
                continue;
            }
            var prefix = path[..^2];
            var names = new List<string>();
            foreach (var root in new[] { current, reference })
            {
                if (Find(root, prefix) is JsonObject obj)
                    names.AddRange(obj.Select(p => p.Key).Where(k => !names.Contains(k)));
            }
            // O que não tem linha na tela (a tendência de ritmo, GR-020) fica fora do ".*", senão contaria sem marca.
            foreach (var name in names)
            {
                var leaf = prefix + "." + name;
                if (!OptionSections.NotOnScreen.ContainsKey(leaf))
                    yield return leaf;
            }
        }
    }

    private static JsonNode? Find(JsonObject root, string path)
    {
        JsonNode? node = root;
        foreach (var part in path.Split('.'))
        {
            if (node is not JsonObject obj || !obj.TryGetPropertyValue(part, out node))
                return null;
        }
        return node;
    }

    private static (JsonObject? Parent, string Name) Parent(JsonObject root, string path, bool create)
    {
        var parts = path.Split('.');
        var node = root;
        foreach (var part in parts[..^1])
        {
            if (node[part] is JsonObject next)
            {
                node = next;
            }
            else if (create)
            {
                next = new JsonObject();
                node[part] = next;
                node = next;
            }
            else
            {
                return (null, parts[^1]);
            }
        }
        return (node, parts[^1]);
    }
}
