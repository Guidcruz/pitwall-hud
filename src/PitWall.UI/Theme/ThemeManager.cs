using System.Windows;
using PitWall.Settings;

namespace PitWall.UI.Theme;

/// <summary>
/// Monta os recursos do tema (gerados de design/tokens.json) e troca tema claro/escuro e cor de destaque em tempo real.
/// As telas usam <c>DynamicResource</c> para as cores que mudam (Bg, Surface*, Text*, AppAcc*).
/// </summary>
/// <remarks>
/// São três dicionários que trocam: o do tema (<c>Themes/</c>), o do acento (<c>Accents/</c>, as chaves <c>Acc*</c>, iguais nos
/// dois temas porque os overlays também as usam, sobre o jogo) e o do acento da interface do app, por tema e acento
/// (<c>AppAccents/{tema}/{acento}</c>, as chaves <c>AppAcc*</c>; rodada "tema claro", docs/02 §Cor de destaque).
/// </remarks>
public static class ThemeManager
{
    private const string Base = "pack://application:,,,/PitWall.UI;component/Theme/";

    private static ResourceDictionary? _root;
    private static ResourceDictionary? _themeDictionary;
    private static ResourceDictionary? _accentDictionary;
    private static ResourceDictionary? _appAccentDictionary;

    public static AppTheme Theme { get; private set; }
    public static AccentColor Accent { get; private set; }

    public static event EventHandler? Changed;

    public static void Initialize(ResourceDictionary root, AppTheme theme, AccentColor accent)
    {
        _root = root;
        Theme = theme;
        Accent = accent;
        _themeDictionary = Load(ThemePath(theme));
        _accentDictionary = Load(AccentPath(accent));
        _appAccentDictionary = Load(AppAccentPath(theme, accent));

        // Styles.xaml já inclui Colors, Sizes e Fonts (recursos fixos).
        root.MergedDictionaries.Add(Load("Styles.xaml"));
        root.MergedDictionaries.Add(_themeDictionary);
        root.MergedDictionaries.Add(_accentDictionary);
        root.MergedDictionaries.Add(_appAccentDictionary);
    }

    public static void SetTheme(AppTheme theme)
    {
        if (theme == Theme) return;
        _themeDictionary = Replace(_themeDictionary, Load(ThemePath(theme)));
        _appAccentDictionary = Replace(_appAccentDictionary, Load(AppAccentPath(theme, Accent)));
        Theme = theme;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static void SetAccent(AccentColor accent)
    {
        if (accent == Accent) return;
        _accentDictionary = Replace(_accentDictionary, Load(AccentPath(accent)));
        _appAccentDictionary = Replace(_appAccentDictionary, Load(AppAccentPath(Theme, accent)));
        Accent = accent;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>O dicionário do tema, para os testes montarem uma tela num tema sem trocar o do app.</summary>
    public static Uri ThemeUri(AppTheme theme) => new(Base + ThemePath(theme), UriKind.Absolute);

    /// <summary>O dicionário do acento da interface do app num tema (as chaves <c>AppAcc*</c>).</summary>
    public static Uri AppAccentUri(AppTheme theme, AccentColor accent) =>
        new(Base + AppAccentPath(theme, accent), UriKind.Absolute);

    private static string ThemePath(AppTheme theme) => $"Themes/{theme}.xaml";

    private static string AccentPath(AccentColor accent) => $"Accents/{accent}.xaml";

    private static string AppAccentPath(AppTheme theme, AccentColor accent) => $"AppAccents/{theme}/{accent}.xaml";

    private static ResourceDictionary Replace(ResourceDictionary? current, ResourceDictionary next)
    {
        if (_root is null || current is null)
            throw new InvalidOperationException("ThemeManager.Initialize must be called first.");
        var index = _root.MergedDictionaries.IndexOf(current);
        _root.MergedDictionaries[index] = next;
        return next;
    }

    private static ResourceDictionary Load(string relative) =>
        new() { Source = new Uri(Base + relative, UriKind.Absolute) };
}
