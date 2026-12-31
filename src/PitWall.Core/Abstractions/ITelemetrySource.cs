using PitWall.Core.Tracking;

namespace PitWall.Core.Abstractions;

/// <summary>O que overlays e telas leem: a fonte atual (jogo ou gravação) e o acompanhamento dos carros.</summary>
public interface ITelemetrySource
{
    ITelemetryConnector Current { get; }

    TrackingSnapshot Tracking { get; }

    /// <summary>Voltas do jogador com consumo (docs/05 §5.1.1).</summary>
    LapHistory PlayerLaps { get; }

    /// <summary>Quanto a pista esquentou ou esfriou (docs/05 §5.13); nula no começo da sessão.</summary>
    TempTrend? TrackTempTrend { get; }

    /// <summary>
    /// Consumo por volta estimado pela volta atual (docs/05 §5.1.1): o medido até agora estendido para a volta inteira,
    /// a partir de 25 % dela; antes disso, a última estimativa. Nulo sem nenhuma.
    /// </summary>
    double? FuelPerLapEstimate { get; }

    /// <summary>Tempo da volta que o jogo usa em cada referência do Delta (docs/05 §5.12).</summary>
    DeltaReferenceTimes DeltaReferenceTimes { get; }

    /// <summary>Diferença por setor da sua volta para cada referência do Delta (docs/05 §5.12).</summary>
    DeltaSectors DeltaSectors { get; }

    /// <summary>Traçado da pista atual (docs/05 §5.15); nulo até a primeira volta numa pista nova.</summary>
    TrackMap? TrackMap { get; }

    /// <summary>Tempos por setor da sessão para o overlay Setores (docs/05 §5.20).</summary>
    SectorTimes SectorTimes { get; }
}
