namespace PitWall.Core.Formatting;

/// <summary>
/// Qual logo usar para um carro, pelo nome que o jogo manda ("Global Mazda MX-5 Cup" → mazda). Vale a marca que
/// aparece primeiro no nome ("Williams-Toyota FW31" → williams; "Super Formula SF23 - Toyota" → Super Formula); no
/// mesmo ponto, a expressão mais longa ("Super Formula Lights"). As chaves são os arquivos em
/// Overlays/Assets/Logos; sem marca conhecida, nulo (o overlay mostra as iniciais).
/// </summary>
public static class CarBrands
{
    // Tirado da lista oficial de carros do iRacing (campo "logo" de cada carro), conferida em 2026-10-09.
    private static readonly (string Phrase, string Key)[] Phrases =
    [
        ("Acura", "acura"),
        ("Aston Martin", "astonmartin"),
        ("Audi", "audi"),
        ("BMW", "bmw"),
        ("Buick", "buicklesabre87"),
        ("Cadillac", "cadillac"),
        ("Caterham", "caterham"),
        ("Chevrolet", "chevrolet"), ("Chevy", "chevrolet"), ("Corvette", "chevrolet"),
        ("Dallara", "dallara"),
        ("Dodge", "dodgeram"), ("RAM", "dodgeram"),
        ("Ferrari", "ferrari"),
        ("FIA F4", "formulair04"), ("Formula iR-04", "formulair04"),
        ("Ford", "ford"),
        ("Formula Renault 2.0", "formularenault20"), ("Formula Renault 3.5", "formularenault35"),
        ("Formula Vee", "formulavee"),
        ("Holden", "holden"),
        ("Honda", "honda"),
        ("HPD", "hpd"),
        ("Hyundai", "hyundai"),
        ("Kia", "kia"),
        ("Lamborghini", "lamborghini"),
        ("Legends", "legends"),
        ("Ligier", "ligier"),
        ("Lotus", "lotus"),
        ("Mazda", "mazda"), ("MX-5", "mazda"), ("Pro Mazda", "promazda"),
        ("McLaren", "mclaren"),
        // Os GT3/GT4 usam a logo da AMG; os F1, a da Mercedes.
        ("Mercedes", "amg"), ("Mercedes-AMG W12", "mercedesf1"), ("Mercedes-AMG W13", "mercedes"),
        ("Nissan", "nissan"),
        ("Pontiac", "pontiac"),
        ("Porsche", "porsche"),
        ("Pro 2 Truck", "pro2truck"), ("Pro 2 Lite", "pro2truck"), ("Pro 4 Truck", "pro4truck"),
        ("Radical", "radical"),
        ("Ray", "rayracing"),
        ("Renault", "renault"),
        ("Riley", "rileytechnologies"),
        ("Ruf", "ruf"),
        ("SCCA", "scca"), ("Spec Racer", "scca"),
        ("Skip Barber", "skipbarber"),
        ("SRX", "srx"),
        ("Subaru", "subaru"),
        ("Super Formula", "superformulasf23"), ("Super Formula Lights", "superformulalights"),
        ("Toyota", "toyota"),
        ("Volkswagen", "volkswagen"), ("VW", "volkswagen"),
        ("Williams", "williams"),
    ];

    public static string? LogoKey(string? carName)
    {
        if (string.IsNullOrWhiteSpace(carName))
            return null;
        string? best = null;
        int bestAt = int.MaxValue, bestLength = 0;
        foreach (var (phrase, key) in Phrases)
        {
            var at = IndexOfWord(carName, phrase);
            if (at < 0 || at > bestAt || (at == bestAt && phrase.Length <= bestLength))
                continue;
            (best, bestAt, bestLength) = (key, at, phrase.Length);
        }
        return best;
    }

    /// <summary>Posição da expressão como palavra inteira ("Ray" não casa com "Raymond"); −1 se não houver.</summary>
    private static int IndexOfWord(string text, string phrase)
    {
        for (var at = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = text.IndexOf(phrase, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + phrase.Length;
            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                return at;
        }
        return -1;
    }
}
