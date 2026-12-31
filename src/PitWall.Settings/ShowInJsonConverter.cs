using System.Text.Json;
using System.Text.Json.Serialization;
using PitWall.Core.Rules;

namespace PitWall.Settings;

/// <summary>
/// Lê e grava o "Mostrar em" de cada overlay pelos nomes das sessões marcadas ("Practice, Qualify, Race"). Também lê as
/// escolhas fixas de antes da L.19 (perfil até a versão 4, ou um backup antigo): "Sempre no carro" (<c>InCar</c>) vira as
/// três, "Quali e corrida" (<c>QualifyAndRace</c>) vira Quali + Corrida, "Só em corrida" (<c>RaceOnly</c>) vira Corrida.
/// "Com carro ao lado" e "Com carro chegando", que eram do Radar, viram as três e levam uma marca
/// (<see cref="LegacyCarsNearby"/>, <see cref="LegacyCarsApproaching"/>) que o <see cref="SettingsMigrator"/> passa para
/// o <see cref="RadarSettings.Appear"/> e tira; ela nunca é gravada. Um nome que não existe, nenhuma marcação, um número,
/// um objeto ou uma lista abrem com as três, em vez de o perfil inteiro virar ".bad" ou o overlay sumir por engano.
/// </summary>
public sealed class ShowInJsonConverter : JsonConverter<ShowIn>
{
    /// <summary>"Com carro ao lado" lido de um perfil antigo (só até o migrador).</summary>
    internal const ShowIn LegacyCarsNearby = (ShowIn)0x100;

    /// <summary>"Com carro chegando" lido de um perfil antigo (só até o migrador).</summary>
    internal const ShowIn LegacyCarsApproaching = (ShowIn)0x200;

    internal const ShowIn LegacyMarks = LegacyCarsNearby | LegacyCarsApproaching;

    public override ShowIn Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return Parse(reader.GetString());
        // Objeto ou lista no lugar do nome: pula o valor inteiro, senão o resto do perfil não seria lido.
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            reader.Skip();
        return ShowIn.All;
    }

    public override void Write(Utf8JsonWriter writer, ShowIn value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Format(value));

    /// <summary>As sessões marcadas pelos nomes, na ordem treino, quali, corrida ("Practice, Qualify, Race").</summary>
    public static string Format(ShowIn value)
    {
        var names = new List<string>(3);
        if ((value & ShowIn.Practice) != 0)
            names.Add(nameof(ShowIn.Practice));
        if ((value & ShowIn.Qualify) != 0)
            names.Add(nameof(ShowIn.Qualify));
        if ((value & ShowIn.Race) != 0)
            names.Add(nameof(ShowIn.Race));
        return names.Count == 0 ? nameof(ShowIn.None) : string.Join(", ", names);
    }

    private static readonly (string Name, ShowIn Value)[] Names =
    [
        (nameof(ShowIn.Practice), ShowIn.Practice),
        (nameof(ShowIn.Qualify), ShowIn.Qualify),
        (nameof(ShowIn.Race), ShowIn.Race),
        (nameof(ShowIn.All), ShowIn.All),
        (nameof(ShowIn.None), ShowIn.None),
        // As escolhas fixas até a versão 4 do perfil.
        ("InCar", ShowIn.All),
        ("QualifyAndRace", ShowIn.Qualify | ShowIn.Race),
        ("RaceOnly", ShowIn.Race),
        ("CarsNearby", ShowIn.All | LegacyCarsNearby),
        ("CarsApproaching", ShowIn.All | LegacyCarsApproaching),
    ];

    internal static ShowIn Parse(string? text)
    {
        var result = ShowIn.None;
        foreach (var part in (text ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var found = false;
            foreach (var (name, value) in Names)
            {
                if (string.Equals(name, part, StringComparison.OrdinalIgnoreCase))
                {
                    result |= value;
                    found = true;
                    break;
                }
            }
            if (!found)
                return ShowIn.All;
        }
        return (result & ShowIn.All) == 0 ? ShowIn.All : result;
    }
}
