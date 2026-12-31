using System.Text.Json;
using System.Text.Json.Nodes;

namespace PitWall.Settings.Tests;

/// <summary>
/// Muda uma linha da tela de configurar (docs/03 §9, L.24) para um valor diferente do de agora, pelo JSON do perfil: o
/// teste das contas (aqui) e o da tela (<c>PitWall.App.Tests</c>, que liga este arquivo) passam por cada linha de cada
/// overlay sem uma lista de valores à mão. Um valor de escolha vai para a próxima escolha do enum; um número, para um
/// vizinho (ou uma escolha da tela, quando a opção tem lista); uma lista, de trás para a frente.
/// </summary>
internal static class ProfileMutations
{
    /// <summary>Valores que a tela oferece, para a mudança cair numa escolha de verdade (as pílulas marcam).</summary>
    private static readonly Dictionary<string, int[]> Choices = new(StringComparer.Ordinal)
    {
        ["map.aheadMeters"] = [200, 800],
        ["radar.approachCars"] = [2, 5],
        ["map.rotation"] = [90, 180],
        ["relative.ahead"] = [2, 4],
        ["relative.behind"] = [2, 4],
        ["standings.gapDecimals"] = [3, 1],
        ["relative.gapDecimals"] = [3, 1],
    };

    /// <summary>O perfil com a linha <paramref name="line"/> (chave de <see cref="OptionSections.LineOf"/>) mudada.</summary>
    public static Profile Change(Profile profile, string overlayId, string line)
    {
        var json = OptionChanges.ToJson(profile, overlayId);
        var path = OptionChanges.PathOf(line);
        var mode = line.Length > path.Length ? line[path.Length] : ' ';
        var excluded = line.Length > path.Length ? line[(path.Length + 1)..] : "";
        var parts = path.Split('.');
        var parent = (JsonObject)parts[..^1].Aggregate((JsonNode)json, (node, part) => node[part]!);
        var name = parts[^1];
        parent[name] = mode == '@' ? JsonValue.Create(excluded) : Other(path, parent[name], excluded);
        return json.Deserialize<Profile>(JsonStore.Options)!;
    }

    private static JsonNode? Other(string path, JsonNode? now, string excluded)
    {
        if (path.EndsWith(".showIn", StringComparison.Ordinal))
            return JsonValue.Create(now?.GetValue<string>() == "Race" ? "Practice" : "Race");
        if (path.EndsWith(".opacityOverride", StringComparison.Ordinal))
            return now is null ? JsonValue.Create(0.6) : null;
        switch (now)
        {
            case null:
                return JsonValue.Create(Choices.TryGetValue(path, out var first) ? first[0] : 1);
            case JsonArray list:
                return new JsonArray(list.Reverse().Select(n => n?.DeepClone()).ToArray());
            case JsonObject map:
                var copy = (JsonObject)map.DeepClone();
                copy["test-track"] = 90;
                return copy;
        }
        var value = (JsonValue)now;
        if (value.TryGetValue<bool>(out var flag))
            return JsonValue.Create(!flag);
        if (value.TryGetValue<string>(out var text))
            return JsonValue.Create(NextEnum(path, text, excluded));
        if (value.TryGetValue<int>(out var number))
        {
            if (Choices.TryGetValue(path, out var choices))
                return JsonValue.Create(choices.First(c => c != number));
            return JsonValue.Create(number + 1);
        }
        return JsonValue.Create(value.GetValue<double>() + 0.5);
    }

    /// <summary>O próximo valor do enum da opção (fora o de <paramref name="excluded"/>, a parte de outra seção).</summary>
    private static string NextEnum(string path, string now, string excluded)
    {
        var type = typeof(Profile);
        foreach (var part in path.Split('.'))
        {
            var property = type.GetProperties().Single(p => string.Equals(p.Name, part, StringComparison.OrdinalIgnoreCase));
            type = property.PropertyType;
        }
        type = Nullable.GetUnderlyingType(type) ?? type;
        var names = Enum.GetNames(type).Where(n => n != excluded).ToList();
        var at = names.IndexOf(now);
        return names[(at + 1) % names.Count];
    }
}
