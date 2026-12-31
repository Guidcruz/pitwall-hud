using System.Globalization;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Settings;

namespace PitWall.Overlays.Sectors;

/// <summary>Cor de uma célula, como na transmissão: roxo, verde, amarelo.</summary>
public enum SectorTone
{
    /// <summary>Texto normal (a linha do melhor da classe ou da sessão, a coluna da volta).</summary>
    Plain,

    /// <summary>Roxo: o melhor da classe (ou da sessão) neste setor.</summary>
    Fastest,

    /// <summary>Verde: o seu melhor neste setor.</summary>
    Personal,

    /// <summary>Amarelo: mais lento que o seu melhor.</summary>
    Slower,

    /// <summary>Em curso: o setor ou a volta que você está fazendo agora.</summary>
    Running,

    /// <summary>Sem tempo: setor que não valeu (pit, fora da pista, "—") ou que ainda não aconteceu (vazio).</summary>
    Missing,
}

/// <param name="Fill">
/// A cor vai no fundo da célula (Atual e Última); falso nas linhas Melhor e Classe (ou Sessão), em que a cor fica só no
/// texto, sobre o fundo neutro (PAD-SEC-2, menos tinta: o fundo colorido marca o que mudou nesta volta).
/// </param>
public readonly record struct SectorCell(string Text, SectorTone Tone, bool Fill = true);

/// <param name="Key">"cur", "last", "best" ou "fastest".</param>
public sealed record SectorsRow(string Key, IReadOnlyList<SectorCell> Cells, SectorCell Lap);

/// <summary>
/// Linhas do Setores (docs/04 §9, docs/05 §5.20): volta atual, última, o seu melhor e o melhor da classe ou da sessão,
/// com as cores da transmissão. Sem WPF, para testar.
/// </summary>
public static class SectorsPresenter
{
    /// <summary>Diferença que ainda conta como empate (meio milésimo).</summary>
    private const double Tie = 0.0005;

    /// <summary>O roxo de cada setor: o melhor da classe ou o da sessão, conforme a configuração.</summary>
    public static IReadOnlyList<double?> Fastest(SectorTimes t, SectorsSettings s) =>
        s.Compare == SectorsCompare.Session ? t.SessionBest : t.ClassBest;

    public static IReadOnlyList<SectorsRow> Rows(SectorTimes t, SectorsSettings s, double sessionTime, PlayerState player,
        CultureInfo culture)
    {
        var fastest = Fastest(t, s);
        var diffs = s.Values == SectorsValues.Differences;
        var n = t.Count;
        var rows = new List<SectorsRow>(4);

        if (s.Items.Current)
        {
            // Setor passado sem tempo (e o atual que não vai valer) é "—"; só o que ainda está por vir fica vazio
            // (docs/05 §5.20, decisão de 2026-11-15).
            var cells = new SectorCell[n];
            for (var j = 0; j < n; j++)
            {
                cells[j] = t.ProgressOf(j) switch
                {
                    SectorProgress.Measured => Value(t.Current[j], j, t, fastest, diffs, culture),
                    SectorProgress.Running => new SectorCell(
                        RaceFormat.LapTime(Math.Max(0, sessionTime - t.CurrentSectorStart!.Value), culture), SectorTone.Running),
                    SectorProgress.Missed => new SectorCell("—", SectorTone.Missing),
                    _ => new SectorCell("", SectorTone.Missing),
                };
            }
            rows.Add(new SectorsRow("cur", cells, player.CurrentLapSec is > 0 and var lap
                ? new SectorCell(RaceFormat.LapTime(lap, culture), SectorTone.Running)
                : new SectorCell("—", SectorTone.Missing)));
        }
        if (s.Items.Last)
        {
            var cells = new SectorCell[n];
            for (var j = 0; j < n; j++)
                cells[j] = Value(t.Last[j], j, t, fastest, diffs, culture);
            rows.Add(new SectorsRow("last", cells, Lap(player.LastLapSec, culture)));
        }
        if (s.Items.Best)
        {
            var cells = new SectorCell[n];
            for (var j = 0; j < n; j++)
            {
                if (t.Best[j] is not { } b)
                {
                    cells[j] = new SectorCell("—", SectorTone.Missing);
                    continue;
                }
                var tone = fastest[j] is { } f && b <= f + Tie ? SectorTone.Fastest : SectorTone.Personal;
                cells[j] = new SectorCell(diffs && fastest[j] is { } ff ? RaceFormat.Gap(b - ff, 3, culture) : RaceFormat.LapTime(b, culture), tone,
                    Fill: false);
            }
            rows.Add(new SectorsRow("best", cells, Lap(player.BestLapSec, culture)));
        }
        if (s.Items.Fastest)
        {
            var cells = new SectorCell[n];
            for (var j = 0; j < n; j++)
            {
                cells[j] = fastest[j] is { } f
                    ? new SectorCell(RaceFormat.LapTime(f, culture), SectorTone.Fastest, Fill: false)
                    : new SectorCell("—", SectorTone.Missing);
            }
            // A volta da linha roxa é a soma dos melhores setores (a volta ideal da classe ou da sessão).
            rows.Add(new SectorsRow("fastest", cells, Lap(SectorTimes.Sum(fastest), culture)));
        }
        return rows;
    }

    /// <summary>
    /// A mesma tabela de pé (layout vertical, como no jogo): uma linha por setor ("s0", "s1"…) com uma célula por volta
    /// (na ordem das linhas recebidas) e, com a coluna da volta ligada, a linha "lap" com os tempos de volta.
    /// </summary>
    public static IReadOnlyList<SectorsRow> Vertical(IReadOnlyList<SectorsRow> rows, int sectors, bool lapRow)
    {
        var result = new List<SectorsRow>(sectors + 1);
        for (var j = 0; j < sectors; j++)
            result.Add(new SectorsRow("s" + j, rows.Select(r => r.Cells[j]).ToArray(), default));
        if (lapRow)
            result.Add(new SectorsRow("lap", rows.Select(r => r.Lap).ToArray(), default));
        return result;
    }

    /// <summary>Volta ideal e quanto ela fica abaixo da sua melhor volta (negativo = mais rápida).</summary>
    public static (double? Ideal, double? VsBest) Ideal(SectorTimes t, PlayerState player) =>
        t.Ideal is { } ideal
            ? (ideal, player.BestLapSec is > 0 and var best ? ideal - best : null)
            : (null, null);

    private static SectorCell Value(double? value, int sector, SectorTimes t, IReadOnlyList<double?> fastest, bool diffs,
        CultureInfo culture)
    {
        if (value is not { } v)
            return new SectorCell("—", SectorTone.Missing);
        var tone = fastest[sector] is { } f && v <= f + Tie ? SectorTone.Fastest
            : t.Best[sector] is { } b && v <= b + Tie ? SectorTone.Personal
            : SectorTone.Slower;
        var text = diffs && fastest[sector] is { } ff ? RaceFormat.Gap(v - ff, 3, culture) : RaceFormat.LapTime(v, culture);
        return new SectorCell(text, tone);
    }

    private static SectorCell Lap(double? seconds, CultureInfo culture) =>
        seconds is > 0 ? new SectorCell(RaceFormat.LapTime(seconds, culture), SectorTone.Plain) : new SectorCell("—", SectorTone.Missing);
}
