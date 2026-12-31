using System.IO;
using Microsoft.Extensions.Logging;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;
using PitWall.Settings;
using PitWall.Settings.Backups;

namespace PitWall.App.Services;

/// <summary>Como terminou o "Trazer todos para esta tela".</summary>
public enum BringAllResult
{
    Moved,

    /// <summary>O backup de antes não deu certo: os overlays ficaram onde estavam.</summary>
    BackupFailed,
}

/// <summary>
/// A "Tela dos overlays" (L.20, decisões do Guilherme de 2026-11-16): qual é a tela agora (a escolhida ou a do jogo), o
/// "Trazer todos para esta tela" com backup antes e a pergunta, uma vez, quando o jogo abre numa tela diferente da dos
/// overlays. A janela do jogo vem do conector (<see cref="ITelemetryConnector.FindGameWindow"/>, regra 2) e só é
/// procurada ao conectar (até <see cref="FindAttempts"/> tentativas, a cada 2 s) e quando alguém pede, nunca a cada
/// quadro (regra 6).
/// </summary>
public sealed class OverlayScreenService
{
    /// <summary>
    /// De quanto em quanto tempo o app confere se o jogo conectou: o timer de 500 ms da janela principal, que já lê o
    /// estado do jogo para a barra de status (só lê o estado; não procura janela).
    /// </summary>
    public const double PollSeconds = 0.5;

    /// <summary>Tentativas de achar a janela do jogo depois de conectar (a janela pode aparecer depois da memória).</summary>
    public const int FindAttempts = 5;

    /// <summary>Uma tentativa a cada tantas conferências (4 × 500 ms = 2 s); a primeira, logo ao conectar.</summary>
    public const int PollsPerAttempt = 4;

    private readonly SettingsService _settings;
    private readonly Func<ITelemetryConnector?> _connector;
    private readonly Func<IReadOnlyList<MonitorInfo>> _monitors;
    private readonly ILogger _logger;
    private bool _wasLive;
    private int _attemptsLeft;
    private int _pollsToNextAttempt;

    /// <param name="connector">O conector atual (nulo antes de a telemetria existir).</param>
    /// <param name="monitors">As telas conectadas (nos testes, uma lista fixa).</param>
    public OverlayScreenService(SettingsService settings, Func<ITelemetryConnector?> connector, ILogger logger,
        Func<IReadOnlyList<MonitorInfo>>? monitors = null)
    {
        _settings = settings;
        _connector = connector;
        _logger = logger;
        _monitors = monitors ?? Monitors.All;
    }

    /// <summary>Grava o backup de antes (<see cref="BackupService.Snapshot"/>, tipo e nota); nulo = sem backup.</summary>
    public Func<BackupKind, string?, string>? Backup { get; set; }

    /// <summary>
    /// Sai do modo edição gravando as posições no perfil (<see cref="OverlayManager.SetEditMode"/> com false): vem antes
    /// do backup do "Trazer todos", para o backup ter o que a pessoa acabou de arrumar.
    /// </summary>
    public Action? ExitEditMode { get; set; }

    /// <summary>Leva os overlays para a tela (<see cref="OverlayManager.MoveAllTo"/>).</summary>
    public Action<MonitorInfo>? MoveAll { get; set; }

    /// <summary>A tela com mais overlays agora (<see cref="OverlayManager.OverlaysMonitor"/>).</summary>
    public Func<MonitorInfo?>? OverlaysMonitor { get; set; }

    /// <summary>O jogo abriu numa tela diferente da dos overlays: a faixa da janela principal pergunta (o número da tela).</summary>
    public event Action<int>? PromptRequested;

    /// <summary>A escolha da tela mudou (os overlays sem posição salva vão para a tela nova).</summary>
    public event EventHandler? ChoiceChanged;

    /// <summary>A tela em que o jogo ficou da última pergunta (o "Trazer" da faixa vai para ela).</summary>
    public MonitorInfo? PromptMonitor { get; private set; }

    public OverlayScreenSettings Choice => _settings.Settings.OverlayScreen;

    /// <summary>As telas na ordem dos números (a principal é a Tela 1, <see cref="ScreenList.Ordered"/>).</summary>
    public IReadOnlyList<MonitorInfo> Screens() => ScreenList.Ordered(_monitors());

    /// <summary>A janela do jogo agora; nula com o jogo fechado ou se a consulta falhar.</summary>
    public ScreenRect? GameWindow()
    {
        try
        {
            return _connector()?.FindGameWindow();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Não deu para procurar a janela do jogo");
            return null;
        }
    }

    /// <summary>A tela do jogo agora; nula com o jogo fechado.</summary>
    public MonitorInfo? GameMonitor(IReadOnlyList<MonitorInfo> monitors) =>
        GameWindow() is { } window ? PlacementMath.MonitorOfWindow(window, monitors) : null;

    /// <summary>A tela dos overlays agora (<see cref="PlacementMath.TargetMonitor"/>); só procura o jogo em "Na tela do jogo".</summary>
    public MonitorInfo Target(IReadOnlyList<MonitorInfo> monitors)
    {
        var choice = Choice;
        return PlacementMath.TargetMonitor(choice, monitors, choice.Mode == OverlayScreenMode.Game ? GameWindow() : null);
    }

    public MonitorInfo Target() => Target(_monitors());

    /// <summary>Escolhe "Na tela do jogo" (<paramref name="monitor"/> nulo) ou uma tela. A pergunta continua como estava.</summary>
    public void Choose(MonitorInfo? monitor)
    {
        var choice = monitor is null
            ? Choice with { Mode = OverlayScreenMode.Game, Monitor = null }
            : Choice with { Mode = OverlayScreenMode.Monitor, Monitor = PlacementMath.RefOf(monitor) };
        if (choice == Choice)
            return;
        _settings.Update(s => s with { OverlayScreen = choice });
        _logger.LogInformation("Tela dos overlays: {Choice}", monitor is null ? "na tela do jogo"
            : $"{monitor.Device} {monitor.Bounds.Width}x{monitor.Bounds.Height}");
        ChoiceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// "Trazer todos para esta tela" (e o "Trazer" da pergunta): sai do modo edição (as posições arrumadas vão para o
    /// perfil), grava um backup dos perfis, como o "Restaurar padrões" e o pacote (também na versão gratuita), e só então
    /// leva os overlays. Sem backup, nada muda de tela. Depois disso a pergunta não aparece mais.
    /// </summary>
    public BringAllResult BringAllTo(MonitorInfo target)
    {
        var number = ScreenList.NumberOf(target, Screens());
        ExitEditMode?.Invoke();
        try
        {
            if (Backup?.Invoke(BackupKind.BeforeScreen, number.ToString(System.Globalization.CultureInfo.InvariantCulture)) is { } path)
                _logger.LogInformation("Trazer todos para a Tela {Number}: backup em {Backup}", number, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Não deu para gravar o backup antes de trazer os overlays; eles ficam onde estão");
            return BringAllResult.BackupFailed;
        }
        MoveAll?.Invoke(target);
        MarkPromptDone();
        return BringAllResult.Moved;
    }

    /// <summary>A resposta da faixa: sim traz os overlays para a tela do jogo; não só guarda que já perguntou.</summary>
    public BringAllResult? AnswerPrompt(bool bring)
    {
        if (bring && PromptMonitor is { } target)
        {
            // Sem backup a faixa fica, e o "Trazer" pode ser tentado de novo.
            var result = BringAllTo(target);
            if (result == BringAllResult.Moved)
                PromptMonitor = null;
            return result;
        }
        PromptMonitor = null;
        MarkPromptDone();
        return null;
    }

    /// <summary>A pergunta não aparece mais (respondida, "Trazer todos" ou posições mexidas no modo edição).</summary>
    public void MarkPromptDone()
    {
        if (Choice.GamePromptDone)
            return;
        _settings.Update(s => s with { OverlayScreen = s.OverlayScreen with { GamePromptDone = true } });
    }

    /// <summary>
    /// Chamado a cada <see cref="PollSeconds"/> s com o estado do jogo ao vivo (sem gravação): ao conectar, procura a
    /// janela do jogo logo e depois a cada <see cref="PollsPerAttempt"/> chamadas, até <see cref="FindAttempts"/> vezes,
    /// e, se a pergunta vale (<see cref="PlacementMath.ShouldAskToMove"/>), pede a faixa.
    /// </summary>
    public void Poll(bool liveGame)
    {
        if (liveGame && !_wasLive)
        {
            _attemptsLeft = FindAttempts;
            _pollsToNextAttempt = 0;
        }
        else if (!liveGame)
        {
            _attemptsLeft = 0;
        }
        _wasLive = liveGame;
        if (_attemptsLeft <= 0 || _pollsToNextAttempt-- > 0)
            return;
        _pollsToNextAttempt = PollsPerAttempt - 1;
        _attemptsLeft--;
        if (Choice is { Mode: not OverlayScreenMode.Game } or { GamePromptDone: true })
        {
            _attemptsLeft = 0;
            return;
        }
        var monitors = _monitors();
        if (GameMonitor(monitors) is not { } game)
            return;
        _attemptsLeft = 0;
        var overlays = OverlaysMonitor?.Invoke();
        _logger.LogInformation("Jogo na tela {Game}; overlays em {Overlays}", game.Device, overlays?.Device ?? "nenhuma");
        if (!PlacementMath.ShouldAskToMove(Choice, game, overlays))
            return;
        PromptMonitor = game;
        PromptRequested?.Invoke(ScreenList.NumberOf(game, ScreenList.Ordered(monitors)));
    }
}
