namespace PitWall.Settings;

public enum MapFilter { All, MyClass, Near }

public enum MapDotSize { Small, Medium, Large }

public enum MapSize { Small, Medium, Large }

/// <summary>Visão do Mapa (docs/04 §8): só o trecho à frente, girando com o carro, ou o traçado todo.</summary>
public enum MapView { NextTurns, WholeTrack }

/// <summary>Forma do Mapa em próximas curvas (docs/04 §8): redonda (círculo) ou retangular (3:2).</summary>
public enum MapShape { Round, Rectangle }

/// <summary>Itens do Mapa da pista (docs/04 §8). Padrões do mockup TrackMap.dc.html.</summary>
public sealed record MapItems
{
    public bool HighlightMe { get; init; } = true;
    public bool ClassColors { get; init; } = true;
    public bool Numbers { get; init; }
    public bool PitLane { get; init; } = true;
    public bool FinishLine { get; init; } = true;
    public bool Sectors { get; init; }
}

/// <summary>Configuração do Mapa da pista, guardada no perfil.</summary>
public sealed record TrackMapSettings
{
    /// <summary>Alcance à frente padrão, em metros.</summary>
    public const int DefaultAheadMeters = 400;

    /// <summary>As escolhas de alcance à frente (docs/04 §8).</summary>
    public static readonly IReadOnlyList<int> AheadChoices = [200, 400, 800];

    /// <summary>
    /// Próximas curvas é o padrão, também para os perfis salvos antes desta opção (o campo ausente fica com o padrão).
    /// </summary>
    public MapView View { get; init; } = MapView.NextTurns;

    /// <summary>Metros de pista à frente em próximas curvas: 200, 400 ou 800.</summary>
    public int AheadMeters { get; init; } = DefaultAheadMeters;

    /// <summary>Um valor fora das escolhas (arquivo editado à mão) vale como o padrão.</summary>
    public int AheadOrDefault => AheadMeters is 200 or 400 or 800 ? AheadMeters : DefaultAheadMeters;

    /// <summary>Forma em próximas curvas (a pista inteira é sempre retangular). Redonda no padrão.</summary>
    public MapShape Shape { get; init; } = MapShape.Round;

    /// <summary>
    /// Em próximas curvas, o lado esquerdo e/ou direito da borda acende com carro ao lado, com a informação e as cores
    /// do Radar. Ligado no padrão.
    /// </summary>
    public bool SideBorder { get; init; } = true;

    public MapItems Items { get; init; } = new();
    public MapFilter Filter { get; init; } = MapFilter.All;
    public MapDotSize Dots { get; init; } = MapDotSize.Medium;
    public MapSize Size { get; init; } = MapSize.Medium;

    /// <summary>Rotação do desenho: 0, 90, 180 ou 270 graus. Vale para as pistas sem rotação própria.</summary>
    public int Rotation { get; init; }

    /// <summary>
    /// Rotação de cada pista (chave do traçado → graus): o app desenha com o norte para cima, e o mapa do jogo gira cada
    /// pista do jeito dele (Oulton Park Fosters fica igual com 270°, conferido em 2026-10-09).
    /// </summary>
    public Dictionary<string, int> RotationByTrack { get; init; } = new();

    public int RotationFor(string? trackKey) =>
        trackKey is not null && RotationByTrack.TryGetValue(trackKey, out var rotation) ? rotation : Rotation;

    /// <summary>Com uma pista, guarda só para ela; sem pista, muda a rotação geral.</summary>
    public TrackMapSettings WithRotation(string? trackKey, int rotation) => trackKey is null
        ? this with { Rotation = rotation }
        : this with { RotationByTrack = new Dictionary<string, int>(RotationByTrack) { [trackKey] = rotation } };

    /// <summary>Sem fundo: só o traçado e os carros por cima do jogo (o traçado tem contorno escuro próprio).</summary>
    public bool Background { get; init; } = true;
}
