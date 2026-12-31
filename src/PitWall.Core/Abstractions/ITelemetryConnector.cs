using PitWall.Core.Model;

namespace PitWall.Core.Abstractions;

public enum ConnectionState
{
    Stopped,
    /// <summary>Jogo fechado ou sem dados novos há mais de 2 s (docs/11 §Desconexão).</summary>
    WaitingForGame,
    Connected,
}

/// <summary>
/// Fonte de <see cref="RaceSnapshot"/>: um jogo ao vivo ou uma gravação. Cada jogo tem o seu conector;
/// o resto do app só conhece esta interface.
/// </summary>
public interface ITelemetryConnector : IDisposable
{
    /// <summary>Identificador estável, ex.: "iracing", "replay".</summary>
    string GameId { get; }

    /// <summary>Nome para a barra de status, ex.: "iRacing".</summary>
    string GameName { get; }

    ConnectorCapabilities Capabilities { get; }

    ConnectionState State { get; }

    /// <summary>Último snapshot publicado (nulo antes do primeiro). Seguro para ler de qualquer thread.</summary>
    RaceSnapshot? Latest { get; }

    /// <summary>Snapshots por segundo medidos no último segundo.</summary>
    double UpdateRateHz { get; }

    /// <summary>Disparado na thread do conector a cada snapshot novo. Assinantes devem ser rápidos.</summary>
    event EventHandler<RaceSnapshot>? SnapshotReady;

    /// <summary>Disparado na thread do conector quando <see cref="State"/> muda.</summary>
    event EventHandler<ConnectionState>? StateChanged;

    void Start();

    void Stop();

    /// <summary>
    /// Onde está a janela do jogo agora (pixels físicos), para a "Tela dos overlays" (docs/11 §Monitores, L.20); nulo
    /// se o jogo não está aberto, está minimizado ou o conector não tem janela (gravação, prévia). Procura a janela no
    /// Windows: chamar ao conectar e quando a pessoa pede, nunca a cada quadro.
    /// </summary>
    ScreenRect? FindGameWindow() => null;
}
