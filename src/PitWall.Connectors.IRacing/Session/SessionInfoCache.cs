using System.Text;
using Microsoft.Extensions.Logging;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing.Session;

/// <summary>
/// O <see cref="SessionInfo"/> do jogo, relido só quando o que usamos do YAML muda (docs/01 §Desempenho, docs/06).
/// <list type="bullet">
/// <item>A cada <c>SessionInfoUpdate</c> novo, o YAML é decodificado e recortado (<see cref="SessionInfoYamlFilter"/>)
/// em buffers reaproveitados. No jogo isso acontece a cada ~5 s, quase sempre só com resultados e contadores novos:
/// se o recorte é igual ao anterior, nada mais é feito e a <b>mesma instância</b> segue (o gravador e os overlays
/// comparam por referência).</item>
/// <item>Quando muda, o parse roda fora da thread de telemetria; o snapshot segue com o último pronto até o novo
/// chegar. Um parse por vez, sempre o pedido mais novo; uma troca de jogo (<see cref="Reset"/>) descarta o que estava
/// em andamento. Só o primeiro YAML depois de abrir a memória é lido na hora, para o primeiro quadro já ter a sessão.</item>
/// <item>A <see cref="SessionInfo"/> é remontada quando chega um documento novo ou muda a sessão atual
/// (<c>SessionNum</c>). Se o YAML vier inválido, mantém a última versão boa (docs/11).</item>
/// </list>
/// Tudo aqui roda na thread de telemetria, fora o parse em segundo plano (<see cref="ParseQueued"/>).
/// </summary>
internal sealed class SessionInfoCache
{
    private readonly ILogger _logger;
    private readonly Action<Action> _runInBackground;
    private readonly Func<string, SessionInfoDocument> _parse;
    private readonly Action _parseWork;
    private readonly object _gate = new();

    private readonly YamlBuffer _raw = new();
    private YamlBuffer _cropped = new();
    private YamlBuffer _lastCropped = new();
    private bool _hasLastCropped;

    private SessionInfoDocument? _document;
    private int _seenUpdate = -1;
    private int _documentVersion = -1;
    private int _builtVersion = -1;
    private int _builtSessionNum = -1;
    private (long SubSession, int SessionNum, string Track) _logged;

    // Entre a thread de telemetria e a do parse: o pedido em espera (o mais novo), se há um parse rodando, o
    // resultado pronto e a "época" (muda no Reset; resultado de outra época é descartado).
    private ParseJob? _pendingJob;
    private bool _parsing;
    private ParseResult? _ready;
    private int _epoch;

    /// <param name="runInBackground">Onde o parse roda; nos testes, na hora ou quando o teste mandar.</param>
    /// <param name="parse">O parse do recorte; nos testes, para segurá-lo no meio.</param>
    public SessionInfoCache(ILogger logger, Action<Action>? runInBackground = null,
        Func<string, SessionInfoDocument>? parse = null)
    {
        _logger = logger;
        _runInBackground = runInBackground
            ?? (static work => ThreadPool.UnsafeQueueUserWorkItem(static w => w(), work, preferLocal: false));
        _parse = parse ?? SessionInfoParser.ParseCropped;
        _parseWork = ParseQueued;
    }

    public SessionInfo Current { get; private set; } = SessionInfo.Empty;

    /// <summary>O YAML (inteiro, como o jogo mandou) que deu o <see cref="Current"/>; para gravar junto com uma gravação.</summary>
    public string? Yaml { get; private set; }

    /// <summary>Quantos <c>SessionInfoUpdate</c> novos vieram com o recorte igual ao anterior (para os testes e o log).</summary>
    public int UnchangedUpdates { get; private set; }

    public SessionInfo Get(SdkReader reader, int sessionNum)
    {
        if (reader.SessionInfoUpdate != _seenUpdate)
        {
            _seenUpdate = reader.SessionInfoUpdate;
            ReadYaml(reader);
        }
        TakeReady();

        if (_document is not null && (_builtVersion != _documentVersion || _builtSessionNum != sessionNum))
        {
            Current = SessionInfoParser.Build(_document, _documentVersion, sessionNum);
            _builtVersion = _documentVersion;
            _builtSessionNum = sessionNum;
            // Numa corrida oficial o YAML muda a cada piloto que entra: só registra quando a sessão muda de verdade.
            var key = (Current.SubSessionId, sessionNum, Current.TrackName);
            var level = key == _logged ? LogLevel.Debug : LogLevel.Information;
            _logged = key;
            _logger.Log(level, "Sessão: {Track} · {Session} ({Kind}) · {Drivers} pilotos · {Classes} classe(s)",
                Current.TrackName, Current.SessionName, Current.Kind, Current.Drivers.Count, Current.Classes.Count);
        }
        return Current;
    }

    public void Reset()
    {
        lock (_gate)
        {
            _epoch++;
            _pendingJob = null;
            _ready = null;
        }
        _hasLastCropped = false;
        _document = null;
        _seenUpdate = -1;
        _documentVersion = -1;
        _builtVersion = -1;
        _builtSessionNum = -1;
        _logged = default;
        UnchangedUpdates = 0;
        Yaml = null;
        Current = SessionInfo.Empty;
    }

    private void ReadYaml(SdkReader reader)
    {
        var bytes = reader.SessionInfoBytes();
        Encoding.Latin1.GetChars(bytes, _raw.Reset(bytes.Length));
        SessionInfoYamlFilter.Crop(_raw.Span, _cropped);
        if (_hasLastCropped && _cropped.Span.SequenceEqual(_lastCropped.Span))
        {
            UnchangedUpdates++;
            return;
        }
        (_cropped, _lastCropped) = (_lastCropped, _cropped);
        _hasLastCropped = true;

        var job = new ParseJob(_epoch, _seenUpdate, _lastCropped.Span.ToString(), _raw.Span.ToString());
        if (_document is null)
        {
            // Primeira leitura: na hora, para o primeiro snapshot já ter pista, pilotos e classes.
            Apply(Parse(job));
            return;
        }
        lock (_gate)
        {
            _pendingJob = job;
            if (_parsing)
                return;
            _parsing = true;
        }
        _runInBackground(_parseWork);
    }

    /// <summary>Na thread do parse: atende os pedidos até não sobrar nenhum (o mais novo substitui o que esperava).</summary>
    private void ParseQueued()
    {
        while (true)
        {
            ParseJob job;
            lock (_gate)
            {
                if (_pendingJob is null)
                {
                    _parsing = false;
                    return;
                }
                job = _pendingJob;
                _pendingJob = null;
            }
            var result = Parse(job);
            lock (_gate)
            {
                if (job.Epoch == _epoch)
                    _ready = result;
            }
        }
    }

    private void TakeReady()
    {
        if (Volatile.Read(ref _ready) is null)
            return;
        ParseResult? result;
        lock (_gate)
        {
            result = _ready;
            _ready = null;
        }
        if (result is not null && result.Job.Epoch == _epoch)
            Apply(result);
    }

    private void Apply(ParseResult result)
    {
        if (result.Document is null)
        {
            _logger.LogWarning(result.Error, "SessionInfo inválido (versão {Version}); mantendo o anterior",
                result.Job.Version);
            return;
        }
        _document = result.Document;
        _documentVersion = result.Job.Version;
        Yaml = result.Job.Yaml;
    }

    private ParseResult Parse(ParseJob job)
    {
        try
        {
            return new ParseResult(job, _parse(job.Cropped), null);
        }
        catch (Exception ex)
        {
            return new ParseResult(job, null, ex);
        }
    }

    private sealed record ParseJob(int Epoch, int Version, string Cropped, string Yaml);

    private sealed record ParseResult(ParseJob Job, SessionInfoDocument? Document, Exception? Error);
}
