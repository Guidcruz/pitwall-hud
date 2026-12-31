using System.Globalization;
using System.Runtime.InteropServices;
using PitWall.Core.Abstractions;
using PitWall.Settings;
using Forms = System.Windows.Forms;

namespace PitWall.App.Services;

/// <summary>Primeiras linhas do relatório de diagnóstico: versão, Windows, telas, desempenho e a conexão com o jogo.</summary>
public static class SystemInfo
{
    public static IReadOnlyList<string> Lines(string appVersion, SettingsService settings, ITelemetryConnector connector)
    {
        var s = settings.Settings;
        var lines = new List<string>
        {
            $"PitWall HUD {appVersion}",
            $"Gerado em {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}",
            $"Windows: {Environment.OSVersion.VersionString} ({RuntimeInformation.OSArchitecture})",
            $".NET: {RuntimeInformation.FrameworkDescription} · processo {RuntimeInformation.ProcessArchitecture}",
            $"Idioma do Windows: {CultureInfo.InstalledUICulture.Name} · do app: {s.Language}",
            $"Processadores: {Environment.ProcessorCount}",
            $"GPU no desenho: {(s.Performance.GpuAcceleration ? "sim" : "não")} · modo econômico: {(s.Performance.LowCpu ? "sim" : "não")} · tabelas: {s.Performance.TableRefreshHz} Hz",
            $"Jogo: {connector.GameName} · {connector.State} · {connector.UpdateRateHz:0} Hz",
            $"Perfis: {settings.Profiles.All().Count} · overlays ligados no ativo: {settings.Profile.EnabledCount} de {OverlayIds.All.Count}",
            "Telas:",
        };
        foreach (var screen in Forms.Screen.AllScreens)
        {
            lines.Add($"  {(screen.Primary ? "principal" : "outra")}: {screen.Bounds.Width}×{screen.Bounds.Height} em ({screen.Bounds.X}, {screen.Bounds.Y})");
        }
        return lines;
    }
}
