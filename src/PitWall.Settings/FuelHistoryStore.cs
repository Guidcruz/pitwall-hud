using PitWall.Core.Calc;

namespace PitWall.Settings;

/// <summary>
/// Consumo salvo por carro e pista em data/fuel-history.json (docs/01 §Persistência, docs/05 §5.1.8). Lido uma vez e
/// guardado em memória; o overlay consulta a cada atualização, a gravação acontece fora da thread da interface.
/// </summary>
public sealed class FuelHistoryStore(AppPaths paths)
{
    private const int CurrentSchemaVersion = 1;

    private readonly object _lock = new();
    private Dictionary<string, SavedConsumption>? _combos;

    public string FilePath => Path.Combine(paths.Data, "fuel-history.json");

    /// <summary>Uma combinação foi salva ou apagada (pode vir de qualquer thread).</summary>
    public event EventHandler? Changed;

    /// <summary>Todas as combinações, da corrida mais recente para a mais antiga.</summary>
    public IReadOnlyList<SavedConsumption> All()
    {
        lock (_lock)
            return Combos().Values.OrderByDescending(c => c.LastRaceUtc).ToList();
    }

    public SavedConsumption? Find(string key)
    {
        lock (_lock)
            return Combos().GetValueOrDefault(key);
    }

    /// <summary>Junta a corrida ao consumo salvo da combinação (últimas 5 corridas) e grava.</summary>
    public SavedConsumption Add(FinishedRace race)
    {
        SavedConsumption saved;
        lock (_lock)
        {
            var combos = Combos();
            saved = FuelHistory.Add(combos.GetValueOrDefault(race.Key), race);
            combos[race.Key] = saved;
            Save(combos);
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    public void Remove(string key)
    {
        lock (_lock)
        {
            var combos = Combos();
            if (!combos.Remove(key))
                return;
            Save(combos);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private Dictionary<string, SavedConsumption> Combos()
    {
        if (_combos is not null)
            return _combos;
        var file = JsonStore.Load(FilePath, () => new FuelHistoryFile());
        _combos = new Dictionary<string, SavedConsumption>();
        foreach (var c in file.Combos)
        {
            var races = c.Races.Where(r => r.PerLap > 0 && double.IsFinite(r.PerLap))
                .Select(r => new FuelRace(r.Date, r.PerLap, r.Laps, r.LapTime))
                .OrderBy(r => r.DateUtc).TakeLast(FuelHistory.KeptRaces).ToList();
            if (c.Key.Length > 0 && races.Count > 0)
                _combos[c.Key] = new SavedConsumption(c.Key, c.Car, c.Track, races, Math.Max(c.Count, races.Count));
        }
        return _combos;
    }

    private void Save(Dictionary<string, SavedConsumption> combos) => JsonStore.SaveAtomic(FilePath, new FuelHistoryFile
    {
        Combos = combos.Values.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => new ComboFile
        {
            Key = c.Key,
            Car = c.Car,
            Track = c.Track,
            Count = c.Count,
            Races = c.Races.Select(r => new RaceFile
            {
                Date = r.DateUtc,
                PerLap = Math.Round(r.PerLap, 4),
                Laps = r.Laps,
                LapTime = r.LapTimeSec is { } t ? Math.Round(t, 3) : null,
            }).ToList(),
        }).ToList(),
    });

    private sealed record FuelHistoryFile
    {
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;
        public List<ComboFile> Combos { get; init; } = new();
    }

    private sealed record ComboFile
    {
        public string Key { get; init; } = "";
        public string Car { get; init; } = "";
        public string Track { get; init; } = "";

        /// <summary>Corridas salvas ao todo (a média usa só as últimas 5).</summary>
        public int Count { get; init; }

        public List<RaceFile> Races { get; init; } = new();
    }

    private sealed record RaceFile
    {
        public DateTime Date { get; init; }
        public double PerLap { get; init; }
        public int Laps { get; init; }
        public double? LapTime { get; init; }
    }
}
