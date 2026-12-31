using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace PitWall.App.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is SettingsPageViewModel old)
            old.PropertyChanged -= OnViewModelChanged;
        if (e.NewValue is SettingsPageViewModel vm)
            vm.PropertyChanged += OnViewModelChanged;
        SectionScroller.ScrollToTop();
    }

    /// <summary>Outra seção aberta começa do topo (como nas telas de configurar).</summary>
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsPageViewModel.CurrentKey))
            SectionScroller.ScrollToTop();
    }
}
