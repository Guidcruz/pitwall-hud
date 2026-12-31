using System.Windows;

namespace PitWall.App.Services;

/// <summary>Uma tela que regrava atalhos (tela Overlays, telas de configurar): sabe parar a gravação.</summary>
public interface IHotkeyRecording
{
    void StopRecording();
}

/// <summary>
/// Para a gravação de atalho quando a janela principal perde o foco (alt-tab para o jogo) ou some (fechar para a
/// bandeja): senão os atalhos globais ficariam suspensos, e a próxima tecla na volta seria gravada como atalho.
/// </summary>
public sealed class HotkeyRecordingGuard(Func<IEnumerable<IHotkeyRecording>> screens)
{
    public void Attach(Window window)
    {
        window.Deactivated += (_, _) => StopAll();
        window.IsVisibleChanged += (_, e) => VisibleChanged(e.NewValue is true);
    }

    /// <summary>A janela apareceu ou sumiu; sumiu, para tudo.</summary>
    public void VisibleChanged(bool visible)
    {
        if (!visible)
            StopAll();
    }

    public void StopAll()
    {
        foreach (var screen in screens())
            screen.StopRecording();
    }
}
