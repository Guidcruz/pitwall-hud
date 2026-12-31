using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using PitWall.Settings;

namespace PitWall.App.Services;

/// <summary>
/// Uma cópia do app por pasta de dados: abrir de novo (atalho, menu Iniciar) só traz a janela da que já está aberta.
/// O nome do mutex padrão ("PitWallHUD") é o mesmo do instalador (AppMutex), que espera o app fechar antes de copiar.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultName = "PitWallHUD";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle show)
    {
        _mutex = mutex;
        _show = show;
    }

    /// <summary>A primeira cópia recebe o objeto; as outras pedem para a primeira aparecer (se <paramref name="show"/>) e recebem nulo.</summary>
    public static SingleInstance? TryAcquire(AppPaths paths, bool show)
    {
        var name = NameFor(paths);
        var mutex = new Mutex(initiallyOwned: false, name, out var created);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Show");
        if (created)
            return new SingleInstance(mutex, signal);
        if (show)
            signal.Set();
        signal.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>A pasta de dados de teste (<c>PITWALL_DATA_DIR</c>) tem o próprio nome, para não brigar com o app de verdade.</summary>
    public static string NameFor(AppPaths paths)
    {
        if (paths.IsDefault)
            return DefaultName;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(paths.Root).ToUpperInvariant()));
        return DefaultName + "-" + Convert.ToHexString(hash, 0, 6);
    }

    /// <summary>Chamado numa thread do pool quando outra cópia tentou abrir.</summary>
    public void OnShowRequested(Action action) =>
        _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _wait?.Unregister(null);
        _show.Dispose();
        _mutex.Dispose();
    }
}
