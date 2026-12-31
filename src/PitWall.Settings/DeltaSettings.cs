using System.Text.Json;
using System.Text.Json.Serialization;
using PitWall.Core.Tracking;

namespace PitWall.Settings;

public enum DeltaWidth { Narrow, Normal, Wide }

/// <summary>
/// Itens do Delta (docs/04 §6). Desde 2026-11-15 o padrão é o Delta mínimo: barra, número e referência; a volta
/// prevista e os setores continuam como opção (decisão de 2026-10-24), desligados para quem não escolheu. Perfil salvo
/// mantém o que tem.
/// </summary>
public sealed record DeltaItems
{
    public bool Bar { get; init; } = true;
    public bool Number { get; init; } = true;
    public bool Reference { get; init; } = true;
    public bool Predicted { get; init; }
    public bool Sectors { get; init; }
}

/// <summary>Configuração do Delta, guardada no perfil.</summary>
public sealed record DeltaSettings
{
    public DeltaItems Items { get; init; } = new();

    /// <summary>"Comparar com": a melhor na sessão é o padrão, igual ao painel do carro (decisão de 2026-11-14).</summary>
    [JsonConverter(typeof(DeltaReferenceJsonConverter))]
    public DeltaReference Reference { get; init; } = DeltaReference.SessionBest;

    /// <summary>Delta que enche a barra de um lado, em segundos (0,5 · 1 · 2).</summary>
    public double Range { get; init; } = 1;

    public bool ColorNumber { get; init; } = true;
    public DeltaWidth Width { get; init; } = DeltaWidth.Normal;
}

/// <summary>
/// Lê o "Comparar com" do Delta pelo nome. Um nome que deixou de existir (a "Melhor da classe", a "Melhor pessoal" e
/// a "Última volta" de antes de 2026-11-14), um número, um objeto ou uma lista abre em
/// <see cref="DeltaReference.SessionBest"/>, em vez de o perfil inteiro virar ".bad".
/// </summary>
public sealed class DeltaReferenceJsonConverter : JsonConverter<DeltaReference>
{
    public override DeltaReference Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var name = reader.GetString();
            foreach (var value in Enum.GetValues<DeltaReference>())
            {
                if (string.Equals(value.ToString(), name, StringComparison.OrdinalIgnoreCase))
                    return value;
            }
        }
        // Objeto ou lista no lugar do nome: pula o valor inteiro, senão o resto do perfil não seria lido.
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            reader.Skip();
        return DeltaReference.SessionBest;
    }

    public override void Write(Utf8JsonWriter writer, DeltaReference value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
