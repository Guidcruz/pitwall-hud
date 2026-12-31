using System.Globalization;

namespace PitWall.Core.Formatting;

/// <summary>
/// Código de 3 letras do país ("BRA") a partir do nome em inglês que o jogo manda ("Brazil"), com a tabela de países
/// do próprio .NET (sem arquivo externo). Aceita também códigos de 2 ou 3 letras.
/// </summary>
public static class Countries
{
    // Nomes que os jogos usam e que não batem com o nome em inglês do Windows.
    private static readonly (string Name, string Code)[] Aliases =
    [
        ("USA", "USA"), ("United States of America", "USA"), ("US", "USA"),
        ("UK", "GBR"), ("Great Britain", "GBR"), ("England", "GBR"), ("Scotland", "GBR"), ("Wales", "GBR"),
        ("Northern Ireland", "GBR"),
        ("Russian Federation", "RUS"), ("South Korea", "KOR"), ("Korea, Republic of", "KOR"), ("Republic of Korea", "KOR"),
        ("Czech Republic", "CZE"), ("Turkey", "TUR"), ("Holland", "NLD"), ("The Netherlands", "NLD"),
        ("Hong Kong", "HKG"), ("Macau", "MAC"), ("Taiwan", "TWN"), ("Vietnam", "VNM"), ("Ivory Coast", "CIV"),
        ("UAE", "ARE"), ("United Arab Emirates", "ARE"), ("Bosnia and Herzegovina", "BIH"), ("North Macedonia", "MKD"),
        ("Palestine", "PSE"), ("State of Palestine", "PSE"),
    ];

    private static readonly Lazy<Dictionary<string, string>> ByName = new(Build);
    private static readonly Lazy<Dictionary<string, string>> TwoLetters = new(BuildTwoLetters);

    /// <summary>"BRA" para "Brazil", "bra" ou "BR"; nulo se não reconhecer.</summary>
    public static string? Alpha3(string? nameOrCode)
    {
        var key = nameOrCode?.Trim();
        if (string.IsNullOrEmpty(key) || key.Equals("None", StringComparison.OrdinalIgnoreCase))
            return null;
        return ByName.Value.TryGetValue(key, out var code) ? code : null;
    }

    /// <summary>"br" para "BRA": o nome do arquivo da bandeira; nulo se não reconhecer.</summary>
    public static string? Alpha2(string? alpha3) =>
        alpha3 is { Length: 3 } && TwoLetters.Value.TryGetValue(alpha3, out var two) ? two : null;

    private static Dictionary<string, string> BuildTwoLetters()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            try
            {
                var region = new RegionInfo(culture.Name);
                if (region.TwoLetterISORegionName.Length == 2 && region.ThreeLetterISORegionName.Length == 3)
                    map.TryAdd(region.ThreeLetterISORegionName, region.TwoLetterISORegionName.ToLowerInvariant());
            }
            catch (ArgumentException)
            {
            }
        }
        return map;
    }

    private static Dictionary<string, string> Build()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            RegionInfo region;
            try
            {
                region = new RegionInfo(culture.Name);
            }
            catch (ArgumentException)
            {
                continue;
            }
            var code = region.ThreeLetterISORegionName;
            if (code.Length != 3 || !code.All(char.IsLetter))
                continue;
            code = code.ToUpperInvariant();
            map.TryAdd(region.EnglishName, code);
            map.TryAdd(region.TwoLetterISORegionName, code);
            map.TryAdd(code, code);
        }
        foreach (var (name, code) in Aliases)
            map[name] = code;
        return map;
    }
}
