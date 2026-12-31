using System.IO.Compression;
using System.Text.Json;
using PitWall.Core.Tracking;

namespace PitWall.Settings;

/// <summary>
/// Mapas oficiais das pistas, embutidos no app (Resources/official-track-maps.json.gz, gerado por tools/track-maps a
/// partir dos desenhos do iRacing): o Mapa da pista aparece antes da primeira volta. Pelo ID da pista que o jogo
/// informa; sem ID, pelo nome. O traçado gravado na pista tem prioridade quando existe.
/// </summary>
/// <remarks>
/// O arquivo é lido em fluxo a cada pista nova, e só o traçado pedido fica guardado (o último). Antes os ~215 traçados
/// ficavam no heap para sempre, um <c>double[2]</c> por ponto: ~2,1 MB, mesmo com o Mapa desligado (L.8,
/// docs/diario/2026-11-14-l8-memoria.md). A procura roda fora da thread da telemetria (TelemetryService.LoadMap).
/// </remarks>
public static class OfficialTrackMaps
{
    private const string ResourceName = "official-track-maps.json.gz";

    private static readonly object Lock = new();
    private static int? _count;
    private static Found? _last;

    /// <summary>Último traçado procurado (achado ou não): o único guardado.</summary>
    private sealed record Found(int? TrackId, string Key, MapPoint[]? Line);

    /// <summary>Quantos mapas o app traz (lê o arquivo inteiro na primeira vez e guarda só o número).</summary>
    public static int Count
    {
        get
        {
            lock (Lock)
                return _count ??= Scan(null, null, out _);
        }
    }

    /// <summary>Quantos traçados estão guardados: 0 ou 1 (o da última pista procurada).</summary>
    internal static int CachedLines
    {
        get
        {
            lock (Lock)
                return _last?.Line is null ? 0 : 1;
        }
    }

    /// <param name="key">Chave do traçado da pista aberta (o mapa volta com ela, para casar com o gravado).</param>
    /// <param name="trackLengthKm">Comprimento oficial, para a escala (0 = desconhecido).</param>
    public static TrackMap? For(int? trackId, string key, double trackLengthKm = 0)
    {
        MapPoint[]? line;
        lock (Lock)
        {
            if (_last is { } last && last.TrackId == trackId && last.Key == key)
            {
                line = last.Line;
            }
            else
            {
                Scan(trackId, key, out line);
                _last = new Found(trackId, key, line);
            }
        }
        if (line is null)
            return null;
        // Cópia: quem recebe o mapa pode guardá-lo e o cache segue igual.
        var points = (MapPoint[])line.Clone();
        return new TrackMap(key, points, [], UnitsPerMeter(points, trackLengthKm), Official: true);
    }

    /// <summary>Unidades do desenho por metro (comprimento do traçado ÷ comprimento da pista).</summary>
    private static double UnitsPerMeter(MapPoint[] line, double trackLengthKm)
    {
        if (trackLengthKm <= 0)
            return 0;
        var length = 0.0;
        for (var i = 0; i < line.Length; i++)
        {
            var a = line[i];
            var b = line[(i + 1) % line.Length];
            length += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        }
        return length / (trackLengthKm * 1000);
    }

    private enum Property { Other, Id, Key, Line }

    /// <summary>
    /// Percorre o arquivo (<c>{"maps":[{"id":8,"key":"...","line":[[x,y],...]},...]}</c>) sem montar os traçados:
    /// devolve quantos mapas válidos há (200 pontos de 2 números) e, em <paramref name="line"/>, o da pista pedida.
    /// Pelo ID primeiro; sem ele, o primeiro com a mesma chave (como antes: ID e chave dos mapas válidos).
    /// </summary>
    private static int Scan(int? trackId, string? key, out MapPoint[]? line)
    {
        line = null;
        using var stream = typeof(OfficialTrackMaps).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
            return 0;
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);

        var buffer = new byte[16 * 1024];
        var filled = 0;
        var final = false;
        var state = new JsonReaderState();

        var points = new MapPoint[TrackMap.Points];
        MapPoint[]? byId = null, byKey = null;
        var count = 0;
        var inMaps = false;
        var property = Property.Other;
        int? id = null;
        var keyMatches = false;
        var lineSeen = false;
        var valid = true;
        var pointCount = 0;
        var coordinate = 0;
        double x = 0;

        while (true)
        {
            while (!final && filled < buffer.Length)
            {
                var read = gzip.Read(buffer, filled, buffer.Length - filled);
                if (read == 0)
                    final = true;
                else
                    filled += read;
            }

            var reader = new Utf8JsonReader(buffer.AsSpan(0, filled), final, state);
            while (reader.Read())
            {
                var depth = reader.CurrentDepth;
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName when depth == 1:
                        inMaps = reader.ValueTextEquals("maps"u8);
                        break;
                    case JsonTokenType.EndArray when depth == 1:
                        inMaps = false;
                        break;
                    case JsonTokenType.StartObject when inMaps && depth == 2:
                        id = null;
                        keyMatches = false;
                        lineSeen = false;
                        valid = true;
                        pointCount = 0;
                        property = Property.Other;
                        break;
                    case JsonTokenType.PropertyName when inMaps && depth == 3:
                        property = reader.ValueTextEquals("id"u8) ? Property.Id
                            : reader.ValueTextEquals("key"u8) ? Property.Key
                            : reader.ValueTextEquals("line"u8) ? Property.Line
                            : Property.Other;
                        break;
                    case JsonTokenType.Number when inMaps && depth == 3 && property == Property.Id:
                        id = reader.TryGetInt32(out var value) ? value : null;
                        break;
                    case JsonTokenType.String when inMaps && depth == 3 && property == Property.Key:
                        keyMatches = key is not null && reader.ValueTextEquals(key);
                        break;
                    case JsonTokenType.StartArray when inMaps && depth == 3 && property == Property.Line:
                        lineSeen = true;
                        break;
                    case JsonTokenType.StartArray when inMaps && depth == 4 && property == Property.Line:
                        coordinate = 0;
                        break;
                    case JsonTokenType.Number when inMaps && depth == 5 && property == Property.Line:
                        if (coordinate == 0)
                            x = reader.GetDouble();
                        else if (coordinate == 1 && pointCount < points.Length)
                            points[pointCount] = new MapPoint(x, reader.GetDouble());
                        coordinate++;
                        break;
                    case JsonTokenType.EndArray when inMaps && depth == 4 && property == Property.Line:
                        if (coordinate != 2)
                            valid = false;
                        pointCount++;
                        break;
                    case JsonTokenType.EndObject when inMaps && depth == 2:
                        if (!valid || !lineSeen || pointCount != TrackMap.Points)
                            break;
                        count++;
                        if (trackId is { } wanted && id == wanted)
                            byId = (MapPoint[])points.Clone();
                        else if (keyMatches && byKey is null)
                            byKey = (MapPoint[])points.Clone();
                        break;
                    default:
                        // Algo fora do formato dentro do traçado (um ponto com 3 números aninhados, por exemplo).
                        if (inMaps && depth >= 4 && property == Property.Line)
                            valid = false;
                        break;
                }
            }

            if (final)
                break;
            state = reader.CurrentState;
            var consumed = (int)reader.BytesConsumed;
            if (consumed == 0 && filled == buffer.Length)
                Array.Resize(ref buffer, buffer.Length * 2); // um token maior que o buffer
            Buffer.BlockCopy(buffer, consumed, buffer, 0, filled - consumed);
            filled -= consumed;
        }

        line = byId ?? byKey;
        return count;
    }
}
