using System.Windows;
using System.Windows.Threading;
using PitWall.Settings;
using PitWall.UI.Theme;

namespace PitWall.App.Tests;

/// <summary>
/// Uma thread STA com um <see cref="Application"/> e o tema do app (Styles, cores, fontes, medidas), para medir uma tela
/// do gerenciador sem abrir janela nenhuma: o controle é medido e arrumado fora da tela (Measure/Arrange), sem HWND.
/// Uma por processo de teste (o WPF só aceita um Application), criada no primeiro uso.
/// </summary>
internal static class WpfHost
{
    private static readonly Lazy<Dispatcher> Ui = new(Start, LazyThreadSafetyMode.ExecutionAndPublication);

    public static T Run<T>(Func<T> body) => Ui.Value.Invoke(body);

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        Exception? error = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                ThemeManager.Initialize(app.Resources, AppTheme.Dark, AccentColor.Amber);
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception ex)
            {
                error = ex;
            }
            ready.Set();
            if (error is null)
                Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "WpfHost",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        if (error is not null)
            throw new InvalidOperationException("O tema do app não carregou fora da janela", error);
        return dispatcher!;
    }
}
