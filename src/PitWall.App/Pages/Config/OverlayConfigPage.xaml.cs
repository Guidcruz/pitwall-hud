using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PitWall.App.Services;

namespace PitWall.App.Pages.Config;

/// <summary>
/// A prévia só atualiza com a tela aberta. As teclas vão para o atalho do overlay quando ele está sendo regravado
/// ("Quando aparece"), como na tela Overlays.
/// </summary>
public partial class OverlayConfigPage : UserControl
{
    public OverlayConfigPage()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as OverlayConfigViewModel)?.SetActive(true);
        Unloaded += (_, _) => (DataContext as OverlayConfigViewModel)?.SetActive(false);
        DataContextChanged += OnDataContextChanged;
        PreviewKeyDown += OnPreviewKeyDown;
        // "Caber · N%" (L.24): a área da prévia ou o tamanho do overlay mudaram (outra coluna, outra escala, a frase do "?").
        PreviewScroller.SizeChanged += (_, _) => MeasureFit();
        PreviewFrame.SizeChanged += (_, _) => MeasureFit();
    }

    /// <summary>
    /// A porcentagem do "Caber": a área da prévia contra o overlay em tamanho real (o filho do Viewbox fica no tamanho
    /// natural dele; a escala do overlay já está dentro). Só com o leiaute pronto, sem timer.
    /// </summary>
    private void MeasureFit() =>
        (DataContext as OverlayConfigViewModel)?.SetPreviewFit(PreviewScroller.ActualWidth, PreviewScroller.ActualHeight,
            PreviewFrame.ActualWidth, PreviewFrame.ActualHeight);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is OverlayConfigViewModel old)
        {
            old.SetActive(false);
            old.PropertyChanged -= OnViewModelChanged;
        }
        if (e.NewValue is OverlayConfigViewModel vm)
        {
            vm.PropertyChanged += OnViewModelChanged;
            if (IsLoaded)
                vm.SetActive(true);
        }
        SectionScroller.ScrollToTop();
    }

    /// <summary>Outra seção aberta começa do topo.</summary>
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlayConfigViewModel.CurrentKey))
            SectionScroller.ScrollToTop();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not OverlayConfigViewModel { IsRecordingHotkey: true } vm)
            return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var pressed = HotkeyBinder.FromWpf(Keyboard.Modifiers, key);
        e.Handled = vm.KeyPressed(pressed, escape: key == Key.Escape, clear: key is Key.Back or Key.Delete)
                    || pressed is null; // Ctrl/Shift/Alt sozinhos: continua esperando, sem mexer na tela
    }
}
