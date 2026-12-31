using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.Settings;

namespace PitWall.App.Pages.Config;

/// <summary>Uma pílula de um grupo de escolha (formato, posição, escala…).</summary>
public sealed partial class ChoiceOption : ObservableObject
{
    private readonly Action _select;
    private bool _syncing;

    public ChoiceOption(object value, string label, Action select, bool enabled = true)
    {
        Value = value;
        _label = label;
        _select = select;
        _isEnabled = enabled;
    }

    public object Value { get; }

    [ObservableProperty] private string _label;
    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private bool _isSelected;

    public void Sync(bool selected)
    {
        _syncing = true;
        IsSelected = selected;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            _select();
    }
}

/// <summary>Grupo de pílulas ligado a um valor da configuração.</summary>
public sealed class ChoiceGroup<T> where T : notnull
{
    private readonly Func<T> _get;
    private readonly Func<T, bool>? _enabled;

    public ChoiceGroup(IEnumerable<(T Value, string LabelKeyOrText)> options, Func<T> get, Action<T> set,
        Func<string, string> label, Func<T, bool>? enabled = null)
    {
        _get = get;
        _enabled = enabled;
        // Depois de gravar, o próprio grupo desmarca as outras pílulas (e volta atrás se a escolha foi recusada); não
        // depende de a tela chamar Sync — a introdução não chamava e ficava tudo marcado.
        Options = options
            .Select(o => new ChoiceOption(o.Value, label(o.LabelKeyOrText), () =>
            {
                set(o.Value);
                Sync();
            }, enabled?.Invoke(o.Value) ?? true))
            .ToList();
        _labelKeys = options.Select(o => o.LabelKeyOrText).ToArray();
        _translate = label;
        Sync();
    }

    private readonly string[] _labelKeys;
    private readonly Func<string, string> _translate;

    public IReadOnlyList<ChoiceOption> Options { get; }

    public void Sync()
    {
        var current = _get();
        for (var i = 0; i < Options.Count; i++)
        {
            Options[i].Label = _translate(_labelKeys[i]);
            // Pode mudar com o tempo: a condição é lida de novo a cada Sync.
            if (_enabled is not null)
                Options[i].IsEnabled = _enabled((T)Options[i].Value);
            Options[i].Sync(EqualityComparer<T>.Default.Equals((T)Options[i].Value, current));
        }
    }
}

/// <summary>
/// Uma linha da tela de configurar com o "alterada" (docs/03 §9, L.24): <see cref="Line"/> é a chave da linha em
/// <see cref="PitWall.Settings.OptionSections.LineOf"/> ("standings.columns.flag"); nula, a linha não é uma opção que conta
/// (por exemplo, a parada obrigatória por série).
/// </summary>
public interface IChangeLine
{
    string? Line { get; }
    bool IsChanged { get; set; }
}

/// <summary>
/// A chave da linha de um item de caixa (as colunas, os itens exibidos) a partir do próprio registro: muda o item num
/// registro novo e vê qual propriedade do JSON mudou ("inputs.items.throttle"). Roda uma vez, ao montar a tela; assim o
/// nome no JSON não é escrito duas vezes à mão.
/// </summary>
public static class LineKeys
{
    public static string Of<T>(string prefix, Func<T, bool> get, Func<T, bool, T> set) where T : new()
    {
        var probe = new T();
        var before = System.Text.Json.JsonSerializer.SerializeToNode(probe, JsonStore.Options)!.AsObject();
        var after = System.Text.Json.JsonSerializer.SerializeToNode(set(probe, !get(probe)), JsonStore.Options)!.AsObject();
        var name = before.Select(p => p.Key).Single(k => !System.Text.Json.Nodes.JsonNode.DeepEquals(before[k], after[k]));
        return prefix + "." + name;
    }
}

/// <summary>
/// As linhas alteradas do overlay, para o XAML das linhas que não são de uma lista: <c>{Binding Changes[standings.mode]}</c>
/// (L.24). Avisa a tela só quando o conjunto muda.
/// </summary>
public sealed class ChangeSet : ObservableObject
{
    private HashSet<string> _lines = new(StringComparer.Ordinal);

    public bool this[string line] => _lines.Contains(line);

    public void Update(IReadOnlySet<string> lines)
    {
        if (_lines.SetEquals(lines))
            return;
        _lines = new HashSet<string>(lines, StringComparer.Ordinal);
        OnPropertyChanged("Item[]");
    }
}

/// <summary>
/// Item com caixa + "?" (docs/02 §Componentes 2), com o botão de formato opcional na mesma linha (L.24: antes, pílulas
/// embaixo do item ligado). O botão mostra o formato escolhido e abre a lista; só troca com o item ligado.
/// </summary>
public sealed partial class OptionEntry : ObservableObject, IChangeLine
{
    private readonly Func<bool> _get;
    private readonly Action<bool> _set;
    private readonly Func<bool>? _enabled;
    private bool _syncing;

    /// <param name="enabled">Quando dá para marcar (o "?" continua abrindo); nulo = sempre.</param>
    /// <param name="describe">Texto do "?" que depende do momento; nulo (ou devolvendo nulo) = a chave fixa.</param>
    /// <param name="line">A linha do "alterada" (<see cref="IChangeLine"/>); nula, a linha não conta.</param>
    public OptionEntry(string key, Func<bool> get, Action<bool> set,
        IReadOnlyList<ChoiceOption>? formats = null, Func<bool>? enabled = null, Func<string?>? describe = null,
        string? line = null)
    {
        Key = key;
        _get = get;
        _set = set;
        _enabled = enabled;
        Describe = describe;
        Line = line;
        Formats = formats ?? [];
        foreach (var format in Formats)
            format.PropertyChanged += OnFormatChanged;
        Sync();
        FormatLabel = Formats.FirstOrDefault(f => f.IsSelected)?.Label ?? "";
    }

    public string Key { get; }
    public string? Line { get; }
    public IReadOnlyList<ChoiceOption> Formats { get; }
    public bool HasFormats => Formats.Count > 0;
    public Func<string?>? Describe { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _sample = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isChecked;
    [ObservableProperty] private bool _isHelpOpen;
    [ObservableProperty] private bool _canChange = true;
    [ObservableProperty] private bool _isChanged;

    /// <summary>O formato escolhido, no botão da linha ("Código", "296 GT3").</summary>
    [ObservableProperty] private string _formatLabel = "";

    /// <summary>O nome do botão para o leitor de tela: "Formato de Bandeira / país: Código".</summary>
    [ObservableProperty] private string _formatName = "";

    /// <summary>A lista dos formatos aberta.</summary>
    [ObservableProperty] private bool _isFormatOpen;

    public void Sync()
    {
        _syncing = true;
        IsChecked = _get();
        CanChange = _enabled?.Invoke() ?? true;
        _syncing = false;
    }

    partial void OnIsCheckedChanged(bool value)
    {
        if (!_syncing)
            _set(value);
    }

    partial void OnLabelChanged(string value) => RefreshFormatName();

    partial void OnFormatLabelChanged(string value) => RefreshFormatName();

    private void RefreshFormatName() =>
        FormatName = HasFormats ? PitWall.UI.Localization.Loc.Instance.Format("Cfg.FormatOf", Label, FormatLabel) : "";

    /// <summary>Um formato escolhido na lista: o botão mostra o novo e a lista fecha.</summary>
    private void OnFormatChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ChoiceOption.IsSelected) or nameof(ChoiceOption.Label)))
            return;
        FormatLabel = Formats.FirstOrDefault(f => f.IsSelected)?.Label ?? "";
        if (e.PropertyName == nameof(ChoiceOption.IsSelected) && sender is ChoiceOption { IsSelected: true })
            IsFormatOpen = false;
    }
}

/// <summary>Chave liga/desliga numa linha com descrição.</summary>
public sealed partial class SwitchEntry : ObservableObject, IChangeLine
{
    private readonly Func<bool> _get;
    private readonly Action<bool> _set;
    private readonly Func<bool>? _enabled;
    private bool _syncing;

    /// <param name="enabled">Quando dá para mexer (ex.: só com uma sessão aberta); nulo = sempre.</param>
    /// <param name="line">A linha do "alterada" (<see cref="IChangeLine"/>); nula, a linha não conta.</param>
    public SwitchEntry(string key, Func<bool> get, Action<bool> set, Func<bool>? enabled = null, string? line = null)
    {
        Key = key;
        _get = get;
        _set = set;
        _enabled = enabled;
        Line = line;
        Sync();
    }

    public string Key { get; }
    public string? Line { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _canChange;
    [ObservableProperty] private bool _isChanged;

    public void Sync()
    {
        _syncing = true;
        IsOn = _get();
        CanChange = _enabled?.Invoke() ?? true;
        _syncing = false;
    }

    partial void OnIsOnChanged(bool value)
    {
        if (!_syncing)
            _set(value);
    }
}

/// <summary>Uma linha que se move com setas (ordem das colunas, itens de informação).</summary>
public sealed partial class OrderRow : ObservableObject
{
    private readonly Action<string, string>? _moveTo;

    /// <param name="moveTo">Arrastar e soltar (<see cref="DragReorder"/>): leva a linha de chave 1 para o lugar da de chave 2.</param>
    public OrderRow(string key, Action<string, int> move, Action<string, string>? moveTo = null, object? owner = null)
    {
        Key = key;
        _moveTo = moveTo;
        Owner = owner;
        MoveUpCommand = new RelayCommand(() => move(key, -1), () => CanMoveUp);
        MoveDownCommand = new RelayCommand(() => move(key, +1), () => CanMoveDown);
    }

    public string Key { get; }

    /// <summary>O editor que criou a linha: só dá para soltar numa linha do mesmo editor.</summary>
    public object? Owner { get; }

    public bool CanDrop(OrderRow source) =>
        _moveTo is not null && !ReferenceEquals(source, this) && ReferenceEquals(source.Owner, Owner);

    /// <summary>A linha arrastada fica no lugar desta.</summary>
    public void Drop(OrderRow source)
    {
        if (CanDrop(source))
            _moveTo!(source.Key, Key);
    }
    public RelayCommand MoveUpCommand { get; }
    public RelayCommand MoveDownCommand { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private int _number;
    [ObservableProperty] private bool _canMoveUp;
    [ObservableProperty] private bool _canMoveDown;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasChoices))] private IReadOnlyList<ChoiceOption> _choices = [];

    /// <summary>Só as linhas de Informações têm Topo / Rodapé / Ocultar; as de colunas não mostram a caixa vazia.</summary>
    public bool HasChoices => Choices.Count > 0;

    partial void OnCanMoveUpChanged(bool value) => MoveUpCommand.NotifyCanExecuteChanged();

    partial void OnCanMoveDownChanged(bool value) => MoveDownCommand.NotifyCanExecuteChanged();
}

/// <summary>Uma situação da prévia (pílulas acima da prévia ao vivo).</summary>
public sealed partial class ScenarioOption(string key, Action<string> select) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
            select(Key);
    }
}

public static class Collections
{
    /// <summary>Troca o conteúdo da coleção só se a sequência de chaves mudou (evita refazer a lista inteira).</summary>
    public static void SyncKeys<T>(ObservableCollection<T> target, IReadOnlyList<string> keys, Func<T, string> keyOf,
        Func<string, T> create)
    {
        if (target.Select(keyOf).SequenceEqual(keys))
            return;
        var existing = target.ToDictionary(keyOf);
        target.Clear();
        foreach (var key in keys)
            target.Add(existing.TryGetValue(key, out var item) ? item : create(key));
    }
}
