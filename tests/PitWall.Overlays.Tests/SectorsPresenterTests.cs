using System.Globalization;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Sectors;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>Linhas do Setores (docs/04 §9): roxo, verde, amarelo, setor em curso, sem tempo e diferenças.</summary>
public class SectorsPresenterTests
{
    private static readonly CultureInfo Pt = new("pt-BR");

    // Você está no S2 (começou aos 1000 s). Última volta: S1 lento, S2 = o roxo da classe, S3 = o seu melhor.
    private static readonly SectorTimes Times = new(
        Starts: [0, 0.3, 0.65],
        FromGame: true,
        Current: [28.912, null, null],
        CurrentSector: 1,
        CurrentSectorStart: 1000,
        Last: [29.105, 30.412, 28.071],
        Best: [28.874, 30.412, 28.071],
        ClassBest: [28.640, 30.412, 27.985],
        SessionBest: [27.100, 28.900, 26.600]);

    private static PlayerState Player(double? best = 87.590) =>
        new(50, 0.5, null, 100, 100, 0, 0, 0, 0, 0, 0, 0, false, 1, 0, 0, 48.2, 87.688, best, null, null, null, null, 0, 0,
            PitServiceRequest.None, true, false, true, NearbyCars.Clear, null, null);

    private static IReadOnlyList<SectorsRow> Rows(SectorsSettings? s = null, double time = 1012.5) =>
        SectorsPresenter.Rows(Times, s ?? new SectorsSettings(), time, Player(), Pt);

    [Fact]
    public void Four_rows_in_order()
    {
        Rows().Select(r => r.Key).Should().Equal("cur", "last", "best", "fastest");
        Rows(new SectorsSettings { Items = new SectorsItems { Current = false, Fastest = false } })
            .Select(r => r.Key).Should().Equal("last", "best");
    }

    [Fact]
    public void Current_lap_shows_closed_sectors_the_running_one_and_nothing_after()
    {
        var cur = Rows()[0];
        cur.Cells[0].Should().Be(new SectorCell("28,912", SectorTone.Slower), "mais lento que o seu melhor (28,874)");
        cur.Cells[1].Should().Be(new SectorCell("12,500", SectorTone.Running), "S2 em curso há 12,5 s");
        cur.Cells[2].Text.Should().BeEmpty();
        cur.Lap.Should().Be(new SectorCell("48,200", SectorTone.Running));
    }

    [Fact]
    public void Current_lap_dash_for_sectors_that_passed_without_a_time()
    {
        // Oulton Park, volta 5 (7 setores, 2026-11-14): saída de pista no S1 e o carro parado nele; a volta marcava
        // 1:13,207 e a coluna Atual ficava toda em branco. Agora o S1 é "—" e o resto, que ainda vem, fica vazio.
        var stopped = new SectorTimes([0, 0.12, 0.27, 0.41, 0.55, 0.70, 0.86], true, new double?[7], 0, null,
            new double?[7], new double?[7], new double?[7], new double?[7]);
        var cur = SectorsPresenter.Rows(stopped, new SectorsSettings(), 1012.5, Player() with { CurrentLapSec = 73.207 }, Pt)[0];
        cur.Cells.Select(c => c.Text).Should().Equal("—", "", "", "", "", "", "");
        cur.Cells.Should().OnlyContain(c => c.Tone == SectorTone.Missing);
        cur.Lap.Text.Should().Be("1:13,207");

        // Mais adiante, no S4 e medindo: S1 com tempo, S2 "—" (saiu da pista nele), S3 com tempo, S4 correndo.
        var later = stopped with { Current = [12.0, null, 18.0, null, null, null, null], CurrentSector = 3, CurrentSectorStart = 1000 };
        SectorsPresenter.Rows(later, new SectorsSettings(), 1004.25, Player(), Pt)[0].Cells.Select(c => c.Text)
            .Should().Equal("12,000", "—", "18,000", "4,250", "", "", "");
    }

    [Fact]
    public void Last_lap_colors_against_your_best_and_the_class_best()
    {
        var last = Rows()[1];
        last.Cells.Select(c => c.Tone).Should().Equal(SectorTone.Slower, SectorTone.Fastest, SectorTone.Personal);
        last.Lap.Text.Should().Be("1:27,688");
    }

    [Fact]
    public void Best_row_is_purple_where_you_hold_the_class_best()
    {
        var best = Rows()[2];
        best.Cells.Select(c => c.Tone).Should().Equal(SectorTone.Personal, SectorTone.Fastest, SectorTone.Personal);
        best.Lap.Text.Should().Be("1:27,590");
    }

    [Fact]
    public void Fastest_row_follows_the_comparison_and_sums_to_an_ideal_lap()
    {
        var cls = Rows()[3];
        cls.Cells.Select(c => c.Text).Should().Equal("28,640", "30,412", "27,985");
        cls.Lap.Text.Should().Be("1:27,037");

        var session = Rows(new SectorsSettings { Compare = SectorsCompare.Session })[3];
        session.Cells[0].Text.Should().Be("27,100");
        // Comparando com a sessão (um GTP), nada seu é roxo.
        Rows(new SectorsSettings { Compare = SectorsCompare.Session })[1].Cells.Should().NotContain(c => c.Tone == SectorTone.Fastest);
    }

    [Fact]
    public void Differences_show_the_gap_to_purple()
    {
        var rows = Rows(new SectorsSettings { Values = SectorsValues.Differences });
        rows[1].Cells.Select(c => c.Text).Should().Equal("+0,465", "+0,000", "+0,086");
        rows[3].Cells[0].Text.Should().Be("28,640", "a linha roxa continua em tempos");
    }

    [Fact]
    public void Missing_sectors_show_a_dash()
    {
        var times = Times with { Last = [29.105, null, 28.071] };
        SectorsPresenter.Rows(times, new SectorsSettings(), 1012.5, Player(), Pt)[1].Cells[1]
            .Should().Be(new SectorCell("—", SectorTone.Missing));
    }

    [Fact]
    public void Vertical_layout_has_one_row_per_sector_and_the_lap_last()
    {
        var byLap = Rows();
        var vertical = SectorsPresenter.Vertical(byLap, sectors: 3, lapRow: true);

        vertical.Select(r => r.Key).Should().Equal("s0", "s1", "s2", "lap");
        // S2: atual em curso, última e melhor = o roxo da classe, linha da classe.
        vertical[1].Cells.Select(c => c.Tone).Should().Equal(SectorTone.Running, SectorTone.Fastest, SectorTone.Fastest, SectorTone.Fastest);
        vertical[3].Cells.Select(c => c.Text).Should().Equal("48,200", "1:27,688", "1:27,590", "1:27,037");
        SectorsPresenter.Vertical(byLap, 3, lapRow: false).Should().HaveCount(3);
    }

    [Fact]
    public void Colored_background_only_on_current_and_last()
    {
        // PAD-SEC-2: o fundo colorido marca o que mudou nesta volta (Atual e Última); em Melhor e Classe a cor fica só no
        // texto, sobre o fundo neutro.
        var rows = Rows();
        rows.Select(r => r.Key).Should().Equal("cur", "last", "best", "fastest");
        rows[1].Cells.Should().OnlyContain(c => c.Fill);
        rows[0].Cells.Where(c => c.Tone is SectorTone.Fastest or SectorTone.Personal or SectorTone.Slower)
            .Should().NotBeEmpty().And.OnlyContain(c => c.Fill);
        rows[2].Cells.Should().OnlyContain(c => !c.Fill && c.Tone != SectorTone.Plain);
        rows[3].Cells.Should().OnlyContain(c => !c.Fill && c.Tone == SectorTone.Fastest);
        // Na tabela de pé, cada célula leva a sua marca: a coluna Melhor continua sem fundo.
        var vertical = SectorsPresenter.Vertical(rows, sectors: 3, lapRow: false);
        vertical.Should().OnlyContain(r => r.Cells[1].Fill && !r.Cells[2].Fill && !r.Cells[3].Fill);
    }

    [Fact]
    public void Ideal_lap_and_what_it_saves()
    {
        var (ideal, vsBest) = SectorsPresenter.Ideal(Times, Player());
        ideal.Should().BeApproximately(87.357, 1e-9);
        vsBest.Should().BeApproximately(-0.233, 1e-9);
        SectorsPresenter.Ideal(Times with { Best = [28.874, null, 28.071] }, Player()).Ideal.Should().BeNull();
    }
}
