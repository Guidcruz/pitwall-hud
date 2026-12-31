using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PitWall.App.Services;

/// <summary>
/// Memória do app como o Gerenciador de Tarefas mostra ("Memória" = conjunto de trabalho privado). O WorkingSet64 do
/// .NET soma páginas compartilhadas (DLLs do Windows e do .NET, fontes) e quase dobra o número.
/// </summary>
public static class ProcessMemory
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCountersEx2
    {
        public uint cb;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetProcessMemoryInfo(IntPtr process, out ProcessMemoryCountersEx2 counters, uint size);

    /// <summary>Conjunto de trabalho privado em bytes (Windows 10 1809+); antes disso, a memória privada.</summary>
    public static long PrivateWorkingSet(Process process)
    {
        var size = (uint)Marshal.SizeOf<ProcessMemoryCountersEx2>();
        if (GetProcessMemoryInfo(process.Handle, out var counters, size) && counters.PrivateWorkingSetSize > 0)
            return (long)counters.PrivateWorkingSetSize;
        process.Refresh();
        return process.PrivateMemorySize64;
    }
}
