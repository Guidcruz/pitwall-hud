using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace PitWall.UI.Localization;

/// <summary>
/// Textos da interface (Strings.resx). O XAML liga em <c>Loc.Instance[chave]</c> via <see cref="TrExtension"/>;
/// trocar a cultura avisa todas as ligações e os textos mudam na hora.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly ResourceManager Resources =
        new("PitWall.UI.Localization.Strings", typeof(Loc).Assembly);

    private Loc()
    {
    }

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    public string this[string key] => Get(key);

    public string Get(string key) =>
        Resources.GetString(key, Culture) ?? $"‹{key}›";

    public string Format(string key, params object[] args) =>
        string.Format(Culture, Get(key), args);

    public void SetCulture(CultureInfo culture)
    {
        Culture = culture;
        // Números e datas seguem o idioma escolhido (vírgula decimal em pt/es).
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
    }
}
