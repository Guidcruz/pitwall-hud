namespace PitWall.Core.Calc;

/// <summary>Linha exibida no Standings, ou um separador "· · ·" onde há salto de posições.</summary>
public readonly record struct VisibleRow(StandingsRow? Row)
{
    public bool IsSeparator => Row is null;
}

/// <summary>Linhas escolhidas de uma classe e quantos carros ficaram ocultos.</summary>
public sealed record FilteredClass(ClassStandings Class, IReadOnlyList<VisibleRow> Rows, int HiddenCount);

/// <summary>
/// Quais carros cada classe mostra (docs/04 §1 · Aba Classes): "Top N" e, na sua classe, também ±N ao seu redor.
/// Padrão: outras classes Top 1; sua classe Top 3 ±1.
/// </summary>
public static class StandingsFilter
{
    /// <param name="top">Quantos do topo (0 = ocultar a classe, int.MaxValue = todos).</param>
    /// <param name="around">Carros acima e abaixo de você (só vale na sua classe).</param>
    public static FilteredClass Select(ClassStandings cls, int top, int around, int playerCarIdx)
    {
        var rows = cls.Rows;
        var playerIndex = -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Car.CarIdx == playerCarIdx)
            {
                playerIndex = i;
                break;
            }
        }

        var keep = new bool[rows.Count];
        for (var i = 0; i < Math.Min(top, rows.Count); i++)
            keep[i] = true;
        if (playerIndex >= 0)
        {
            var from = Math.Max(playerIndex - around, 0);
            var to = Math.Min(playerIndex + around, rows.Count - 1);
            for (var i = from; i <= to; i++)
                keep[i] = true;
        }

        var visible = new List<VisibleRow>();
        var hidden = 0;
        var lastKept = -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (!keep[i])
            {
                hidden++;
                continue;
            }
            if (lastKept >= 0 && i > lastKept + 1)
                visible.Add(new VisibleRow(null));
            visible.Add(new VisibleRow(rows[i]));
            lastKept = i;
        }
        return new FilteredClass(cls, visible, hidden);
    }
}
