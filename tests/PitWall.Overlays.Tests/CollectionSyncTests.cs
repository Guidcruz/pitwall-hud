using System.Collections.ObjectModel;
using System.Collections.Specialized;
using PitWall.Overlays.Common;

namespace PitWall.Overlays.Tests;

/// <summary>As tabelas reordenam linhas movendo, sem limpar a coleção (o WPF recriava o visual de todas).</summary>
public class CollectionSyncTests
{
    private sealed record Row(string Key);

    private static (ObservableCollection<Row> Items, List<NotifyCollectionChangedAction> Actions) Collection(params string[] keys)
    {
        var items = new ObservableCollection<Row>(keys.Select(k => new Row(k)));
        var actions = new List<NotifyCollectionChangedAction>();
        items.CollectionChanged += (_, e) => actions.Add(e.Action);
        return (items, actions);
    }

    [Fact]
    public void Same_order_changes_nothing()
    {
        var (items, actions) = Collection("a", "b", "c");
        CollectionSync.Apply(items, ["a", "b", "c"], r => r.Key, k => new Row(k)).Should().BeFalse();
        actions.Should().BeEmpty();
    }

    [Fact]
    public void Reused_scratch_set_gives_the_same_result_as_a_new_one()
    {
        var scratch = new HashSet<string> { "lixo-da-chamada-anterior" };
        var (items, _) = Collection("a", "b", "c", "d");
        CollectionSync.Apply(items, ["d", "a", "x"], r => r.Key, k => new Row(k), scratch).Should().BeTrue();
        items.Select(r => r.Key).Should().Equal("d", "a", "x");

        CollectionSync.Apply(items, ["a", "x"], r => r.Key, k => new Row(k), scratch).Should().BeTrue();
        items.Select(r => r.Key).Should().Equal("a", "x");
    }

    [Fact]
    public void Swapped_rows_are_moved_and_keep_their_objects()
    {
        var (items, actions) = Collection("a", "b", "c", "d");
        var b = items[1];
        var c = items[2];

        CollectionSync.Apply(items, ["a", "c", "b", "d"], r => r.Key, k => new Row(k)).Should().BeTrue();

        items.Select(r => r.Key).Should().Equal("a", "c", "b", "d");
        items[1].Should().BeSameAs(c);
        items[2].Should().BeSameAs(b);
        actions.Should().OnlyContain(a => a == NotifyCollectionChangedAction.Move, "mover mantém o container da linha");
    }

    [Fact]
    public void New_and_gone_rows_are_inserted_and_removed_only()
    {
        var (items, actions) = Collection("a", "b", "c");
        var created = new List<string>();

        CollectionSync.Apply(items, ["x", "a", "c"], r => r.Key, k => { created.Add(k); return new Row(k); }).Should().BeTrue();

        items.Select(r => r.Key).Should().Equal("x", "a", "c");
        created.Should().Equal("x");
        actions.Should().Equal(NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add);
    }

    [Fact]
    public void Full_reversal_never_clears()
    {
        var (items, actions) = Collection("a", "b", "c", "d", "e");
        CollectionSync.Apply(items, ["e", "d", "c", "b", "a"], r => r.Key, k => new Row(k));
        items.Select(r => r.Key).Should().Equal("e", "d", "c", "b", "a");
        actions.Should().NotContain(NotifyCollectionChangedAction.Reset);
    }
}
