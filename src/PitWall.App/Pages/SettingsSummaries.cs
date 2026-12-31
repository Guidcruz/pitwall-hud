using System.Globalization;
using System.IO;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>
/// O resumo de uma linha de cada seção das Configurações, embaixo do título no trilho (docs/03 §2: "Escuro · Laranja ·
/// 1440×810", "Na tela do jogo · agora na Tela 2", "1 de 4 ligados", "Automático · Português", "°C · km/h · L", "10 Hz ·
/// GPU ligada", "2 de 3 ligadas", "Documentos\PitWallHUD"). Só contas e textos, sem WPF: os valores vêm do
/// <see cref="AppSettings"/> e da tela dos overlays, e o idioma é o atual do <see cref="Loc"/>.
/// </summary>
public static class SettingsSummaries
{
    /// <summary>As chaves das 8 seções, na ordem do trilho (docs/03 §2).</summary>
    public const string Appearance = "appearance";
    public const string Screens = "screens";
    public const string Startup = "startup";
    public const string Language = "language";
    public const string Units = "units";
    public const string Performance = "performance";
    public const string Notifications = "notifications";
    public const string Data = "data";

    public static IReadOnlyList<string> Keys { get; } =
        [Appearance, Screens, Startup, Language, Units, Performance, Notifications, Data];

    /// <summary>"Escuro · Laranja · 1440×810".</summary>
    public static string AppearanceOf(AppTheme theme, AccentColor accent, WindowSizePreset size)
    {
        var loc = Loc.Instance;
        var (w, h) = WindowSizes.Of(size);
        return $"{loc["Theme." + theme]} · {loc["Accent." + accent]} · {w.ToString(CultureInfo.InvariantCulture)}×{h.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// A tela dos overlays: "Na tela do jogo · agora na Tela 2" (a tela que vale agora: a do jogo ou, com ele fechado, a
    /// principal), "Tela 3 · 1920×1080" (a escolhida) ou "Tela escolhida desconectada".
    /// </summary>
    /// <param name="chosen">"Tela 3 · 1920×1080", o nome da tela escolhida (só no modo de uma tela).</param>
    public static string ScreenOf(OverlayScreenMode mode, bool chosenMissing, int targetNumber, string chosen)
    {
        var loc = Loc.Instance;
        if (mode == OverlayScreenMode.Game)
            return targetNumber > 0 ? loc.Format("Screen.SumGame", targetNumber) : loc["Screen.Game"];
        return chosenMissing || chosen.Length == 0 ? loc["Screen.Missing"] : chosen;
    }

    /// <summary>"1 de 4 ligados": iniciar com o Windows, minimizado, fechar para a bandeja e esconder sem jogo.</summary>
    public static string StartupOf(StartupSettings startup) => Loc.Instance.Format("Settings.OnCount",
        new[] { startup.StartWithWindows, startup.StartMinimized, startup.CloseToTray, startup.HideWhenNoGame }.Count(x => x), 4);

    /// <summary>"Automático · Português" (o idioma que vale, pelo Windows) ou só "English" quando foi escolhido.</summary>
    public static string LanguageOf(AppLanguage language, CultureInfo resolved)
    {
        var name = LanguageName(resolved);
        return language == AppLanguage.Auto ? $"{Loc.Instance["Lang.Auto"]} · {name}" : name;
    }

    /// <summary>"°C · km/h · L".</summary>
    public static string UnitsOf(UnitSettings units) =>
        $"{Core.Formatting.Units.Symbol(units.Temperature)} · {Core.Formatting.Units.Symbol(units.Speed)} · {Core.Formatting.Units.Symbol(units.Fuel)}";

    /// <summary>"10 Hz · GPU ligada", com "· econômico" no modo econômico (as tabelas a 5 Hz no máximo).</summary>
    public static string PerformanceOf(PerformanceSettings performance)
    {
        var loc = Loc.Instance;
        var text = $"{performance.TableRefreshHz.ToString(CultureInfo.InvariantCulture)} Hz · " +
                   loc[performance.GpuAcceleration ? "Settings.Sum.GpuOn" : "Settings.Sum.GpuOff"];
        return performance.LowCpu ? text + " · " + loc["Settings.LowCpuShort"] : text;
    }

    /// <summary>"1 de 2 ligadas": atualizações e backup criado.</summary>
    public static string NotificationsOf(NotificationSettings notifications) => Loc.Instance.Format("Settings.NotifyCount",
        (notifications.Updates ? 1 : 0) + (notifications.BackupCreated ? 1 : 0), 2);

    /// <summary>
    /// A pasta de dados pelas duas últimas partes do caminho de verdade: "Documentos\PitWallHUD" (com a pasta Documentos do
    /// Windows, também redirecionada), "Documents\PitWallHUD" num Windows em inglês; um caminho curto vai inteiro.
    /// </summary>
    public static string DataOf(string root)
    {
        var trimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        var parent = Path.GetDirectoryName(trimmed);
        var parentName = string.IsNullOrEmpty(parent) ? "" : Path.GetFileName(parent);
        if (name.Length == 0)
            return trimmed;
        return parentName.Length == 0 ? trimmed : parentName + Path.DirectorySeparatorChar + name;
    }

    /// <summary>
    /// O nome do idioma nele mesmo ("Português", "English", "Español"), em qualquer idioma do app, como nas pílulas de
    /// Idioma e região.
    /// </summary>
    public static string LanguageName(CultureInfo culture) => Loc.Instance[culture.TwoLetterISOLanguageName switch
    {
        "pt" => "Lang.Portuguese",
        "es" => "Lang.Spanish",
        _ => "Lang.English",
    }];
}
