using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Pages;
using PitWall.UI.Localization;

namespace PitWall.App;

/// <summary>
/// Navegação lateral (docs/03 §Estrutura geral, redesenho de 2026-11-18): Overlays e o grupo Análise em cima; Backup,
/// Configurações, Ajuda e Sobre embaixo (a Ativação saiu no GR-020). Nas telas de configurar um overlay ela encolhe
/// para o trilho de ícones (<see cref="IsCompact"/>).
/// </summary>
public sealed partial class NavigationViewModel : ObservableObject
{
    public NavigationViewModel(IReadOnlyList<NavSubitemViewModel>? analysis = null)
    {
        // Nenhuma opção de análise no lançamento: o grupo fica recolhido, com "em breve", e o clique não abre nada.
        Analysis = new NavGroupViewModel(analysis ?? []);
    }

    /// <summary>A página do item ativo (a configuração de um overlay fica dentro de Overlays).</summary>
    [ObservableProperty] private Page _currentPage = Page.Overlays;

    /// <summary>Trilho de ícones de 56 px, no lugar da navegação de 208 px (telas de configurar um overlay, §9).</summary>
    [ObservableProperty] private bool _isCompact;

    /// <summary>O grupo Análise (componente 11), com os subitens (componente 12).</summary>
    public NavGroupViewModel Analysis { get; }

    /// <summary>A página a mostrar: outro item ficou ativo, ou o clique foi no que já estava (no trilho, "Overlays").</summary>
    public event Action<Page>? Navigated;

    /// <summary>
    /// O item marcado mudou (clique, teclado ou o Select do UI Automation, que marca o RadioButton sem clicar).
    /// </summary>
    partial void OnCurrentPageChanged(Page value)
    {
        IsCompact = false;
        Navigated?.Invoke(value);
    }

    /// <summary>
    /// Um clique num item. No RadioButton o IsChecked muda antes do comando: num item novo a página já mudou (e já
    /// navegou) pela ligação, e aqui não navega de novo. O clique no item que já estava ativo só conta no trilho:
    /// "Overlays" volta da configuração para a lista.
    /// </summary>
    [RelayCommand]
    private void Go(Page page)
    {
        if (CurrentPage != page)
        {
            CurrentPage = page;
            return;
        }
        if (!IsCompact)
            return;
        IsCompact = false;
        Navigated?.Invoke(page);
    }
}

/// <summary>
/// Grupo da navegação que recolhe e abre (docs/02, componente 11). Sem subitem pronto, fica desabilitado, recolhido e
/// com "em breve"; com algum pronto, abre e fecha pela seta e o "em breve" do grupo some.
/// </summary>
public sealed partial class NavGroupViewModel : ObservableObject
{
    public NavGroupViewModel(IReadOnlyList<NavSubitemViewModel> items) => Items = items;

    public IReadOnlyList<NavSubitemViewModel> Items { get; }

    /// <summary>Algum subitem já chegou: o grupo clica.</summary>
    public bool IsEnabled => Items.Any(i => i.IsReady);

    /// <summary>"em breve" ao lado da seta, enquanto nada está pronto.</summary>
    public bool IsSoon => !IsEnabled;

    [ObservableProperty] private bool _isExpanded;

    /// <summary>Abre e fecha; sem subitem pronto não faz nada (o Execute do comando não confere o CanExecute).</summary>
    [RelayCommand(CanExecute = nameof(IsEnabled))]
    private void Toggle()
    {
        if (IsEnabled)
            IsExpanded = !IsExpanded;
    }
}

/// <summary>
/// Subitem da navegação (docs/02, componente 12): pronto, clica e fica ativo com a barra no acento; ainda não pronto,
/// leva "em breve" e não clica.
/// </summary>
public sealed partial class NavSubitemViewModel : ObservableObject
{
    public NavSubitemViewModel(string textKey, bool isReady)
    {
        TextKey = textKey;
        IsReady = isReady;
        Loc.Instance.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    /// <summary>A chave do nome no .resx.</summary>
    public string TextKey { get; }

    /// <summary>O nome no idioma atual.</summary>
    public string Text => Loc.Instance[TextKey];

    public bool IsReady { get; }

    public bool IsSoon => !IsReady;

    [ObservableProperty] private bool _isActive;

    /// <summary>Clique num subitem pronto.</summary>
    public event Action<NavSubitemViewModel>? Selected;

    [RelayCommand(CanExecute = nameof(IsReady))]
    private void Select()
    {
        if (!IsReady)
            return;
        IsActive = true;
        Selected?.Invoke(this);
    }
}
