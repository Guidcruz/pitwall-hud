using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.App.Services;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Uma seção da tela genérica (docs/03 §9): as linhas dela e o resumo do trilho. Uma linha pode valer só às vezes (no
/// Mapa, as opções da visão escolhida): <see cref="VisibleRows"/> tem só as que valem agora.
/// </summary>
public sealed class ConfigGroup
{
    private readonly Func<object, bool>? _visible;

    /// <param name="key">A chave da seção em <see cref="OptionSections"/>; "look" = o que for visual do overlay, depois da
    /// opacidade e da escala comuns.</param>
    /// <param name="visible">Quais linhas aparecem agora; nulo = todas.</param>
    public ConfigGroup(string key, string titleKey, IReadOnlyList<object> rows, Func<string>? summary = null,
        Func<object, bool>? visible = null)
    {
        Key = key;
        TitleKey = titleKey;
        Rows = rows;
        Summary = summary ?? (() => "");
        _visible = visible;
        foreach (var row in rows)
            VisibleRows.Add(row);
    }

    public string Key { get; }
    public string TitleKey { get; }
    public IReadOnlyList<object> Rows { get; }
    public Func<string> Summary { get; }

    /// <summary>As linhas que valem agora, na ordem; refeita só quando muda (a lista não pisca).</summary>
    public ObservableCollection<object> VisibleRows { get; } = new();

    public void RefreshVisible()
    {
        if (_visible is null)
            return;
        var now = Rows.Where(_visible).ToList();
        if (VisibleRows.SequenceEqual(now))
            return;
        VisibleRows.Clear();
        foreach (var row in now)
            VisibleRows.Add(row);
    }
}

/// <summary>Rótulo e descrição em cima, pílulas embaixo (com o "alterada" ao lado do rótulo, L.24).</summary>
public sealed partial class PillRow : ObservableObject, IChangeLine
{
    private readonly string _labelKey;
    private readonly string? _descriptionKey;
    private readonly Action _sync;
    private readonly Func<string>? _describe;

    private PillRow(string labelKey, string? descriptionKey, IReadOnlyList<ChoiceOption> options, Action sync,
        Func<string>? describe, string? line)
    {
        _labelKey = labelKey;
        _descriptionKey = descriptionKey;
        _sync = sync;
        _describe = describe;
        Options = options;
        Line = line;
    }

    public IReadOnlyList<ChoiceOption> Options { get; }
    public string? Line { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isChanged;

    /// <param name="options">Valor e chave de texto (ou o próprio texto, como "90%" e "±1 s").</param>
    /// <param name="describe">Descrição que depende do momento (ex.: a pista aberta agora), no lugar da chave fixa.</param>
    /// <param name="enabled">Quais pílulas dá para escolher agora; nulo = todas.</param>
    /// <param name="line">A linha do "alterada" (<see cref="IChangeLine"/>); nula, a linha não conta.</param>
    public static PillRow Of<T>(string labelKey, string? descriptionKey, IEnumerable<(T Value, string LabelKeyOrText)> options,
        Func<T> get, Action<T> set, Func<string, string>? label = null, Func<string>? describe = null,
        Func<T, bool>? enabled = null, string? line = null) where T : notnull
    {
        var group = new ChoiceGroup<T>(options, get, set, label ?? GenericConfigViewModel.Text, enabled);
        return new PillRow(labelKey, descriptionKey, group.Options, group.Sync, describe, line);
    }

    public void Refresh()
    {
        _sync();
        Label = Loc.Instance[_labelKey];
        Description = _describe?.Invoke() ?? (_descriptionKey is null ? "" : Loc.Instance[_descriptionKey]);
    }
}

/// <summary>Linha só de leitura: rótulo à esquerda, valor à direita.</summary>
public sealed partial class InfoRow(string labelKey, Func<string> value) : ObservableObject
{
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _value = "";

    public void Refresh()
    {
        Label = Loc.Instance[labelKey];
        Value = value();
    }
}

/// <summary>Um subtítulo dentro da seção ("OPÇÕES DE PRÓXIMAS CURVAS"), com o texto que depende do momento.</summary>
public sealed partial class HeadingRow(Func<string> text) : ObservableObject
{
    [ObservableProperty] private string _text = "";

    public void Refresh() => Text = text();
}

/// <summary>Uma nota com destaque ("**Guardadas para a Pista inteira:** …"); vazia, não aparece.</summary>
public sealed partial class NoteRow(Func<string> text) : ObservableObject
{
    [ObservableProperty] private string _text = "";

    public void Refresh() => Text = text();
}

/// <summary>
/// Tela de configuração no modelo genérico (Inputs, Sessão e clima, Delta, Radar, Mapa, Setores): seções com itens "?"
/// (<see cref="OptionEntry"/>), pílulas (<see cref="PillRow"/>), chaves (<see cref="SwitchEntry"/>) e linhas de
/// informação. Cada overlay só descreve as seções; os textos seguem as chaves "{prefixo}Item.{chave}" (+ .Sample/.Desc) e
/// "{prefixo}{chave}" (+ .Desc) e os cenários "{prefixo}Scenario.{chave}".
/// </summary>
public abstract partial class GenericConfigViewModel : OverlayConfigViewModel
{
    private readonly Dictionary<string, ConfigGroup> _groups = new();

    protected GenericConfigViewModel(string id, string prefix, SettingsService settings, OverlayManager overlays,
        Action back, PreviewScene scene)
        : base(id, settings, overlays, back, scene)
    {
        Prefix = prefix;
    }

    public string Prefix { get; }

    /// <summary>As linhas da seção aberta (vazia em "Quando aparece", que é igual nos 9 e fica na página).</summary>
    public ConfigGroup? CurrentGroup => _groups.GetValueOrDefault(CurrentKey);

    /// <summary>
    /// As seções particulares, na ordem da tela, e a parte própria da Aparência (chave "look": entra depois da opacidade e
    /// da escala comuns; o resumo da Aparência é o comum).
    /// </summary>
    protected void SetGroups(IEnumerable<ConfigGroup> groups)
    {
        var list = groups.ToList();
        foreach (var group in list)
        {
            _groups[group.Key] = group;
            Help(group.Rows.OfType<OptionEntry>());
            Lines(group.Rows);
        }
        SetSections(list.Where(g => g.Key != OptionSections.Look)
            .Select(g => (g.Key, g.TitleKey, g.Summary))
            .ToArray());
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(CurrentKey))
            OnPropertyChanged(nameof(CurrentGroup));
    }

    /// <summary>Cenários da prévia pelas chaves; o rótulo e a descrição vêm de "{prefixo}Scenario.{chave}".</summary>
    protected void SetScenarios(IReadOnlyList<string> keys, Func<string, PreviewScene> scene) =>
        SetScenarios(keys.Select(k => (k, $"{Prefix}Scenario.{k}", (Func<PreviewScene>)(() => scene(k)))).ToList());

    protected override void Refresh()
    {
        var loc = Loc.Instance;
        foreach (var group in _groups.Values)
        {
            foreach (var row in group.Rows)
            {
                switch (row)
                {
                    case OptionEntry item:
                        item.Sync();
                        item.Label = loc[$"{Prefix}Item.{item.Key}"];
                        item.Sample = loc[$"{Prefix}Item.{item.Key}.Sample"];
                        item.Description = item.Describe?.Invoke() ?? loc[$"{Prefix}Item.{item.Key}.Desc"];
                        break;
                    case SwitchEntry w:
                        w.Sync();
                        w.Label = loc[Prefix + w.Key];
                        w.Description = loc[$"{Prefix}{w.Key}.Desc"];
                        break;
                    case PillRow pills:
                        pills.Refresh();
                        break;
                    case InfoRow info:
                        info.Refresh();
                        break;
                    case HeadingRow heading:
                        heading.Refresh();
                        break;
                    case NoteRow note:
                        note.Refresh();
                        break;
                    case IRefreshRow custom:
                        custom.Refresh();
                        break;
                }
            }
            group.RefreshVisible();
        }
        PreviewCaption = "";
        ScenarioDescription = CurrentScenario is { } key ? loc[$"{Prefix}Scenario.{key}.Desc"] : "";
    }

    /// <summary>"{0} de {1} ligados" para os itens de uma seção.</summary>
    protected static string ActiveItems(IEnumerable<OptionEntry> items)
    {
        var list = items.ToList();
        return Loc.Instance.Format("Settings.OnCount", list.Count(i => i.IsChecked), list.Count);
    }

    /// <summary>Texto de uma pílula: chave de recurso ("Inp.Cfg.Thin") ou o próprio texto ("90%", "±1 s").</summary>
    public static string Text(string keyOrText) =>
        keyOrText.Length > 0 && char.IsLetter(keyOrText[0]) && keyOrText.Contains('.') && !keyOrText.Contains(' ')
            ? Loc.Instance[keyOrText]
            : keyOrText;
}

/// <summary>Uma linha própria de um overlay (os cartões da Visão do Mapa) que se atualiza com as outras.</summary>
public interface IRefreshRow
{
    void Refresh();
}
