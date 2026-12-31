using System.IO;
using PitWall.Settings;
using Serilog;

namespace PitWall.App.Logging;

/// <summary>Log em arquivo em Documents\PitWallHUD\logs (um arquivo por dia, últimos 14).</summary>
internal static class AppLog
{
    private const string Template =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

    public static void Initialize(AppPaths paths)
    {
        Directory.CreateDirectory(paths.Logs);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(paths.Logs, "pitwall-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                outputTemplate: Template)
            .CreateLogger();
    }
}
