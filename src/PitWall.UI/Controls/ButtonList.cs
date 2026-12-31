using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace PitWall.UI.Controls;

/// <summary>
/// Um <see cref="ItemsControl"/> de botões que o leitor de tela e o UI Automation veem como os próprios botões (L.25). O
/// <see cref="ItemsControl"/> comum põe um item de automação em volta de cada botão, com o nome do tipo do item
/// ("PitWall.App.Pages.ScreenThumbItem") e sem foco de teclado; aqui os filhos são os botões, com o nome e o foco deles,
/// dentro de um grupo com o nome da lista (<c>AutomationProperties.Name</c>). Usado na miniatura das telas
/// (Configurações › Tela dos overlays).
/// </summary>
public class ButtonList : ItemsControl
{
    protected override AutomationPeer OnCreateAutomationPeer() => new ButtonListAutomationPeer(this);

    /// <summary>Um grupo (revisão 1 da L.25: antes, <c>Custom</c>), com os botões como filhos.</summary>
    private sealed class ButtonListAutomationPeer(ButtonList owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(ButtonList);
    }
}
