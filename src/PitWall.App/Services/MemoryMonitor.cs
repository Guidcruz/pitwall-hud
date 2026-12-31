using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;

namespace PitWall.App.Services;

/// <summary>
/// Uma linha de log por minuto com memória e alocação (docs/01 §Desempenho: RAM &lt; 80 MB com 32 carros, alocação dentro do orçamento medido).
/// Vai junto no relatório de diagnóstico, então dá para ver o consumo numa corrida de verdade.
/// </summary>
public sealed class MemoryMonitor
{
    private readonly ILogger _logger;
    private readonly DispatcherTimer _timer;
    private readonly Process _process = Process.GetCurrentProcess();
    private long _lastAllocated = GC.GetTotalAllocatedBytes();
    private DateTime _lastTime = DateTime.UtcNow;
    private int _lastGen0 = GC.CollectionCount(0);

    public MemoryMonitor(ILogger logger, TimeSpan? interval = null)
    {
        _logger = logger;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = interval ?? TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Sample();
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    private void Sample()
    {
        _process.Refresh();
        var now = DateTime.UtcNow;
        var allocated = GC.GetTotalAllocatedBytes();
        var seconds = Math.Max(1, (now - _lastTime).TotalSeconds);
        var info = GC.GetGCMemoryInfo();
        var gen0 = GC.CollectionCount(0);
        _logger.LogInformation(
            "Memória: {PrivateWs:0} MB (como no Gerenciador de Tarefas) · trabalho {WorkingSet:0} MB · privada {Private:0} MB · " +
            "heap {Heap:0.0} MB (comprometido {Committed:0.0} MB) · " +
            "alocação {Rate:0} KB/s · GC gen0 {Gen0:0}/min",
            ProcessMemory.PrivateWorkingSet(_process) / 1048576.0, _process.WorkingSet64 / 1048576.0,
            _process.PrivateMemorySize64 / 1048576.0, info.HeapSizeBytes / 1048576.0,
            info.TotalCommittedBytes / 1048576.0, (allocated - _lastAllocated) / 1024.0 / seconds,
            (gen0 - _lastGen0) * 60 / seconds);
        _lastAllocated = allocated;
        _lastTime = now;
        _lastGen0 = gen0;
    }
}
