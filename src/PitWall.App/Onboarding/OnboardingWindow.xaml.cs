using System.ComponentModel;
using System.Windows;
using PitWall.UI.Theme;

namespace PitWall.App.Onboarding;

public partial class OnboardingWindow : Window
{
    public OnboardingWindow()
    {
        InitializeComponent();
        TitleBar.Follow(this);
    }

    /// <summary>A janela já está fechando (pelo X): não dá para chamar Close de novo.</summary>
    public bool IsClosing { get; private set; }

    /// <summary>Fechar no X vale como concluir (a introdução não volta sozinha; dá para rever pela Ajuda).</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        IsClosing = true;
        (DataContext as OnboardingViewModel)?.Close();
        base.OnClosing(e);
    }
}
