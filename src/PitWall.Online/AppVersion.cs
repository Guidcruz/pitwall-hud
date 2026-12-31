using System.Globalization;

namespace PitWall.Online;

/// <summary>
/// Versão do app e das tags das releases: <c>0.2.0</c>, <c>v0.2.0</c>, <c>0.3.0-beta.1</c> (SemVer 2; o que vem depois
/// de "+" é ignorado). Uma versão beta vem antes da final com o mesmo número.
/// </summary>
public sealed record AppVersion(int Major, int Minor, int Patch, string Prerelease = "") : IComparable<AppVersion>
{
    public bool IsPrerelease => Prerelease.Length > 0;

    public static bool TryParse(string? text, out AppVersion version)
    {
        version = new AppVersion(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
            return false;
        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
            value = value[1..];
        var plus = value.IndexOf('+');
        if (plus >= 0)
            value = value[..plus];
        var dash = value.IndexOf('-');
        var core = dash >= 0 ? value[..dash] : value;
        var pre = dash >= 0 ? value[(dash + 1)..] : "";
        if (dash >= 0 && (pre.Length == 0 || pre.Split('.').Any(p => p.Length == 0)))
            return false;

        var parts = core.Split('.');
        if (parts.Length is < 2 or > 3)
            return false;
        var numbers = new int[3];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        }
        version = new AppVersion(numbers[0], numbers[1], numbers[2], pre);
        return true;
    }

    public static AppVersion Parse(string text) =>
        TryParse(text, out var version) ? version : throw new FormatException($"Versão inválida: {text}");

    public int CompareTo(AppVersion? other)
    {
        if (other is null)
            return 1;
        var core = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (core != 0)
            return core;
        if (IsPrerelease != other.IsPrerelease)
            return IsPrerelease ? -1 : 1;
        return ComparePrerelease(Prerelease, other.Prerelease);
    }

    public static bool operator >(AppVersion a, AppVersion b) => a.CompareTo(b) > 0;

    public static bool operator <(AppVersion a, AppVersion b) => a.CompareTo(b) < 0;

    public static bool operator >=(AppVersion a, AppVersion b) => a.CompareTo(b) >= 0;

    public static bool operator <=(AppVersion a, AppVersion b) => a.CompareTo(b) <= 0;

    public override string ToString() => IsPrerelease ? $"{Major}.{Minor}.{Patch}-{Prerelease}" : $"{Major}.{Minor}.{Patch}";

    /// <summary>SemVer §11: parte a parte; número vem antes de texto; com tudo igual, a lista menor vem antes.</summary>
    private static int ComparePrerelease(string a, string b)
    {
        var x = a.Split('.');
        var y = b.Split('.');
        for (var i = 0; i < Math.Min(x.Length, y.Length); i++)
        {
            var xNumber = int.TryParse(x[i], NumberStyles.None, CultureInfo.InvariantCulture, out var xn);
            var yNumber = int.TryParse(y[i], NumberStyles.None, CultureInfo.InvariantCulture, out var yn);
            var result = (xNumber, yNumber) switch
            {
                (true, true) => xn.CompareTo(yn),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(x[i], y[i]),
            };
            if (result != 0)
                return result;
        }
        return x.Length.CompareTo(y.Length);
    }
}
