using System.IO;
using Microsoft.Extensions.Logging;
using PitWall.Connectors.IRacing;
using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Recording;
using PitWall.Settings;

namespace PitWall.App.Services;

/// <summary>
/// Dono da fonte de telemetria do app: o jogo ao vivo ou uma gravação. Overlays e telas leem
/// <see cref="Current"/>.<see cref="ITelemetryConnector.Latest"/> no próprio ritmo.
/// </summary>
public sealed class TelemetryService : ITelemetrySource, IAsyncDisposable
{
    private readonly ILoggerFactory _loggers;
    private readonly AppPaths _paths;
    private readonly ILogger _logger;
    private readonly TrackMapStore _maps;
    private readonly HashSet<string> _trackerErrors = new();
    private readonly SessionYamlFiles _sessionYaml = new();
    private string? _mapKey;

    /// <summary>Os acompanhamentos da fonte atual; trocados juntos quando a fonte muda (lidos na thread da telemetria).</summary>
    private volatile SnapshotTrackers _trackers;

    public TelemetryService(ILoggerFactory loggers, AppPaths paths)
    {
        _loggers = loggers;
        _paths = paths;
        _logger = loggers.CreateLogger<TelemetryService>();
        _maps = new TrackMapStore(paths);
        FuelHistory = new FuelHistoryStore(paths);
        _trackers = NewTrackers();
        Current = CreateLive();
        Current.SnapshotReady += OnSnapshot;
    }

    public ITelemetryConnector Current { get; private set; }

    /// <summary>Paradas, stint, pneus, status e posições ganhas de cada carro (atualizado a cada frame).</summary>
    public RaceTracker Tracker => _trackers.Race;

    public TrackingSnapshot Tracking => Tracker.Current;

    /// <summary>Consumo e tempo de cada volta do jogador.</summary>
    public PlayerLapTracker LapTracker => _trackers.Laps;

    public LapHistory PlayerLaps => LapTracker.Current;

    public double? FuelPerLapEstimate => LapTracker.LapEstimate;

    /// <summary>Temperatura da pista a cada 30 s durante a sessão.</summary>
    public TrackTempTrendTracker TempTracker => _trackers.Temp;

    public TempTrend? TrackTempTrend => TempTracker.Current;

    /// <summary>Referências e setores do Delta.</summary>
    public LapDeltaTracker DeltaTracker => _trackers.Delta;

    public DeltaReferenceTimes DeltaReferenceTimes => DeltaTracker.ReferenceTimes;

    public DeltaSectors DeltaSectors => DeltaTracker.Sectors;

    /// <summary>Traçado da pista: lido de data/track-maps ou gerado na primeira volta.</summary>
    public TrackMapTracker MapTracker => _trackers.Map;

    public TrackMap? TrackMap => MapTracker.Current;

    public SectorTimesTracker SectorTracker => _trackers.Sectors;

    public SectorTimes SectorTimes => SectorTracker.Current;

    /// <summary>Consumo salvo por carro e pista (data/fuel-history.json).</summary>
    public FuelHistoryStore FuelHistory { get; }

    /// <summary>Uma corrida ao vivo terminou com voltas válidas suficientes (thread da telemetria).</summary>
    public event Action<FinishedRace>? RaceFinished;

    public bool IsReplay => Current is ReplayConnector;

    public SnapshotRecorder? Recorder { get; private set; }

    /// <summary>Disparado na thread da interface quando a fonte muda.</summary>
    public event EventHandler? SourceChanged;

    public void Start() => Current.Start();

    public async Task UseLiveAsync()
    {
        if (!IsReplay)
            return;
        await SwitchToAsync(CreateLive());
    }

    public async Task UseReplayAsync(string path)
    {
        var replay = new ReplayConnector(path, _loggers.CreateLogger<ReplayConnector>());
        await SwitchToAsync(replay);
    }

    /// <summary>Começa a gravar o que a fonte atual publica (Documents\PitWallHUD\recordings).</summary>
    public SnapshotRecorder StartRecording()
    {
        if (Recorder is not null)
            return Recorder;
        _sessionYaml.Reset(); // a gravação nova guarda o YAML da sessão já no primeiro frame
        var name = SnapshotRecorder.SuggestFileName(DateTime.Now, Current.Latest?.Session.TrackName);
        Recorder = SnapshotRecorder.Start(Current, Path.Combine(_paths.Recordings, name), targetHz: 20,
            appVersion: typeof(TelemetryService).Assembly.GetName().Version?.ToString() ?? "",
            logger: _loggers.CreateLogger<SnapshotRecorder>());
        return Recorder;
    }

    // ConfigureAwait(false): ao sair, o App espera este fim de forma síncrona na thread da interface; voltar para ela
    // travaria tudo (a gravação fechava, mas o conector nunca era desligado e o processo ficava pendurado).
    public async Task StopRecordingAsync()
    {
        var recorder = Recorder;
        Recorder = null;
        if (recorder is not null)
            await recorder.DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await StopRecordingAsync().ConfigureAwait(false);
        Current.Dispose();
    }

    // Thread da telemetria: o acompanhamento precisa ver todos os frames (OFF > 0,5 s, entradas no pit).
    private void OnSnapshot(object? sender, RaceSnapshot snapshot)
    {
        if (!ReferenceEquals(sender, Current))
            return;
        // Um erro num acompanhamento não para os outros; a conta de alocação deles está no SnapshotAllocationTests.
        var trackers = _trackers;
        try
        {
            // Gravações (--replay) não entram no consumo salvo: a corrida já foi contada quando aconteceu.
            if (trackers.Update(snapshot) is { } race && !IsReplay)
                RaceFinished?.Invoke(race);
        }
        catch (Exception ex) { TrackerFailed(nameof(RaceFinished), ex); }
        if (Recorder is { } recorder && Current is IRacingConnector { SessionInfoYaml: { } yaml }
            && _sessionYaml.PathFor(recorder.Path, snapshot.Session) is { } yamlPath)
            SaveSessionYaml(yamlPath, yaml);
        if (trackers.Map.Key != _mapKey)
        {
            _mapKey = trackers.Map.Key;
            LoadMap(trackers.Map, _mapKey, snapshot.Session);
        }
    }

    private SnapshotTrackers NewTrackers()
    {
        var trackers = new SnapshotTrackers(TrackerFailed);
        trackers.Map.MapReady += SaveMap;
        return trackers;
    }

    /// <summary>Registra uma vez por acompanhamento e tipo de erro (é chamado a 60 Hz).</summary>
    private void TrackerFailed(string tracker, Exception ex)
    {
        lock (_trackerErrors)
        {
            if (!_trackerErrors.Add(tracker + "|" + ex.GetType().FullName))
                return;
        }
        _logger.LogError(ex, "Erro no acompanhamento {Tracker}; os outros seguem", tracker);
    }

    /// <summary>
    /// Traçado da pista, fora da thread da telemetria: o gravado (prioridade: mostra a pista como está no jogo) ou,
    /// sem ele, o mapa oficial embutido. Um gravado antigo, ainda com o norte para cima, é encaixado uma vez na
    /// orientação do oficial e salvo assim.
    /// </summary>
    private void LoadMap(TrackMapTracker tracker, string? key, SessionInfo session)
    {
        if (key is null)
            return;
        Task.Run(() =>
        {
            try
            {
                var official = OfficialTrackMaps.For(session.TrackId, key, session.TrackLengthKm);
                var saved = _maps.Load(key);
                if (saved is { Official: false, Aligned: false } && official is not null)
                {
                    if (TrackMapAlign.ToOfficial(saved, official, out var fit) is { } aligned)
                    {
                        saved = aligned;
                        _maps.Save(aligned);
                        _logger.LogInformation("Traçado encaixado na orientação do mapa oficial: {Track} (erro {Error:P1}, {Fit})",
                            key, fit.Error, Describe(fit));
                    }
                    else
                    {
                        // Gravado que não encaixa no oficial: fica o oficial, que é o desenho do jogo (nunca gira).
                        _logger.LogWarning("Traçado gravado de {Track} não encaixa no oficial (erro {Error:P1}, limite {Max:P0}); fica o oficial",
                            key, fit.Error, TrackMapAlign.MaxError);
                        saved = null;
                    }
                }
                if ((saved ?? official) is { } map)
                {
                    tracker.Load(map, official);
                    _logger.LogInformation("Traçado carregado: {Track} ({Source})", key,
                        map.Official ? "oficial" : "gravado na pista");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Não deu para ler o traçado de {Track}", key);
            }
        });
    }

    /// <summary>Linha de chegada e sentido do oficial em relação ao gravado, para o log.</summary>
    private static string Describe(TrackMapAlign.Alignment fit) =>
        $"linha de chegada deslocada {fit.Shift} pontos, sentido {(fit.Reversed ? "contrário" : "igual")}";

    private void SaveMap(TrackMap map)
    {
        var fit = MapTracker.LastAlignment;
        Task.Run(() =>
        {
            try
            {
                _maps.Save(map);
                var pit = map.PitLane.Count > 0 ? "com pit lane" : "sem pit lane";
                if (map.Aligned && fit is { } f)
                    _logger.LogInformation("Traçado salvo: {Track} ({Pit}; encaixado no oficial, erro {Error:P1}, {Fit})",
                        map.Key, pit, f.Error, Describe(f));
                else if (fit is { } failed)
                    _logger.LogWarning("Traçado salvo: {Track} ({Pit}); não encaixou no oficial (erro {Error:P1}, limite {Max:P0}, {Fit}): o oficial continua na tela",
                        map.Key, pit, failed.Error, TrackMapAlign.MaxError, Describe(failed));
                else
                    _logger.LogInformation("Traçado salvo: {Track} ({Pit})", map.Key, pit);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Não deu para salvar o traçado de {Track}", map.Key);
            }
        });
    }

    /// <summary>
    /// O YAML da sessão ao lado da gravação (<see cref="SessionYamlFiles"/>): para conferir campos que só o jogo de
    /// verdade manda, como o país dos pilotos. Em cada sessão, é o YAML inteiro que deu o último <see cref="SessionInfo"/>
    /// (gravado de novo quando muda o que o app usa: pilotos, sessões, pista), não o do último reenvio do jogo: os
    /// resultados finais da sessão não vêm nele. Fica só no PC, como a gravação.
    /// </summary>
    private void SaveSessionYaml(string path, string yaml)
    {
        Task.Run(() =>
        {
            try
            {
                File.WriteAllText(path, yaml);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Não deu para salvar o SessionInfo da gravação");
            }
        });
    }

    private ITelemetryConnector CreateLive() =>
        new IRacingConnector(_loggers.CreateLogger<IRacingConnector>());

    private async Task SwitchToAsync(ITelemetryConnector next)
    {
        await StopRecordingAsync();
        var previous = Current;
        previous.SnapshotReady -= OnSnapshot;
        previous.Dispose();
        _trackers.Map.MapReady -= SaveMap;
        _trackers = NewTrackers();
        _mapKey = null;
        Current = next;
        next.SnapshotReady += OnSnapshot;
        next.Start();
        _logger.LogInformation("Fonte de telemetria: {Game} ({Id})", next.GameName, next.GameId);
        SourceChanged?.Invoke(this, EventArgs.Empty);
    }
}
