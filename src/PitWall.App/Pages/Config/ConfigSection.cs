using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Um item do trilho de seções (docs/02, componente 14; docs/03 §9): título, o resumo numa linha (curto, para caber)
/// e, se há, "N alteradas" no acento. Uma seção aberta por vez: marcar uma desmarca as outras (rádio).
/// </summary>
public sealed partial class ConfigSection : ObservableObject
{
    private readonly Func<string> _summaryOf;
    private readonly Action<ConfigSection> _select;
    private bool _syncing;

    /// <param name="key">A chave da seção em <see cref="PitWall.Settings.OptionSections"/> ("columns", "when", "look").</param>
    /// <param name="titleKey">Chave do título no .resx.</param>
    /// <param name="summary">O resumo no idioma atual (refeito a cada mudança).</param>
    public ConfigSection(string key, string titleKey, Func<string> summary, Action<ConfigSection> select)
    {
        Key = key;
        TitleKey = titleKey;
        _summaryOf = summary;
        _select = select;
    }

    public string Key { get; }
    public string TitleKey { get; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _summary = "";

    /// <summary>"2 alteradas"; vazio sem nada alterado.</summary>
    [ObservableProperty] private string _changed = "";
    [ObservableProperty] private int _changedCount;
    [ObservableProperty] private bool _isSelected;

    /// <summary>O que o leitor de tela diz do item, depois do título: o resumo e o "N alteradas".</summary>
    [ObservableProperty] private string _helpText = "";

    internal void Refresh(int changed)
    {
        var loc = Loc.Instance;
        Title = loc[TitleKey];
        Summary = _summaryOf();
        ChangedCount = changed;
        Changed = ChangedText(changed);
        HelpText = Changed.Length > 0 ? Summary + " · " + Changed : Summary;
    }

    /// <summary>"1 alterada", "3 alteradas"; vazio com zero.</summary>
    public static string ChangedText(int changed) => changed switch
    {
        <= 0 => "",
        1 => Loc.Instance["Cfg.ChangedCountOne"],
        _ => Loc.Instance.Format("Cfg.ChangedCount", changed),
    };

    internal void Sync(bool selected)
    {
        _syncing = true;
        IsSelected = selected;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            _select(this);
    }
}

/// <summary>Um overlay na lista do seletor "Trocar de overlay" da barra.</summary>
public sealed partial class OverlayChoice(string id, Action<string> open) : ObservableObject
{
    public string Id { get; } = id;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _isCurrent;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Open() => open(Id);
}
