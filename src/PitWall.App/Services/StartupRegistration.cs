using Microsoft.Win32;

namespace PitWall.App.Services;

/// <summary>"Iniciar com o Windows" (Configurações › Inicialização): entrada em HKCU\…\Run, só do usuário atual.</summary>
public static class StartupRegistration
{
    public const string AutostartArgument = "--autostart";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PitWallHUD";

    /// <summary>Linha de comando gravada: o caminho entre aspas e o argumento que diz "foi o Windows que abriu".</summary>
    public static string CommandLine(string exePath) => $"\"{exePath}\" {AutostartArgument}";

    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && Environment.ProcessPath is { } exe)
            key.SetValue(ValueName, CommandLine(exe));
        else if (key.GetValue(ValueName) is not null)
            key.DeleteValue(ValueName);
    }
}
