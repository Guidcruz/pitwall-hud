using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Connectors.IRacing.Session;
using PitWall.Core.Abstractions;
using PitWall.Core.Model;
using PitWall.Core.Telemetry;

namespace PitWall.Connectors.IRacing;

/// <summary>
/// Lê o SDK do iRacing numa thread própria a 60 Hz e publica <see cref="RaceSnapshot"/>.
/// Só leitura; nada é enviado ao jogo.
/// </summary>
public sealed class IRacingConnector : TelemetryConnectorBase
{
    /// <summary>Sem dados novos por mais que isso → "Aguardando o jogo…" (docs/11).</summary>
    private const double StaleAfterSec = 2.0;

    /// <summary>Sem dados por mais que isso → fecha a memória e procura o jogo de novo.</summary>
    private const double ReopenAfterSec = 10.0;

    /// <summary>Quanto esperar para voltar depois de um erro na thread.</summary>
    private static readonly TimeSpan RecoverAfter = TimeSpan.FromSeconds(1);

    /// <summary>Só as primeiras ocorrências vão para o log (o mesmo erro pode se repetir a 60 Hz).</summary>
    private const int MaxErrorsLogged = 20;

    private readonly ILogger _logger;
    private readonly Func<ISdkMemory?> _openMemory;
    private readonly SessionInfoCache _sessionInfo;
    private readonly SnapshotBuilder _builder = new();
    private Thread? _thread;
    private volatile bool _stopRequested;
    private long _sequence;

    public IRacingConnector(ILogger<IRacingConnector>? logger = null, IClock? clock = null)
        : this(logger ?? NullLogger<IRacingConnector>.Instance, clock ?? SystemClock.Instance,
            MemoryMappedSdkMemory.TryOpen)
    {
    }

    internal IRacingConnector(ILogger logger, IClock clock, Func<ISdkMemory?> openMemory)
        : base(clock)
    {
        _logger = logger;
        _openMemory = openMemory;
        _sessionInfo = new SessionInfoCache(logger);
    }

    public override string GameId => "iracing";
    public override string GameName => "iRacing";

    /// <summary>
    /// O iRacing parece instalado? A pasta Documentos\iRacing (criada pelo jogo na primeira vez que abre) ou a
    /// instalação padrão. Só olha pastas; não abre nada do jogo.
    /// </summary>
    public static GameInfo Detect()
    {
        var documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "iRacing");
        var programFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "iRacing");
        var installed = Directory.Exists(documents) || Directory.Exists(programFiles);
        return new GameInfo("iracing", "iRacing", installed);
    }

    /// <summary>
    /// O SessionInfo (YAML inteiro, como o jogo mandou) que deu a sessão atual; para diagnóstico. Os reenvios do jogo
    /// que não mudam o que o app usa não o trocam.
    /// </summary>
    public string? SessionInfoYaml => _sessionInfo.Yaml;

    public override ConnectorCapabilities Capabilities =>
        ConnectorCapabilities.IRating | ConnectorCapabilities.License | ConnectorCapabilities.TireCompound
        | ConnectorCapabilities.CountryCode
        | ConnectorCapabilities.CarFlags | ConnectorCapabilities.TrackWetness | ConnectorCapabilities.PitService
        | ConnectorCapabilities.TeamRacing;

    /// <summary>A janela do simulador (<see cref="GameWindow"/>); não depende de a leitura estar ligada.</summary>
    public override ScreenRect? FindGameWindow() => GameWindow.Find();

    public override void Start()
    {
        if (_thread is not null)
            return;
        _stopRequested = false;
        SetState(ConnectionState.WaitingForGame);
        _thread = new Thread(Run) { IsBackground = true, Name = "PitWall telemetry (iRacing)" };
        _thread.Start();
    }

    public override void Stop()
    {
        var thread = _thread;
        if (thread is null)
            return;
        _stopRequested = true;
        if (!thread.Join(TimeSpan.FromSeconds(2)))
            _logger.LogWarning("A thread de telemetria não terminou em 2 s");
        _thread = null;
        SetState(ConnectionState.Stopped);
    }

    private void Run()
    {
        _logger.LogInformation("Conector do iRacing iniciado; aguardando o jogo");
        // Os dois contadores valem pela vida da thread: zerados a cada volta, um erro repetido encheria o log.
        var failures = 0;
        var frameErrors = 0;
        while (!_stopRequested)
        {
            try
            {
                ReadUntilStopped(ref frameErrors);
            }
            catch (Exception ex)
            {
                // Um erro fora da leitura de um quadro (abrir a memória, esperar o jogo, quem ouve o estado) não para a
                // telemetria para sempre (C6 da auditoria de 23/11): registra, espera um pouco e procura o jogo de novo.
                if (failures++ < MaxErrorsLogged)
                    _logger.LogError(ex, "Erro na thread de telemetria; ela volta em {Seconds:0.#} s", RecoverAfter.TotalSeconds);
                try { SetState(ConnectionState.WaitingForGame); } catch (Exception) { /* quem ouve falhou de novo */ }
                SleepUnlessStopped(RecoverAfter);
            }
        }
        _logger.LogInformation("Conector do iRacing parado");
    }

    private void SleepUnlessStopped(TimeSpan wait)
    {
        // Relógio de verdade, não o Clock: a espera é da thread, não da corrida (e o Stop não espera mais que 2 s).
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (!_stopRequested && Environment.TickCount64 < deadline)
            Thread.Sleep(20);
    }

    /// <summary>O laço de leitura; só sai quando pedem para parar (ou por um erro, que o <see cref="Run"/> segura).</summary>
    private void ReadUntilStopped(ref int errorsLogged)
    {
        ISdkMemory? memory = null;
        SdkReader? reader = null;
        var lastDataAt = Clock.MonotonicSeconds;

        try
        {
            while (!_stopRequested)
            {
                if (memory is null)
                {
                    memory = _openMemory();
                    if (memory is null)
                    {
                        Thread.Sleep(1000);
                        continue;
                    }
                    reader = new SdkReader(memory);
                    _sessionInfo.Reset();
                    lastDataAt = Clock.MonotonicSeconds;
                    _logger.LogInformation("Memória do SDK aberta");
                }

                memory.WaitForData(100);
                try
                {
                    if (reader!.TryReadFrame())
                    {
                        lastDataAt = Clock.MonotonicSeconds;
                        var sessionNum = _builder.ReadSessionNum(reader);
                        var session = _sessionInfo.Get(reader, sessionNum);
                        var snapshot = _builder.Build(reader, session, ++_sequence, Clock.UtcNow);
                        SetState(ConnectionState.Connected);
                        Publish(snapshot);
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    // Um frame ruim não derruba a leitura; registra só as primeiras ocorrências.
                    if (errorsLogged++ < MaxErrorsLogged)
                        _logger.LogError(ex, "Erro ao ler frame de telemetria");
                }

                UpdateRate();
                var idle = Clock.MonotonicSeconds - lastDataAt;
                if (idle > StaleAfterSec || !reader!.IsConnected)
                    SetState(ConnectionState.WaitingForGame);
                if (idle > ReopenAfterSec)
                {
                    _logger.LogInformation("Sem dados há {Seconds:0} s; procurando o jogo de novo", idle);
                    memory.Dispose();
                    memory = null;
                    reader = null;
                }
            }
        }
        finally
        {
            memory?.Dispose();
        }
    }
}
