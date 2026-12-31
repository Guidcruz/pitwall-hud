using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.Connectors.IRacing.Tests;

public class IRacingConnectorTests
{
    private sealed class FakeClock : IClock
    {
        private double _seconds;
        public DateTime UtcNow => new DateTime(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc).AddSeconds(Seconds);
        public double MonotonicSeconds => Seconds;
        public double Seconds { get => Volatile.Read(ref _seconds); set => Volatile.Write(ref _seconds, value); }
    }

    /// <summary>
    /// Espera a thread do conector. 15 s, não 5: com a solução inteira rodando e a CPU cheia, a thread pode demorar a
    /// rodar (decisão 33 da auditoria de 27/11); quem passa não espera mais por isso.
    /// </summary>
    private static void WaitUntil(Func<bool> condition, string because, double seconds = 15)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException(because);
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void Waits_for_the_game_then_publishes_snapshots()
    {
        var clock = new FakeClock();
        FakeSdkMemory? gameMemory = null;
        using var connector = new IRacingConnector(NullLogger.Instance, clock, () => gameMemory);
        var received = 0;
        RaceSnapshot? last = null;
        connector.SnapshotReady += (_, s) => { last = s; Interlocked.Increment(ref received); };

        connector.Start();
        connector.State.Should().Be(ConnectionState.WaitingForGame);

        // O jogo abre.
        gameMemory = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        gameMemory.Set("SessionNum", 1).Set("PlayerCarIdx", 3).Set("FuelLevel", 50);
        gameMemory.Commit(1);

        WaitUntil(() => Volatile.Read(ref received) >= 1, "o primeiro snapshot não chegou");
        connector.State.Should().Be(ConnectionState.Connected);
        connector.Latest.Should().BeSameAs(last);
        last!.Session.TrackName.Should().Be("Circuit de Spa-Francorchamps");
        last.Session.Kind.Should().Be(SessionKind.Race);
        last.Player.FuelLiters.Should().BeApproximately(50, 1e-4);
        last.Cars.Should().HaveCount(3);
    }

    [Fact]
    public void Same_session_info_instance_until_it_changes()
    {
        var clock = new FakeClock();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        mem.Set("SessionNum", 1);
        using var connector = new IRacingConnector(NullLogger.Instance, clock, () => mem);
        var snapshots = new List<RaceSnapshot>();
        connector.SnapshotReady += (_, s) => { lock (snapshots) snapshots.Add(s); };
        connector.Start();

        mem.Commit(1);
        WaitUntil(() => { lock (snapshots) return snapshots.Count >= 1; }, "frame 1");
        mem.Commit(2);
        WaitUntil(() => { lock (snapshots) return snapshots.Count >= 2; }, "frame 2");
        mem.Set("SessionNum", 0);
        mem.Commit(3);
        WaitUntil(() => { lock (snapshots) return snapshots.Count >= 3; }, "frame 3");

        lock (snapshots)
        {
            snapshots[1].Session.Should().BeSameAs(snapshots[0].Session);
            snapshots[2].Session.Should().NotBeSameAs(snapshots[1].Session);
            snapshots[2].Session.Kind.Should().Be(SessionKind.Practice);
        }
    }

    [Fact]
    public void No_new_data_for_two_seconds_means_waiting_for_the_game()
    {
        var clock = new FakeClock();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        using var connector = new IRacingConnector(NullLogger.Instance, clock, () => mem);
        connector.Start();
        mem.Commit(1);
        WaitUntil(() => connector.State == ConnectionState.Connected, "não conectou");

        clock.Seconds += 2.5;

        WaitUntil(() => connector.State == ConnectionState.WaitingForGame, "não voltou a aguardar");
        connector.UpdateRateHz.Should().Be(0);
    }

    [Fact]
    public void Long_silence_closes_the_memory_to_find_the_game_again()
    {
        var clock = new FakeClock();
        var opened = new List<FakeSdkMemory>();
        IRacingConnector? connector = null;
        connector = new IRacingConnector(NullLogger.Instance, clock, () =>
        {
            var m = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
            m.Commit(1);
            lock (opened) opened.Add(m);
            return m;
        });
        using (connector)
        {
            connector.Start();
            WaitUntil(() => connector.State == ConnectionState.Connected, "não conectou");

            clock.Seconds += 11;

            WaitUntil(() => { lock (opened) return opened.Count >= 2; }, "não reabriu a memória");
            lock (opened) opened[0].Disposed.Should().BeTrue();
        }
    }

    /// <summary>Conta os erros registrados (a thread registra antes de esperar para voltar).</summary>
    private sealed class ErrorCountingLogger : ILogger
    {
        private int _errors;
        private int _frameErrors;
        public int Errors => Volatile.Read(ref _errors);

        /// <summary>Só os "Erro ao ler frame de telemetria".</summary>
        public int FrameErrors => Volatile.Read(ref _frameErrors);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel < LogLevel.Error)
                return;
            Interlocked.Increment(ref _errors);
            if (formatter(state, exception).StartsWith("Erro ao ler frame", StringComparison.Ordinal))
                Interlocked.Increment(ref _frameErrors);
        }
    }

    [Fact]
    public void Frame_errors_are_logged_at_most_20_times_across_recoveries()
    {
        // Revisão 2 da L.29: o contador zerava a cada volta da thread, e um erro de quadro repetido enchia o log.
        var clock = new FakeClock();
        var logger = new ErrorCountingLogger();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        mem.Set("SessionNum", 1).Set("PlayerCarIdx", 3);
        using var connector = new IRacingConnector(logger, clock, () => mem);
        var frames = 0;
        // Quem ouve o quadro falha sempre: é um erro de quadro, registrado e pulado.
        connector.SnapshotReady += (_, _) =>
        {
            Interlocked.Increment(ref frames);
            throw new InvalidOperationException("ouvinte com defeito");
        };
        // Quem ouve o estado falha uma vez, ao voltar para "Aguardando o jogo": é um erro fora do quadro, e a thread volta.
        // Assinado depois do Start, que já põe "Aguardando o jogo" na thread do teste.
        connector.Start();
        var stateFailed = 0;
        connector.StateChanged += (_, state) =>
        {
            if (state == ConnectionState.WaitingForGame && Interlocked.Exchange(ref stateFailed, 1) == 0)
                throw new InvalidOperationException("ouvinte do estado com defeito");
        };
        var tick = 0;
        void Frames(int count, double seconds = 5)
        {
            var target = Volatile.Read(ref frames) + count;
            while (Volatile.Read(ref frames) < target)
            {
                var before = Volatile.Read(ref frames);
                mem.Commit(++tick);
                WaitUntil(() => Volatile.Read(ref frames) > before, $"quadro {tick}", seconds);
            }
        }

        Frames(15);
        clock.Seconds += 3; // mais de 2 s sem dados: "Aguardando o jogo", e o ouvinte do estado falha
        WaitUntil(() => Volatile.Read(ref stateFailed) == 1 && logger.Errors >= 16, "a thread não registrou o erro fora do quadro", seconds: 15);
        // O primeiro quadro depois do erro espera a volta da thread (1 s de relógio de verdade): a mesma folga do outro teste.
        Frames(15, seconds: 15);

        logger.FrameErrors.Should().Be(20, "as 20 primeiras pela vida da thread, e não 20 por volta");
        Volatile.Read(ref frames).Should().Be(30);
    }

    [Fact]
    public void An_error_outside_a_frame_does_not_stop_the_thread_for_good()
    {
        // C6 da auditoria de 23/11: um erro fora da leitura de um quadro (aqui, ao abrir a memória do jogo) matava a
        // thread, e a telemetria só voltava abrindo o app de novo. Agora ela registra, espera um pouco e volta.
        var clock = new FakeClock();
        var logger = new ErrorCountingLogger();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Multiclass);
        mem.Set("SessionNum", 1).Set("PlayerCarIdx", 3).Set("FuelLevel", 50);
        mem.Commit(1);
        var attempts = 0;
        using var connector = new IRacingConnector(logger, clock, () =>
            Interlocked.Increment(ref attempts) == 1 ? throw new IOException("memória do SDK presa") : mem);
        var received = 0;
        connector.SnapshotReady += (_, _) => Interlocked.Increment(ref received);

        connector.Start();

        // A volta leva 1 s de relógio de verdade; 15 s de folga para uma máquina carregada (a solução inteira em paralelo).
        WaitUntil(() => Volatile.Read(ref received) >= 1, "a thread não voltou depois do erro", seconds: 15);
        logger.Errors.Should().Be(1, "o erro vai para o log uma vez");
        Volatile.Read(ref attempts).Should().Be(2);
        connector.State.Should().Be(ConnectionState.Connected);
    }

    [Fact]
    public void Stop_ends_the_thread()
    {
        var connector = new IRacingConnector(NullLogger.Instance, new FakeClock(), () => null);
        connector.Start();
        connector.Stop();
        connector.State.Should().Be(ConnectionState.Stopped);
        connector.Dispose();
    }
}
