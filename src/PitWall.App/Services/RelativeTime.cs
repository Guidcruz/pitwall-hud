using PitWall.UI.Localization;

namespace PitWall.App.Services;

/// <summary>"hoje", "há 2 dias", "há 1 semana", "há 3 meses" (perfis usados há…).</summary>
public static class RelativeTime
{
    public static string Since(DateTime whenUtc, DateTime nowUtc)
    {
        var loc = Loc.Instance;
        var days = (int)Math.Floor((nowUtc - whenUtc).TotalDays);
        return days switch
        {
            < 1 => loc["Time.Today"],
            1 => loc["Time.Yesterday"],
            < 7 => loc.Format("Time.Days", days),
            < 14 => loc["Time.Week"],
            < 30 => loc.Format("Time.Weeks", days / 7),
            < 60 => loc["Time.Month"],
            < 365 => loc.Format("Time.Months", days / 30),
            _ => loc.Format("Time.Years", Math.Max(1, days / 365)),
        };
    }
}
