using System.Windows;

namespace PitWall.App.Diagnostics;

public partial class TelemetryDebugWindow : Window
{
    public TelemetryDebugWindow(TelemetryDebugViewModel viewModel)
    {
        InitializeComponent();
        UI.Theme.TitleBar.Follow(this);
        DataContext = viewModel;
        Closed += (_, _) => viewModel.Dispose();
        StateChanged += (_, _) => viewModel.Paused = WindowState == WindowState.Minimized;
    }
}
