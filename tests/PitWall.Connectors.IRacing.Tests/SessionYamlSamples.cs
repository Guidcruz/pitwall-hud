using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// Os YAMLs da corrida de conferência em Oulton Park (2026-11-14, 33 carros), com nomes e IDs trocados por
/// <c>tools/qa/anonymize-session-yaml.ps1</c>, e o caminho de leitura de antes do recorte, como referência.
/// </summary>
internal static partial class SessionYamlSamples
{
    /// <summary>
    /// O arquivo da sessão 0 (treino, 58 KB), 1 (quali, 71 KB) e 2 (corrida, 81 KB), com as linhas em '\n' como o jogo
    /// manda (o core.autocrlf do git pode ter posto CRLF na cópia de trabalho).
    /// </summary>
    public static string Oulton(int session) =>
        Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", $"oulton-session{session}.yaml")))
            .ReplaceLineEndings("\n");

    private static readonly string[] FreeTextKeys =
    [
        "UserName", "TeamName", "AbbrevName", "Initials", "CarScreenName", "CarScreenNameShort",
        "CarClassShortName", "TrackDisplayName", "TrackDisplayShortName", "TrackConfigName", "TrackName",
        "TrackCity", "TrackCountry", "SeriesName", "SessionName", "ClubName", "DivisionName", "FlairName",
        "CarDesignStr", "HelmetDesignStr", "SuitDesignStr", "CarNumberDesignStr", "CarSponsor_1", "CarSponsor_2",
    ];

    [GeneratedRegex(@"^(\s*-?\s*)(\w+):[ \t]+(.+?)\s*$")]
    private static partial Regex KeyValueLine();

    /// <summary>O <c>SessionInfoParser.Sanitize</c> de antes do recorte (YAML inteiro, regex por linha).</summary>
    public static string LegacySanitize(string yaml)
    {
        var sb = new StringBuilder(yaml.Length + 1024);
        foreach (var line in yaml.AsSpan().EnumerateLines())
        {
            var text = line.ToString();
            var match = KeyValueLine().Match(text);
            if (match.Success && Array.IndexOf(FreeTextKeys, match.Groups[2].Value) >= 0)
            {
                var value = match.Groups[3].Value;
                if (!(value.Length >= 2 && value[0] == value[^1] && value[0] is '\'' or '"'))
                    text = $"{match.Groups[1].Value}{match.Groups[2].Value}: '{value.Replace("'", "''")}'";
            }
            sb.Append(text).Append('\n');
        }
        return sb.ToString();
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Todos os campos, também os das listas (o Equals do record compara as listas por referência).</summary>
    public static string Fields(SessionInfo session) => JsonSerializer.Serialize(session, Json);

    /// <summary>
    /// Troca o valor das linhas com a chave <paramref name="key"/> (como "   LapsDriven: 2.977") pelo que
    /// <paramref name="value"/> der para o número da ocorrência; nulo deixa a linha como está.
    /// </summary>
    public static string ReplaceValues(string yaml, string key, Func<int, string?> value)
    {
        var n = 0;
        return KeyLine(key).Replace(yaml, m => value(n++) is { } v ? m.Groups[1].Value + " " + v : m.Value);
    }

    /// <summary>Quantas linhas têm a chave <paramref name="key"/>.</summary>
    public static int Count(string yaml, string key) => KeyLine(key).Count(yaml);

    private static Regex KeyLine(string key) => new($@"(?m)^(\s*-?\s*{Regex.Escape(key)}:)[ \t]*[^\r\n]*");
}
