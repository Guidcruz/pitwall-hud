using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Connectors.IRacing.Session;
using PitWall.Core.Model;
using PitWall.Core.Tests;
using Xunit.Abstractions;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// O SessionInfo com o YAML que o jogo reenvia a cada ~5 s (corrida de conferência em Oulton Park, 2026-11-14):
/// recorte igual mantém a mesma instância; recorte novo é lido fora da thread de telemetria (docs/01 §Desempenho).
/// </summary>
public class SessionInfoCacheTests(ITestOutputHelper output)
{
    /// <summary>
    /// Teto do reenvio igual (o caso de 251 dos 258 YAMLs da corrida), em bytes por reenvio, com o YAML de 81 KB:
    /// decodificar, recortar e comparar em buffers reaproveitados não aloca; o teto só deixa folga para o runtime.
    /// </summary>
    private const long MaxBytesPerUnchangedResend = 1024;

    /// <summary>
    /// Teto do parse do recorte do YAML de 81 KB (o recorte em texto mais o YamlDotNet). Antes, o YAML inteiro com o
    /// Sanitize de regex: 6,1 MB medidos na investigação. Medido aqui: ver a saída do teste.
    /// </summary>
    private const long MaxBytesCroppedParse = 2 * 1024 * 1024;

    private sealed class Game
    {
        private int _tick;
        private int _update = 1;

        public Game(string yaml)
        {
            Memory = new FakeSdkMemory(FakeSdkMemory.StandardVars(), yaml);
            Memory.Set("SessionNum", 2);
            Reader = new SdkReader(Memory);
            Frame();
        }

        public FakeSdkMemory Memory { get; }
        public SdkReader Reader { get; }

        public void Frame()
        {
            Memory.Commit(++_tick);
            Reader.TryReadFrame();
        }

        /// <summary>O jogo reescreve o YAML e soma 1 no contador; o próximo quadro o vê.</summary>
        public void Resend(string yaml)
        {
            Memory.ReplaceSessionInfo(yaml, ++_update);
            Frame();
        }
    }

    /// <summary>Guarda o trabalho de parse para o teste rodar quando quiser.</summary>
    private sealed class ManualBackground
    {
        private readonly Queue<Action> _queue = new();
        public int Scheduled { get; private set; }

        public void Run(Action work)
        {
            Scheduled++;
            _queue.Enqueue(work);
        }

        public void RunAll()
        {
            while (_queue.TryDequeue(out var work))
                work();
        }
    }

    private static string Resent(string yaml, int n) =>
        SessionYamlSamples.ReplaceValues(
            SessionYamlSamples.ReplaceValues(yaml, "LapsDriven", i => $"{i + n}.{n:000}"),
            "CurDriverIncidentCount", i => $"{(i + n) % 7}");

    private static string WithDriverName(string yaml, string name) =>
        yaml.Replace("UserName: Piloto 05\n", $"UserName: {name}\n");

    [Fact]
    public void Resend_with_only_results_and_counters_changed_keeps_the_same_instance()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var game = new Game(yaml);
        var background = new ManualBackground();
        var cache = new SessionInfoCache(NullLogger.Instance, background.Run);
        var first = cache.Get(game.Reader, 2);
        first.Drivers.Should().HaveCount(33, "o primeiro YAML é lido na hora");

        for (var i = 1; i <= 5; i++)
        {
            game.Resend(Resent(yaml, i));
            cache.Get(game.Reader, 2).Should().BeSameAs(first, $"o reenvio {i} só mudou resultados e contadores");
        }

        first.Version.Should().Be(1, "a versão é a do YAML que deu a sessão, não a do último reenvio");
        cache.UnchangedUpdates.Should().Be(5);
        cache.Yaml.Should().Be(yaml, "o YAML guardado é o que deu a sessão (o gravador o regrava só quando ela muda)");
        background.Scheduled.Should().Be(0, "nada para ler de novo");
    }

    [Fact]
    public void Changed_driver_is_read_in_the_background_and_the_newest_wins()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var game = new Game(yaml);
        var background = new ManualBackground();
        var cache = new SessionInfoCache(NullLogger.Instance, background.Run);
        var first = cache.Get(game.Reader, 2);

        game.Resend(WithDriverName(yaml, "Piloto Trocado"));
        cache.Get(game.Reader, 2).Should().BeSameAs(first, "até o parse terminar, segue a sessão anterior");
        game.Resend(WithDriverName(yaml, "Piloto Mais Novo"));
        cache.Get(game.Reader, 2).Should().BeSameAs(first);
        background.Scheduled.Should().Be(1, "um parse por vez; o pedido mais novo substitui o que esperava");

        background.RunAll();
        var latest = cache.Get(game.Reader, 2);

        latest.Should().NotBeSameAs(first);
        latest.Version.Should().Be(3);
        latest.Drivers.Select(d => d.Name).Should().Contain("Piloto Mais Novo").And.NotContain("Piloto Trocado");
        cache.Yaml.Should().Be(WithDriverName(yaml, "Piloto Mais Novo"));
        cache.Get(game.Reader, 2).Should().BeSameAs(latest);
    }

    [Fact]
    public void Session_change_rebuilds_from_the_document_already_read()
    {
        var game = new Game(SessionYamlSamples.Oulton(2));
        var cache = new SessionInfoCache(NullLogger.Instance, new ManualBackground().Run);
        var race = cache.Get(game.Reader, 2);

        var qualify = cache.Get(game.Reader, 1);

        race.Kind.Should().Be(SessionKind.Race);
        qualify.Should().NotBeSameAs(race);
        qualify.SessionNum.Should().Be(1);
        qualify.Kind.Should().Be(SessionKind.Qualify);
        qualify.Version.Should().Be(race.Version);
    }

    [Fact]
    public void Reset_drops_the_parse_that_was_waiting()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var game = new Game(yaml);
        var background = new ManualBackground();
        var cache = new SessionInfoCache(NullLogger.Instance, background.Run);
        cache.Get(game.Reader, 2);
        game.Resend(WithDriverName(yaml, "Piloto do Jogo Antigo"));
        cache.Get(game.Reader, 2);

        // O jogo fechou e abriu de novo (o conector reabre a memória e chama o Reset).
        cache.Reset();
        cache.Current.Should().BeSameAs(SessionInfo.Empty);
        var reopened = new Game(WithDriverName(yaml, "Piloto do Jogo Novo"));
        var fresh = cache.Get(reopened.Reader, 2);
        background.RunAll();

        cache.Get(reopened.Reader, 2).Should().BeSameAs(fresh);
        fresh.Drivers.Select(d => d.Name).Should().Contain("Piloto do Jogo Novo").And.NotContain("Piloto do Jogo Antigo");
    }

    [Fact]
    public void Practice_qualify_and_race_are_three_instances_even_with_the_same_crop()
    {
        // Os YAMLs de Oulton Park na ordem em que o jogo mandou. O da quali e o da corrida dão o mesmo recorte (o
        // CurrentSessionNum sai dele): a troca de sessão vem do SessionNum da telemetria, e a Version não muda. O
        // gravador decide pelo objeto (SessionYamlFiles), não pela Version.
        var game = new Game(SessionYamlSamples.Oulton(0));
        var cache = new SessionInfoCache(NullLogger.Instance, work => work());

        var practice = cache.Get(game.Reader, 0);
        game.Resend(SessionYamlSamples.Oulton(1));
        var qualify = cache.Get(game.Reader, 1);
        game.Resend(SessionYamlSamples.Oulton(2));
        var race = cache.Get(game.Reader, 2);

        new[] { practice, qualify, race }.Select(s => s.SessionNum).Should().Equal(0, 1, 2);
        new[] { practice, qualify, race }.Select(s => s.Kind)
            .Should().Equal(SessionKind.Practice, SessionKind.Qualify, SessionKind.Race);
        qualify.Should().NotBeSameAs(practice);
        race.Should().NotBeSameAs(qualify);
        race.Version.Should().Be(qualify.Version, "o recorte não mudou da quali para a corrida");
        cache.UnchangedUpdates.Should().Be(1);
    }

    /// <summary>
    /// Parse que, no YAML com <paramref name="marker"/>, roda no meio o <see cref="During"/> do teste: o que a thread de
    /// telemetria faz enquanto o parse antigo ainda está em andamento (o Reset, a reabertura, um YAML novo). Tudo na
    /// mesma thread e na ordem do teste, sem relógio: antes, o parse rodava num <c>Task.Run</c> e o teste esperava o
    /// início dele por 5 s, e no CI, com o pool de threads ocupado, a tarefa não começou a tempo (run 45927655475).
    /// O parse em si é o de verdade; o resultado do YAML antigo sai dele depois do <see cref="During"/>, como no jogo.
    /// </summary>
    private sealed class ParseWithInterlude(string marker)
    {
        public Action? During { get; set; }
        public int Interludes { get; private set; }

        /// <summary>
        /// A falha do <see cref="During"/>, guardada: o <c>SessionInfoCache</c> trata exceção do parse como YAML
        /// inválido e a engoliria.
        /// </summary>
        public Exception? Failure { get; private set; }

        public SessionInfoDocument Parse(string cropped)
        {
            if (During is { } during && cropped.Contains(marker, StringComparison.Ordinal))
            {
                During = null;
                Interludes++;
                try
                {
                    during();
                }
                catch (Exception ex)
                {
                    Failure = ex;
                }
            }
            return SessionInfoParser.ParseCropped(cropped);
        }
    }

    [Fact]
    public void Reset_drops_the_result_of_a_parse_already_running()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var parse = new ParseWithInterlude("Piloto do Jogo Antigo");
        var background = new ManualBackground();
        var cache = new SessionInfoCache(NullLogger.Instance, background.Run, parse.Parse);
        var game = new Game(yaml);
        cache.Get(game.Reader, 2);
        game.Resend(WithDriverName(yaml, "Piloto do Jogo Antigo"));
        cache.Get(game.Reader, 2);
        background.Scheduled.Should().Be(1, "o YAML do jogo antigo foi para o parse em segundo plano");

        // O parse saiu da fila e está rodando quando o jogo fecha e abre de novo.
        Game? reopened = null;
        SessionInfo? fresh = null;
        parse.During = () =>
        {
            cache.Reset();
            reopened = new Game(WithDriverName(yaml, "Piloto do Jogo Novo"));
            fresh = cache.Get(reopened.Reader, 2);
        };
        background.RunAll();

        parse.Failure.Should().BeNull();
        parse.Interludes.Should().Be(1, "o parse do jogo antigo rodou, com o Reset no meio");
        cache.Get(reopened!.Reader, 2).Should().BeSameAs(fresh, "o resultado do jogo antigo é descartado");
        fresh!.Drivers.Select(d => d.Name).Should().Contain("Piloto do Jogo Novo").And.NotContain("Piloto do Jogo Antigo");
        cache.Yaml.Should().Be(WithDriverName(yaml, "Piloto do Jogo Novo"));
    }

    [Fact]
    public void Change_after_reset_is_read_while_the_old_parse_is_still_running()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var parse = new ParseWithInterlude("Piloto do Jogo Antigo");
        var background = new ManualBackground();
        var cache = new SessionInfoCache(NullLogger.Instance, background.Run, parse.Parse);
        var game = new Game(yaml);
        cache.Get(game.Reader, 2);
        game.Resend(WithDriverName(yaml, "Piloto do Jogo Antigo"));
        cache.Get(game.Reader, 2);

        Game? reopened = null;
        SessionInfo? first = null;
        SessionInfo? whileOldParseRuns = null;
        var scheduledWhileOldParseRuns = -1;
        parse.During = () =>
        {
            cache.Reset();
            reopened = new Game(yaml);
            first = cache.Get(reopened.Reader, 2);
            // Uma mudança chega enquanto o parse antigo ainda ocupa a thread de fundo: ela fica na fila dele.
            reopened.Resend(WithDriverName(yaml, "Piloto Que Entrou Depois"));
            whileOldParseRuns = cache.Get(reopened.Reader, 2);
            scheduledWhileOldParseRuns = background.Scheduled;
        };
        background.RunAll();

        parse.Failure.Should().BeNull();
        parse.Interludes.Should().Be(1);
        whileOldParseRuns.Should().BeSameAs(first);
        scheduledWhileOldParseRuns.Should().Be(1, "o parse antigo ainda roda e atende a fila");
        background.Scheduled.Should().Be(1);
        var latest = cache.Get(reopened!.Reader, 2);
        latest.Should().NotBeSameAs(first);
        latest.Drivers.Select(d => d.Name).Should().Contain("Piloto Que Entrou Depois")
            .And.NotContain("Piloto do Jogo Antigo");
    }

    [Fact]
    public void Invalid_yaml_keeps_the_last_good_session()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var game = new Game(yaml);
        var cache = new SessionInfoCache(NullLogger.Instance, work => work());
        var good = cache.Get(game.Reader, 2);

        game.Resend(yaml.Replace("   UserName: Piloto 05\n", "   UserName: Piloto 05\n   IRating: [quebrado\n"));

        cache.Get(game.Reader, 2).Should().BeSameAs(good);
        cache.Yaml.Should().Be(yaml);
    }

    [Fact]
    public async Task Background_parse_on_the_thread_pool_arrives()
    {
        var yaml = SessionYamlSamples.Oulton(2);
        var game = new Game(yaml);
        var cache = new SessionInfoCache(NullLogger.Instance);
        var first = cache.Get(game.Reader, 2);

        game.Resend(WithDriverName(yaml, "Piloto Trocado"));
        // Espera com await, sem segurar uma thread do pool: o xUnit roda o teste numa delas, o parse precisa de
        // outra, e com 2 núcleos (o mínimo do pool) e a CPU cheia o pool não cria mais (L.33, run 45927655475).
        // 15 s, não 5: com a solução inteira rodando, a fila do pool pode demorar (decisão 33 da auditoria de 27/11).
        var deadline = DateTime.UtcNow.AddSeconds(15);
        SessionInfo current;
        while ((current = cache.Get(game.Reader, 2)) == first && DateTime.UtcNow < deadline)
            await Task.Delay(5);

        current.Should().NotBeSameAs(first);
        current.Drivers.Select(d => d.Name).Should().Contain("Piloto Trocado");
    }

    [Fact]
    public void Unchanged_resend_of_the_81_kb_yaml_does_not_allocate()
    {
        // O contador cru só é exato sem a coleta concorrente (decisão 31 da auditoria de 27/11).
        AllocationProbe.EnsureExactCounter();
        var yaml = SessionYamlSamples.Oulton(2);
        var resends = Enumerable.Range(1, 20).Select(i => Resent(yaml, i)).ToArray();
        var game = new Game(yaml);
        var cache = new SessionInfoCache(NullLogger.Instance, _ => throw new InvalidOperationException("nada a ler"));
        var first = cache.Get(game.Reader, 2);
        // Aquece: os buffers crescem até o maior YAML e o JIT compila o caminho.
        foreach (var resend in resends)
        {
            game.Resend(resend);
            cache.Get(game.Reader, 2);
        }

        long allocated = 0;
        for (var round = 0; round < 3; round++)
        {
            foreach (var resend in resends)
            {
                game.Resend(resend);
                var before = GC.GetAllocatedBytesForCurrentThread();
                var session = cache.Get(game.Reader, 2);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                session.Should().BeSameAs(first);
            }
        }
        var perResend = allocated / (3.0 * resends.Length);

        output.WriteLine($"reenvio igual: {perResend:0} bytes por reenvio (YAML de {yaml.Length / 1024} KB); teto {MaxBytesPerUnchangedResend}");
        perResend.Should().BeLessThanOrEqualTo(MaxBytesPerUnchangedResend);
    }

    [Fact]
    public void Cropped_parse_of_the_81_kb_yaml_allocates_far_less_than_the_whole_yaml()
    {
        AllocationProbe.EnsureExactCounter();
        var yaml = SessionYamlSamples.Oulton(2);
        for (var i = 0; i < 3; i++)
        {
            SessionInfoParser.ParseCropped(SessionYamlSamples.LegacySanitize(yaml));
            SessionInfoParser.ParseDocument(yaml);
        }

        const int runs = 5;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < runs; i++)
            SessionInfoParser.ParseCropped(SessionYamlSamples.LegacySanitize(yaml));
        var legacy = (GC.GetAllocatedBytesForCurrentThread() - before) / runs;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < runs; i++)
            SessionInfoParser.ParseDocument(yaml);
        var cropped = (GC.GetAllocatedBytesForCurrentThread() - before) / runs;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < runs; i++)
            SessionInfoParser.ParseCropped(SessionYamlSamples.LegacySanitize(yaml));
        var legacyMs = watch.Elapsed.TotalMilliseconds / runs;
        watch.Restart();
        for (var i = 0; i < runs; i++)
            SessionInfoParser.ParseDocument(yaml);
        var croppedMs = watch.Elapsed.TotalMilliseconds / runs;

        output.WriteLine($"YAML de {yaml.Length / 1024} KB: inteiro {legacy / 1024.0 / 1024:0.00} MB em {legacyMs:0.0} ms; "
            + $"recortado {cropped / 1024.0 / 1024:0.00} MB em {croppedMs:0.0} ms; teto {MaxBytesCroppedParse / 1024 / 1024} MB");
        cropped.Should().BeLessThanOrEqualTo(MaxBytesCroppedParse);
        cropped.Should().BeLessThan(legacy / 3, "o recorte tira mais da metade do texto e as seções mais fundas");
    }
}
