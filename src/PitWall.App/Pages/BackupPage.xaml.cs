using System.Windows;
using System.Windows.Controls;
using PitWall.Settings.Backups;

namespace PitWall.App.Pages;

public partial class BackupPage : UserControl
{
    public BackupPage()
    {
        InitializeComponent();
        // A lista de backups pode ter mudado fora daqui (automático ao fechar, restaurar padrões).
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && DataContext is BackupPageViewModel vm)
                vm.Refresh();
        };
    }

    /// <summary>Arrastar um .pwhud para a área de importar.</summary>
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = PwhudFile(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (PwhudFile(e) is { } path && DataContext is BackupPageViewModel vm)
            vm.LoadImport(path);
        e.Handled = true;
    }

    private static string? PwhudFile(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files
        && files[0].EndsWith(BackupArchive.Extension, StringComparison.OrdinalIgnoreCase)
            ? files[0]
            : null;
}
