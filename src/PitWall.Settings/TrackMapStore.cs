using PitWall.Core.Tracking;

namespace PitWall.Settings;

/// <summary>Traçados salvos em data/track-maps/&lt;pista&gt;.json (docs/04 §8): um por pista e configuração.</summary>
public sealed class TrackMapStore(AppPaths paths)
{
    private const int CurrentSchemaVersion = 1;

    public string Folder => Path.Combine(paths.Data, "track-maps");

    public string PathFor(string key) => Path.Combine(Folder, key + ".json");

    /// <summary>Traçado salvo desta pista; nulo se não existir ou estiver inválido.</summary>
    public TrackMap? Load(string key)
    {
        var file = JsonStore.Load<TrackMapFile?>(PathFor(key), () => null);
        if (file is null || file.Line.Count != TrackMap.Points || file.Line.Any(p => p.Length != 2)
            || file.Pit.Any(p => p.Length != 3) || (file.UnitsPerMeter <= 0 && !file.Official))
            return null;
        return new TrackMap(key,
            file.Line.Select(p => new MapPoint(p[0], p[1])).ToArray(),
            file.Pit.Select(p => new PitPoint(p[0], p[1], p[2])).ToArray(),
            file.UnitsPerMeter, file.Official, file.Aligned);
    }

    public void Save(TrackMap map) => JsonStore.SaveAtomic(PathFor(map.Key), new TrackMapFile
    {
        Key = map.Key,
        UnitsPerMeter = map.UnitsPerMeter,
        Official = map.Official,
        Aligned = map.Aligned,
        Line = map.Line.Select(p => new[] { Math.Round(p.X, 5), Math.Round(p.Y, 5) }).ToList(),
        Pit = map.PitLane.Select(p => new[] { Math.Round(p.X, 5), Math.Round(p.Y, 5), Math.Round(p.Pct, 5) }).ToList(),
    });

    private sealed record TrackMapFile
    {
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;
        public string Key { get; init; } = "";
        public double UnitsPerMeter { get; init; }

        /// <summary>O traçado é o oficial (com o pit lane gravado por cima): ainda espera a primeira volta limpa.</summary>
        public bool Official { get; init; }

        /// <summary>Gravado na pista e já encaixado na orientação do oficial.</summary>
        public bool Aligned { get; init; }

        /// <summary>[x, y] a cada 0,5% da volta, começando na linha de chegada.</summary>
        public List<double[]> Line { get; init; } = new();

        /// <summary>[x, y, LapDistPct] ao longo do pit lane.</summary>
        public List<double[]> Pit { get; init; } = new();
    }
}
