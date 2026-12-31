using System.Globalization;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Settings;

namespace PitWall.Overlays.Standings;

/// <summary>Formatos das colunas do Standings (docs/04 §1 · Aba Colunas). O Relative usa os mesmos.</summary>
public static class StandingsFormat
{
    /// <summary>Completo "Rafael Almeida" · Inicial "R. Almeida" · Sobrenome "Almeida" · Sigla "ALM".</summary>
    public static string Name(string fullName, NameFormat format)
    {
        var name = fullName.Trim();
        var space = name.IndexOf(' ');
        if (space < 0 || format == NameFormat.Full)
            return format == NameFormat.Abbreviation ? Abbreviate(name) : name;
        var first = name[..space];
        var last = name[(space + 1)..].Trim();
        return format switch
        {
            NameFormat.Initial => $"{first[0]}. {last}",
            NameFormat.Last => last,
            NameFormat.Abbreviation => Abbreviate(last.Split(' ')[^1]),
            _ => name,
        };
    }

    /// <summary>
    /// Coluna Piloto. Numa corrida de equipe (docs/11): o nome da equipe, o de quem está ao volante ou os dois
    /// ("Apex Endurance · R. Almeida"); fora dela, ou sem nome de equipe, só o piloto.
    /// </summary>
    public static string Driver(Driver driver, bool teamRace, NameFormat format, TeamNameMode mode)
    {
        var name = Name(driver.Name, format);
        if (!teamRace || string.IsNullOrWhiteSpace(driver.TeamName))
            return name;
        var team = driver.TeamName.Trim();
        return mode switch
        {
            TeamNameMode.Team => team,
            TeamNameMode.Both => $"{team} · {name}",
            _ => name,
        };
    }

    /// <summary>
    /// Marca e modelo a partir do nome do carro do jogo: "Ferrari 296 GT3" + curto "296 GT3" → ("Ferrari", "296 GT3").
    /// Sem nome curto, a marca é a primeira palavra.
    /// </summary>
    public static (string Brand, string Model) SplitCar(string carName, string? carNameShort)
    {
        var name = carName.Trim();
        if (!string.IsNullOrWhiteSpace(carNameShort) && name.Length > carNameShort.Length
            && name.EndsWith(carNameShort, StringComparison.OrdinalIgnoreCase))
            return (name[..^carNameShort.Length].Trim(), carNameShort.Trim());
        var space = name.IndexOf(' ');
        return space < 0 ? (name, carNameShort ?? name) : (name[..space], carNameShort ?? name[(space + 1)..]);
    }

    /// <summary>Texto da coluna Carro (o logo, quando houver, é desenhado à parte).</summary>
    public static string CarText(Driver driver, CarFormat format)
    {
        var (brand, model) = SplitCar(driver.CarName, driver.CarNameShort);
        return format switch
        {
            CarFormat.Logo => "",
            CarFormat.LogoModel or CarFormat.Model => model,
            CarFormat.Brand => brand,
            CarFormat.BrandModel => driver.CarName,
            CarFormat.Abbreviation => Abbreviate(new string(brand.Where(char.IsLetter).ToArray())),
            _ => model,
        };
    }

    /// <summary>Iniciais da marca no quadrado tracejado (sem logo, docs/02 §Ícones).</summary>
    public static string CarMonogram(Driver driver)
    {
        var letters = new string(SplitCar(driver.CarName, driver.CarNameShort).Brand.Where(char.IsLetter).ToArray());
        return letters.Length == 0 ? "—" : letters[..Math.Min(2, letters.Length)].ToUpperInvariant();
    }

    /// <summary>Licença como o jogo mostra: "B 3.21" · "B" · "3.21" (docs/05 §5.17).</summary>
    public static string License(License license, LicenseFormat format)
    {
        var letter = license.Class == LicenseClass.Pro ? "P" : license.Class.ToString();
        var sr = license.SafetyRating.ToString("0.00", CultureInfo.InvariantCulture);
        return format switch
        {
            LicenseFormat.Letter => letter,
            LicenseFormat.SafetyRatingOnly => sr,
            _ => $"{letter} {sr}",
        };
    }

    /// <summary>
    /// Segundos do stint na chave do texto guardado (L.8): inteiros, como o <see cref="RaceFormat.Duration"/> mostra;
    /// fora do intervalo válido, −1 (vira "—", como o próprio Duration faria); 0 quando o formato só mostra voltas,
    /// porque aí o texto não depende do tempo e não precisa ser refeito a cada segundo.
    /// </summary>
    public static double StintSecondsKey(double seconds, StintFormat format) =>
        format == StintFormat.Laps ? 0
        : seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds) ? -1
        : Math.Floor(seconds);

    /// <summary>"2.4k" (pt/es "2,4k") ou "2412".</summary>
    public static string IRating(int iRating, IRatingFormat format, CultureInfo culture) =>
        format == IRatingFormat.Short ? RaceFormat.Thousands(iRating, culture) : iRating.ToString(culture);

    private static string Abbreviate(string word) =>
        word.Length == 0 ? "" : word[..Math.Min(3, word.Length)].ToUpper(CultureInfo.InvariantCulture);
}
