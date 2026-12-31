using PitWall.Core.Tracking;

namespace PitWall.Core.Calc;

/// <summary>Uma corrida salva: consumo médio das voltas válidas e quantas foram (docs/05 §5.1.8).</summary>
/// <param name="DateUtc">Quando a corrida terminou.</param>
/// <param name="LapTimeSec">Tempo médio das voltas válidas, para estimar as voltas de uma corrida por tempo.</param>
public sealed record FuelRace(DateTime DateUtc, double PerLap, int Laps, double? LapTimeSec);

/// <summary>
/// Consumo salvo de uma combinação de carro e pista: as últimas corridas (até <see cref="FuelHistory.KeptRaces"/>) e
/// quantas já foram salvas ao todo.
/// </summary>
/// <param name="Key">Carro + pista + configuração (<see cref="FuelHistory.KeyFor"/>).</param>
/// <param name="Car">Nome do carro, para a lista "Consumo salvo".</param>
/// <param name="Track">Pista e configuração, para a lista.</param>
public sealed record SavedConsumption(string Key, string Car, string Track, IReadOnlyList<FuelRace> Races, int Count)
{
    /// <summary>Média das últimas corridas, ponderada pelas voltas válidas de cada uma.</summary>
    public double PerLap => FuelHistory.Weighted(Races, r => r.PerLap);

    /// <summary>Tempo médio de volta das últimas corridas (nulo se nenhuma tem).</summary>
    public double? LapTimeSec =>
        Races.Any(r => r.LapTimeSec is > 0) ? FuelHistory.Weighted(Races.Where(r => r.LapTimeSec is > 0).ToList(), r => r.LapTimeSec!.Value) : null;

    public DateTime LastRaceUtc => Races.Count == 0 ? DateTime.MinValue : Races.Max(r => r.DateUtc);
}

/// <summary>Uma corrida que terminou, pronta para ir para o consumo salvo daquela combinação.</summary>
public sealed record FinishedRace(string Key, string Car, string Track, FuelRace Race);

/// <summary>Consumo salvo por carro e pista para o planejador pré-corrida (docs/05 §5.1.8).</summary>
public static class FuelHistory
{
    /// <summary>Quantas corridas entram na média.</summary>
    public const int KeptRaces = 5;

    /// <summary>Menos voltas válidas que isso não diz nada sobre o consumo (corrida abandonada no começo).</summary>
    public const int MinValidLaps = 3;

    /// <summary>"ferrari-296-gt3@interlagos-grand-prix": o carro e a chave da pista (com a configuração).</summary>
    public static string KeyFor(string car, string trackKey) => Slug(car) + "@" + trackKey;

    /// <summary>Consumo da corrida pelas voltas válidas; nulo com menos de <see cref="MinValidLaps"/>.</summary>
    public static FuelRace? FromLaps(LapHistory laps, DateTime dateUtc)
    {
        var valid = laps.Laps.Where(l => l.Valid && l.FuelUsed > 0).ToList();
        if (valid.Count < MinValidLaps)
            return null;
        var lapTimes = valid.Where(l => l.LapTimeSec > 0).ToList();
        return new FuelRace(dateUtc, valid.Average(l => l.FuelUsed), valid.Count,
            lapTimes.Count > 0 ? lapTimes.Average(l => l.LapTimeSec) : null);
    }

    /// <summary>Junta uma corrida ao que já estava salvo: guarda as últimas <see cref="KeptRaces"/> e soma a contagem.</summary>
    public static SavedConsumption Add(SavedConsumption? saved, FinishedRace race)
    {
        var races = (saved?.Races ?? []).Append(race.Race).OrderBy(r => r.DateUtc).TakeLast(KeptRaces).ToList();
        return new SavedConsumption(race.Key, race.Car, race.Track, races, (saved?.Count ?? 0) + 1);
    }

    internal static double Weighted(IReadOnlyList<FuelRace> races, Func<FuelRace, double> value)
    {
        var laps = races.Sum(r => Math.Max(r.Laps, 1));
        return laps == 0 ? 0 : races.Sum(r => value(r) * Math.Max(r.Laps, 1)) / laps;
    }

    private static string Slug(string text)
    {
        var chars = text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "car" : slug;
    }
}
