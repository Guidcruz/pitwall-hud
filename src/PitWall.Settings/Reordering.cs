namespace PitWall.Settings;

/// <summary>Segurar e arrastar nas listas de ordem (colunas do Standings e do Relative).</summary>
public static class Reordering
{
    /// <summary>
    /// Tira <paramref name="key"/> da ordem e põe junto de <paramref name="target"/>: logo depois ao descer, logo
    /// antes ao subir. As outras chaves (inclusive as de colunas desligadas) mantêm a ordem entre si.
    /// </summary>
    public static List<string> MoveNextTo(IReadOnlyList<string> order, string key, string target)
    {
        var list = order.ToList();
        var from = list.IndexOf(key);
        var to = list.IndexOf(target);
        if (from < 0 || to < 0 || from == to)
            return list;
        list.RemoveAt(from);
        list.Insert(from < to ? list.IndexOf(target) + 1 : list.IndexOf(target), key);
        return list;
    }
}
