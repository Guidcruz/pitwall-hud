using System.Runtime;

namespace PitWall.Core.Tests;

/// <summary>
/// Mede o que um trecho aloca nesta thread (regra 6: nada de alocação por quadro), sem o ruído de uma vez só do runtime.
/// Uma alocação por quadro aparece em toda medição; o runtime às vezes aloca uma vez no meio de um trecho já aquecido
/// (o <c>DeltaNumberTests</c> deu 64 bytes uma vez em 2026-11-15, rodando junto com os outros projetos, e passou em
/// todas as outras rodadas). Por isso a medição se repete, com o cenário montado de novo, e vale a menor.
/// Uma tentativa descartada não pode passar de <see cref="OneTimeNoiseBytes"/>: um trecho que aloca muito só na primeira
/// vez e guarda o resultado em estado estático (um cache preguiçoso, por exemplo) não passa por ruído.
/// O contador só é exato com a coleta concorrente desligada (<see cref="EnsureExactCounter"/>).
/// </summary>
internal static class AllocationProbe
{
    public const int Attempts = 3;

    /// <summary>O maior ruído de uma vez só aceito numa tentativa descartada (o visto foi de 64 bytes).</summary>
    public const long OneTimeNoiseBytes = 1024;

    /// <summary>
    /// Falha se a coleta concorrente estiver ligada no processo de teste. Com ela ligada, cada coleta de fundo (gen2, em
    /// outra thread) descarta o contexto de alocação desta thread sem descontar a parte não usada, e o
    /// <see cref="GC.GetAllocatedBytesForCurrentThread"/> sobe até ~8 KB sem nada alocado (visto no .NET 10.0.12 em
    /// 2026-11-18; provavelmente o dotnet/runtime#134724, não conferido). Os projetos de teste a desligam no
    /// <c>Directory.Build.props</c> (<c>ConcurrentGarbageCollection</c>); o app continua com ela. Sem a coleta
    /// concorrente, toda coleta é bloqueante e o runtime informa o modo <see cref="GCLatencyMode.Batch"/>. A opção só sai
    /// quando o <c>AllocationProbeTests.Empty_windows_while_another_thread_collects_gen2_count_zero_bytes</c> passar com a
    /// coleta concorrente ligada.
    /// </summary>
    public static void EnsureExactCounter()
    {
        if (GCSettings.LatencyMode != GCLatencyMode.Batch)
        {
            throw new InvalidOperationException(
                $"A coleta concorrente está ligada (modo {GCSettings.LatencyMode}): a medição de alocação conta até ~8 KB "
                + "a mais a cada coleta de fundo. Desligue-a no projeto de teste (ConcurrentGarbageCollection=false).");
        }
    }

    /// <summary>
    /// Os bytes alocados pelo trecho medido, na melhor de <see cref="Attempts"/> tentativas (para na primeira que der 0);
    /// se alguma tentativa passou de <see cref="OneTimeNoiseBytes"/>, os bytes dela, para o teste reprovar.
    /// </summary>
    /// <param name="arrange">
    /// Monta e aquece o cenário (fora da medição) e devolve o trecho medido. É chamada de novo a cada tentativa: o trecho
    /// mede sempre um cenário novo, igual ao da primeira vez.
    /// </param>
    public static long FewestBytes(Func<Action> arrange)
    {
        EnsureExactCounter();
        var fewest = long.MaxValue;
        var largest = 0L;
        for (var attempt = 0; attempt < Attempts && fewest > 0; attempt++)
        {
            var measured = arrange();
            var before = GC.GetAllocatedBytesForCurrentThread();
            measured();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            fewest = Math.Min(fewest, bytes);
            largest = Math.Max(largest, bytes);
        }
        return largest > OneTimeNoiseBytes ? largest : fewest;
    }
}
