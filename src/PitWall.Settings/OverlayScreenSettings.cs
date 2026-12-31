namespace PitWall.Settings;

/// <summary>Onde os overlays nascem: na tela do jogo ou numa tela escolhida (L.20, docs/11 §Monitores).</summary>
public enum OverlayScreenMode
{
    /// <summary>Na tela em que o jogo está; com o jogo fechado, na principal. O padrão.</summary>
    Game,

    /// <summary>Na tela de <see cref="OverlayScreenSettings.Monitor"/> (a principal, se ela não estiver conectada).</summary>
    Monitor,
}

/// <summary>
/// Um monitor guardado: nome, retângulo e identificador estável, como na posição de um overlay
/// (<see cref="OverlayPlacement"/>), para achá-lo de novo quando o Windows renumera as telas.
/// </summary>
/// <param name="Id">Caminho do dispositivo; nulo quando o Windows não informa.</param>
public sealed record MonitorRef(string Device, int X, int Y, int Width, int Height, string? Id = null);

/// <summary>
/// Configurações › Tela dos overlays e o passo "Por onde começar?" da introdução (L.20, decisões do Guilherme de
/// 2026-11-16). É do PC, não do perfil: fica no settings.json, não vem junto ao importar um backup de outro PC e
/// continua depois do "Restaurar padrões". Decide onde nasce um perfil novo, para onde vão o "Restaurar padrões" e os
/// pacotes da introdução e em qual tela é medida a escala inicial (docs/05 §5.23).
/// </summary>
public sealed record OverlayScreenSettings
{
    public OverlayScreenMode Mode { get; init; } = OverlayScreenMode.Game;

    /// <summary>A tela escolhida, no modo <see cref="OverlayScreenMode.Monitor"/>.</summary>
    public MonitorRef? Monitor { get; init; }

    /// <summary>
    /// A pergunta "O jogo está na Tela N. Trazer os overlays para lá?" não aparece mais: a pessoa já respondeu (sim ou
    /// não), usou o "Trazer todos para esta tela" ou mexeu nas posições no modo edição. A pergunta só vale uma vez.
    /// </summary>
    public bool GamePromptDone { get; init; }
}
