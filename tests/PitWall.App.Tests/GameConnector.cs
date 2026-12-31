using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.App.Tests;

/// <summary>
/// Um conector só com a janela do jogo (a do teste); conta as consultas. Usado pela "Tela dos overlays" (L.20) e pelas
/// Configurações e a introdução (L.23); nada abre na tela.
/// </summary>
internal sealed class GameConnector : ITelemetryConnector
{
    public ScreenRect? Window { get; set; }
    public int Lookups { get; private set; }

    public ScreenRect? FindGameWindow()
    {
        Lookups++;
        return Window;
    }

    public string GameId => "test";
    public string GameName => "Test";
    public ConnectorCapabilities Capabilities => default;
    public ConnectionState State => ConnectionState.Connected;
    public RaceSnapshot? Latest => null;
    public double UpdateRateHz => 0;
#pragma warning disable CS0067 // não usados neste teste
    public event EventHandler<RaceSnapshot>? SnapshotReady;
    public event EventHandler<ConnectionState>? StateChanged;
#pragma warning restore CS0067
    public void Start() { }
    public void Stop() { }
    public void Dispose() { }
}
