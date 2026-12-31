using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace PitWall.Overlays.Hosting;

/// <summary>
/// docs/11 §Desconexão e falhas: "Exceção num overlay não pode derrubar os outros". Cada atualização de overlay passa
/// por aqui: o erro vai para o log (uma vez por overlay e tipo de erro), a janela daquele overlay mostra "—" e volta
/// sozinha quando uma atualização seguinte der certo. Sem isso, o erro iria para a janela de erro do app a cada quadro.
/// Tudo na thread da interface.
/// </summary>
public static class OverlayGuard
{
    private static readonly HashSet<string> Logged = new();
    private static readonly HashSet<object> Failing = new(ReferenceEqualityComparer.Instance);

    public static ILogger Logger { get; set; } = NullLogger.Instance;

    /// <summary>O dono (view ou ViewModel do overlay) passou a falhar (true) ou voltou (false).</summary>
    public static event Action<object, bool>? FailingChanged;

    /// <param name="owner">Quem atualiza: a janela do overlay reconhece a própria view ou o ViewModel dela.</param>
    /// <param name="overlayId">Para o log.</param>
    /// <param name="update">Guardado pelo chamador (um delegate por overlay, nada alocado por quadro).</param>
    public static bool Run(object owner, string overlayId, Action update)
    {
        try
        {
            update();
            if (Failing.Count > 0 && Failing.Remove(owner))
                FailingChanged?.Invoke(owner, false);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (Logged.Add(overlayId + "|" + ex.GetType().FullName + "|" + ex.TargetSite?.Name))
                Logger.LogError(ex, "Erro no overlay {Overlay}; ele mostra \"—\" até uma atualização dar certo", overlayId);
            if (Failing.Add(owner))
                FailingChanged?.Invoke(owner, true);
            return false;
        }
    }
}
