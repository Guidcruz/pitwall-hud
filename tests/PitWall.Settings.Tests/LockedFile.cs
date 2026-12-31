namespace PitWall.Settings.Tests;

/// <summary>
/// Um arquivo preso por "outro programa" (aberto sem compartilhamento), solto quando o <see cref="JsonStore"/> avisa que
/// está esperando por ele, e não depois de um tempo. L.33: no runner do GitHub, com 2 a 4 núcleos, o
/// <c>Task.Delay(300).ContinueWith(_ =&gt; hold.Dispose())</c> dos testes da L.29 atrasou mais que os 3 s da espera, e o
/// teste falhou sem defeito no código. Conta também as esperas, no lugar dos cronômetros.
/// </summary>
internal sealed class LockedFile : IDisposable
{
    private readonly string _path;
    private readonly int _releaseAtWait;
    private FileStream? _hold;
    private int _waits;

    /// <param name="releaseAtWait">Solta o arquivo nesta espera (1: a primeira); sem ele, fica preso até o Dispose.</param>
    public LockedFile(string path, int releaseAtWait = int.MaxValue)
    {
        _path = Path.GetFullPath(path);
        _releaseAtWait = releaseAtWait;
        _hold = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        JsonStore.WaitingForLockedFile += OnWaiting;
    }

    /// <summary>Quantas vezes o código esperou por este arquivo (outros testes, em paralelo, esperam por outros).</summary>
    public int Waits => Volatile.Read(ref _waits);

    public bool IsHeld => Volatile.Read(ref _hold) is not null;

    public void Release() => Interlocked.Exchange(ref _hold, null)?.Dispose();

    public void Dispose()
    {
        JsonStore.WaitingForLockedFile -= OnWaiting;
        Release();
    }

    private void OnWaiting(string path)
    {
        if (!string.Equals(Path.GetFullPath(path), _path, StringComparison.OrdinalIgnoreCase))
            return;
        if (Interlocked.Increment(ref _waits) >= _releaseAtWait)
            Release();
    }
}
