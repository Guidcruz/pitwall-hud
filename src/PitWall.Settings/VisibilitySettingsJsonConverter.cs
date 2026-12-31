using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using PitWall.Core.Rules;

namespace PitWall.Settings;

/// <summary>
/// Lê as regras automáticas do perfil ("rules") e guarda, ao lado, a antiga "Mostrar só em sessões de corrida"
/// ("onlyRaceSessions"), que saiu na L.19 (decisão do Guilherme de 2026-11-17). Ela não existe mais no
/// <see cref="VisibilitySettings"/>; o <see cref="SettingsMigrator"/> pergunta por <see cref="OnlyRaceSessions"/> logo
/// depois da leitura e converte os 9 overlays para só "Corrida". Nunca é gravada.
/// </summary>
public sealed class VisibilitySettingsJsonConverter : JsonConverter<VisibilitySettings>
{
    private const string LegacyName = "onlyRaceSessions";

    // A marca fica presa à instância lida (sem campo novo no Core) e some com ela.
    private static readonly ConditionalWeakTable<VisibilitySettings, object> OnlyRace = new();

    /// <summary>Se o arquivo de onde estas regras vieram tinha a "Mostrar só em sessões de corrida" ligada.</summary>
    public static bool OnlyRaceSessions(VisibilitySettings rules) => OnlyRace.TryGetValue(rules, out _);

    public override VisibilitySettings? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var element = document.RootElement;
        if (element.ValueKind != JsonValueKind.Object)
            return new VisibilitySettings();
        // Sem este conversor na chamada de dentro (ele está na propriedade do perfil): lê os campos de sempre.
        var rules = element.Deserialize<VisibilitySettings>(options) ?? new VisibilitySettings();
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, LegacyName, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.True)
            {
                OnlyRace.AddOrUpdate(rules, true);
            }
        }
        return rules;
    }

    public override void Write(Utf8JsonWriter writer, VisibilitySettings value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}
