using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// "Ordem das colunas" (docs/04 §1 e §2): lista só as colunas ligadas, com setas; chips com a ordem final;
/// "Restaurar ordem padrão". A ordem gravada guarda todas as chaves (as desligadas mantêm o lugar).
/// </summary>
public sealed partial class ColumnOrderEditor : ObservableObject
{
    private readonly IReadOnlyList<string> _defaultOrder;
    private readonly Func<IReadOnlyList<string>> _get;
    private readonly Action<IReadOnlyList<string>> _set;
    private readonly Func<string, bool> _visible;
    private readonly string _labelPrefix;
    private readonly string _headPrefix;
    private readonly int _firstNumber;

    /// <param name="firstNumber">Número da primeira coluna da lista (a anterior é fixa, ex.: "Cl").</param>
    public ColumnOrderEditor(IReadOnlyList<string> defaultOrder, Func<IReadOnlyList<string>> get, Action<IReadOnlyList<string>> set,
        Func<string, bool> visible, string labelPrefix, string headPrefix, int firstNumber)
    {
        _defaultOrder = defaultOrder;
        _get = get;
        _set = set;
        _visible = visible;
        _labelPrefix = labelPrefix;
        _headPrefix = headPrefix;
        _firstNumber = firstNumber;
    }

    public ObservableCollection<OrderRow> Rows { get; } = new();
    public ObservableCollection<string> Chips { get; } = new();

    [ObservableProperty] private bool _isCustom;
    [ObservableProperty] private int _visibleCount;

    public void Reset() => _set(_defaultOrder);

    public void Refresh()
    {
        var loc = Loc.Instance;
        var visible = Visible();
        Collections.SyncKeys(Rows, visible, r => r.Key, k => new OrderRow(k, Move, MoveTo, this));
        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            row.Number = i + _firstNumber;
            row.Label = loc[_labelPrefix + row.Key];
            row.Detail = loc[_headPrefix + row.Key];
            row.CanMoveUp = i > 0;
            row.CanMoveDown = i < Rows.Count - 1;
        }
        var chips = visible.Select(k => loc[_headPrefix + k]).ToList();
        if (!Chips.SequenceEqual(chips))
        {
            Chips.Clear();
            foreach (var chip in chips)
                Chips.Add(chip);
        }
        IsCustom = !Normalized().SequenceEqual(_defaultOrder);
        VisibleCount = visible.Count;
    }

    /// <summary>A ordem gravada, sem chaves desconhecidas, com as que faltam no fim (como os overlays fazem).</summary>
    private List<string> Normalized()
    {
        var saved = _get();
        return saved.Where(_defaultOrder.Contains).Distinct()
            .Concat(_defaultOrder.Where(k => !saved.Contains(k)))
            .ToList();
    }

    private List<string> Visible() => Normalized().Where(_visible).ToList();

    private void Move(string key, int delta)
    {
        var visible = Visible();
        var i = visible.IndexOf(key);
        var j = i + delta;
        if (i < 0 || j < 0 || j >= visible.Count)
            return;
        var full = Normalized();
        var a = full.IndexOf(key);
        var b = full.IndexOf(visible[j]);
        (full[a], full[b]) = (full[b], full[a]);
        _set(full);
    }

    /// <summary>
    /// Arrastar: <paramref name="key"/> vai para o lugar de <paramref name="target"/> (logo depois dele ao descer, logo
    /// antes ao subir). As outras colunas, ligadas ou não, mantêm a ordem entre si: uma desligada volta perto das
    /// vizinhas de sempre quando for ligada.
    /// </summary>
    public void MoveTo(string key, string target) => _set(Reordering.MoveNextTo(Normalized(), key, target));
}

/// <summary>
/// Itens de informação no topo, no rodapé ou ocultos (docs/04 §1 · Aba Informações), com setas para a ordem dentro
/// de cada grupo. A posição após o pit ainda não é desenhada (está no roadmap): fica gravada no perfil, mas fora da
/// lista (GR-020: o que é "em breve" não aparece na tela).
/// </summary>
public sealed partial class InfoEditor : ObservableObject
{
    private static bool Shown(string key) => key != StandingsInfo.PitProjection;

    private readonly Func<IReadOnlyList<InfoItem>> _get;
    private readonly Action<IReadOnlyList<InfoItem>> _set;

    public InfoEditor(Func<IReadOnlyList<InfoItem>> get, Action<IReadOnlyList<InfoItem>> set)
    {
        _get = get;
        _set = set;
    }

    public ObservableCollection<OrderRow> Top { get; } = new();
    public ObservableCollection<OrderRow> Bottom { get; } = new();
    public ObservableCollection<OrderRow> Hidden { get; } = new();

    [ObservableProperty] private string _topSummary = "";
    [ObservableProperty] private string _bottomSummary = "";
    [ObservableProperty] private string _hiddenSummary = "";

    public void Refresh()
    {
        var loc = Loc.Instance;
        Fill(Top, InfoPosition.Top);
        Fill(Bottom, InfoPosition.Bottom);
        Fill(Hidden, InfoPosition.Hidden);
        TopSummary = loc.Format("Std.Cfg.Items", Top.Count);
        BottomSummary = loc.Format("Std.Cfg.Items", Bottom.Count);
        HiddenSummary = loc.Format("Std.Cfg.Items", Hidden.Count);
    }

    private void Fill(ObservableCollection<OrderRow> target, InfoPosition position)
    {
        var loc = Loc.Instance;
        var keys = _get().Where(i => i.Position == position && Shown(i.Key)).Select(i => i.Key).ToList();
        Collections.SyncKeys(target, keys, r => r.Key, k => new OrderRow(k, Move, MoveTo, this));
        for (var i = 0; i < target.Count; i++)
        {
            var row = target[i];
            row.Label = loc[$"Std.Cfg.Info.{row.Key}"];
            row.CanMoveUp = i > 0;
            row.CanMoveDown = i < target.Count - 1;
            var key = row.Key;
            if (row.Choices.Count == 0)
            {
                row.Choices =
                [
                    new ChoiceOption(InfoPosition.Top, "", () => SetPosition(key, InfoPosition.Top)),
                    new ChoiceOption(InfoPosition.Bottom, "", () => SetPosition(key, InfoPosition.Bottom)),
                    new ChoiceOption(InfoPosition.Hidden, "", () => SetPosition(key, InfoPosition.Hidden)),
                ];
            }
            row.Choices[0].Label = loc["Std.Cfg.Top"];
            row.Choices[1].Label = loc["Std.Cfg.Bottom"];
            row.Choices[2].Label = loc["Std.Cfg.Hide"];
            foreach (var c in row.Choices)
                c.Sync((InfoPosition)c.Value == position);
        }
    }

    private void Move(string key, int delta)
    {
        var info = _get().ToList();
        var i = info.FindIndex(x => x.Key == key);
        if (i < 0)
            return;
        var position = info[i].Position;
        var group = info.Select((x, idx) => (x, idx)).Where(t => t.x.Position == position && Shown(t.x.Key))
            .Select(t => t.idx).ToList();
        var target = group.IndexOf(i) + delta;
        if (target < 0 || target >= group.Count)
            return;
        var j = group[target];
        (info[i], info[j]) = (info[j], info[i]);
        _set(info);
    }

    /// <summary>
    /// Arrastar: <paramref name="key"/> vai para o lugar de <paramref name="target"/>; se o alvo está em outro grupo
    /// (topo, rodapé, oculto), o item muda de grupo.
    /// </summary>
    public void MoveTo(string key, string target)
    {
        var info = _get().ToList();
        var from = info.FindIndex(x => x.Key == key);
        var to = info.FindIndex(x => x.Key == target);
        if (from < 0 || to < 0 || from == to)
            return;
        var item = info[from] with { Position = info[to].Position };
        info.RemoveAt(from);
        info.Insert(to, item);
        _set(info);
    }

    private void SetPosition(string key, InfoPosition position) =>
        _set(_get().Select(i => i.Key == key ? i with { Position = position } : i).ToList());
}
