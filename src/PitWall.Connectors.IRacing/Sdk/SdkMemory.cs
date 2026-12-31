using System.IO.MemoryMappedFiles;

namespace PitWall.Connectors.IRacing.Sdk;

/// <summary>Acesso à memória do SDK. Abstraído para os testes montarem uma memória falsa num byte[].</summary>
internal interface ISdkMemory : IDisposable
{
    ReadOnlySpan<byte> Span { get; }

    /// <summary>Espera o sinal de "dados novos" do jogo. Retorna false no timeout.</summary>
    bool WaitForData(int timeoutMs);
}

/// <summary>Memória compartilhada real do iRacing (só leitura).</summary>
internal sealed unsafe class MemoryMappedSdkMemory : ISdkMemory
{
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly EventWaitHandle _dataValid;
    private readonly byte* _pointer;
    private readonly int _length;

    private MemoryMappedSdkMemory(MemoryMappedFile file, MemoryMappedViewAccessor view, EventWaitHandle dataValid)
    {
        _file = file;
        _view = view;
        _dataValid = dataValid;
        byte* pointer = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        _pointer = pointer + view.PointerOffset;
        _length = (int)Math.Min(view.Capacity, int.MaxValue);
    }

    public ReadOnlySpan<byte> Span => new(_pointer, _length);

    /// <summary>Abre a memória do jogo; retorna nulo se o jogo não estiver aberto.</summary>
    public static MemoryMappedSdkMemory? TryOpen()
    {
        MemoryMappedFile? file = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            file = MemoryMappedFile.OpenExisting(SdkLayout.MemoryMapName, MemoryMappedFileRights.Read);
            view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (!EventWaitHandle.TryOpenExisting(SdkLayout.DataValidEventName, out var dataValid))
            {
                view.Dispose();
                file.Dispose();
                return null;
            }
            return new MemoryMappedSdkMemory(file, view, dataValid);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Jogo fechado (FileNotFound) ou memória sem permissão de leitura: por enquanto, sem jogo; tenta de novo.
            view?.Dispose();
            file?.Dispose();
            return null;
        }
    }

    public bool WaitForData(int timeoutMs) => _dataValid.WaitOne(timeoutMs);

    public void Dispose()
    {
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _file.Dispose();
        _dataValid.Dispose();
    }
}
