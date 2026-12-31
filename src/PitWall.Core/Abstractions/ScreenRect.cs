namespace PitWall.Core.Abstractions;

/// <summary>
/// Retângulo na área de trabalho do Windows, em pixels físicos (o app declara PerMonitorV2). Usado para dizer onde está
/// a janela do jogo (<see cref="ITelemetryConnector.FindGameWindow"/>) sem o resto do app saber qual é o jogo.
/// </summary>
public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}
