using System.Runtime;

namespace PitWall.Core.Tests;

/// <summary>
/// O <see cref="AllocationProbe"/> pega a alocação por quadro e não falha por uma alocação de uma vez só; o contador mede
/// zero num trecho que não aloca, mesmo com outra thread coletando.
/// </summary>
public class AllocationProbeTests
{
    private static object? _sink;

    [Fact]
    public void Catches_an_allocation_in_every_frame()
    {
        var arranged = 0;
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            arranged++;
            return () =>
            {
                for (var i = 0; i < 100; i++)
                    _sink = new object();
            };
        });

        bytes.Should().BeGreaterThanOrEqualTo(100 * IntPtr.Size, "cada quadro aloca um objeto");
        arranged.Should().Be(AllocationProbe.Attempts, "nenhuma tentativa deu 0");
    }

    [Fact]
    public void A_one_time_allocation_in_one_attempt_does_not_fail()
    {
        var arranged = 0;
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var first = ++arranged == 1;
            return () =>
            {
                if (first)
                    _sink = new byte[64]; // o runtime alocando uma vez no meio do trecho
            };
        });

        bytes.Should().Be(0);
        arranged.Should().BeGreaterThan(1, "depois da primeira, o cenário foi montado de novo e medido outra vez");
    }

    [Fact]
    public void The_test_process_runs_without_concurrent_gc()
    {
        GCSettings.LatencyMode.Should().Be(GCLatencyMode.Batch,
            "com a coleta concorrente ligada, cada coleta de fundo soma até ~8 KB ao contador desta thread sem alocação "
            + "nenhuma (provavelmente o dotnet/runtime#134724, não conferido); o Directory.Build.props a desliga nos "
            + "projetos de teste");
        FluentActions.Invoking(AllocationProbe.EnsureExactCounter).Should().NotThrow();
    }

    /// <summary>
    /// A causa dos testes de "não aloca" que falhavam às vezes na solução inteira (2026-11-18): outra thread alocando e
    /// coletando a gen2 enquanto esta mede um trecho vazio. Com a coleta concorrente ligada, ~1 em cada coleta de fundo
    /// cobrava desta thread o resto do contexto de alocação (até 8.128 bytes; 64 janelas em 1 s); desligada, 0.
    /// </summary>
    [Fact]
    public void Empty_windows_while_another_thread_collects_gen2_count_zero_bytes()
    {
        const int Collections = 20;
        var stop = 0;
        var gen2AtStart = GC.CollectionCount(2);
        var worker = new Thread(() =>
        {
            var garbage = new List<byte[]>();
            while (Volatile.Read(ref stop) == 0)
            {
                for (var i = 0; i < 2000; i++)
                    garbage.Add(new byte[256]);
                if (garbage.Count > 20_000)
                    garbage.Clear();
                GC.Collect(2, GCCollectionMode.Forced, blocking: false);
            }
        })
        { IsBackground = true };
        worker.Start();

        var worst = 0L;
        var windows = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (GC.CollectionCount(2) - gen2AtStart < Collections && clock.Elapsed < TimeSpan.FromSeconds(10))
            {
                _sink = new object(); // deixa um contexto de alocação aberto nesta thread, com sobra
                var before = GC.GetAllocatedBytesForCurrentThread();
                Thread.SpinWait(2000);
                worst = Math.Max(worst, GC.GetAllocatedBytesForCurrentThread() - before);
                windows++;
            }
        }
        finally
        {
            Volatile.Write(ref stop, 1);
            worker.Join();
        }

        (GC.CollectionCount(2) - gen2AtStart).Should().BeGreaterThanOrEqualTo(Collections, "as janelas cruzaram coletas");
        windows.Should().BePositive();
        worst.Should().Be(0, "a janela só gira (SpinWait); o que contar é do contador, não do trecho");
    }

    /// <summary>Um trecho que aloca muito só na primeira vez (um cache guardado em estado estático) não passa por ruído.</summary>
    [Fact]
    public void A_large_allocation_in_a_discarded_attempt_still_fails()
    {
        var arranged = 0;
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var first = ++arranged == 1;
            return () =>
            {
                if (first)
                    _sink = new byte[2048];
            };
        });

        bytes.Should().BeGreaterThan(AllocationProbe.OneTimeNoiseBytes);
    }
}
