using System.Reflection;
using System.Windows;
using PitWall.Overlays.Hosting;

namespace PitWall.App.Tests;

/// <summary>
/// A janela do overlay fechada sai do aviso estático <see cref="OverlayGuard.FailingChanged"/> (auditoria de 27/11, C7):
/// sem isso, cada janela fechada (troca de perfil, desligar um overlay) ficava presa na memória pela lista do aviso. A
/// janela é criada e nunca mostrada (sem Show, o Windows não cria a janela): nada aparece na tela.
/// </summary>
[Collection("Loc")]
public class OverlayWindowClosedTests
{
    /// <summary>Quem está inscrito no aviso agora (o campo do evento estático, lido por reflexão).</summary>
    private static List<object?> FailingListeners()
    {
        var field = typeof(OverlayGuard).GetField(nameof(OverlayGuard.FailingChanged), BindingFlags.NonPublic | BindingFlags.Static);
        field.Should().NotBeNull("o evento tem o campo gerado pelo compilador");
        return (field!.GetValue(null) as Delegate)?.GetInvocationList().Select(d => d.Target).ToList() ?? [];
    }

    [Fact]
    public void A_closed_overlay_window_leaves_the_failing_notice()
    {
        var (open, closed) = WpfHost.Run(() =>
        {
            var window = new OverlayWindow("relative", new Size(352, 224));
            var whileOpen = FailingListeners().Contains(window);
            window.Close();
            return (whileOpen, FailingListeners().Contains(window));
        });

        open.Should().BeTrue("a janela aberta mostra o \"—\" quando o conteúdo dela falha");
        closed.Should().BeFalse("a janela fechada não fica presa ao aviso estático");
    }
}
