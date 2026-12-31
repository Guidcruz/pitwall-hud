using System.Collections.ObjectModel;

namespace PitWall.Overlays.Common;

/// <summary>
/// Deixa uma coleção observável com os itens pedidos, na ordem pedida, mexendo o mínimo: remove os que saíram, move os
/// que trocaram de lugar e cria só os novos. Limpar e readicionar (o que as tabelas faziam a cada troca de posição)
/// fazia o WPF recriar o visual de todas as linhas, com todas as células e ligações: com 32 carros, ~5 MB/s de
/// alocação e layout contínuo, mesmo com a tabela a 1 Hz (medido em 2026-10-23). Com Move, o container da linha fica.
/// </summary>
public static class CollectionSync
{
    /// <param name="scratch">
    /// Conjunto reaproveitado entre chamadas (as tabelas chamam a cada atualização); sem ele, um novo a cada vez.
    /// </param>
    /// <returns>Verdadeiro se a coleção mudou (itens novos, removidos ou movidos).</returns>
    public static bool Apply<T, TKey>(ObservableCollection<T> items, IReadOnlyList<TKey> wanted, Func<T, TKey> keyOf,
        Func<TKey, T> create, HashSet<TKey>? scratch = null) where TKey : notnull
    {
        var changed = false;
        var wantedSet = scratch ?? new HashSet<TKey>(wanted.Count);
        wantedSet.Clear();
        for (var i = 0; i < wanted.Count; i++)
            wantedSet.Add(wanted[i]);
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (!wantedSet.Contains(keyOf(items[i])))
            {
                items.RemoveAt(i);
                changed = true;
            }
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            var key = wanted[i];
            if (i < items.Count && EqualityComparer<TKey>.Default.Equals(keyOf(items[i]), key))
                continue;
            var j = -1;
            for (var k = i + 1; k < items.Count; k++)
            {
                if (EqualityComparer<TKey>.Default.Equals(keyOf(items[k]), key))
                {
                    j = k;
                    break;
                }
            }
            if (j >= 0)
                items.Move(j, i);
            else
                items.Insert(i, create(key));
            changed = true;
        }
        return changed;
    }
}
