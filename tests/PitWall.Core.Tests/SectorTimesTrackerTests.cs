using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Tests;

/// <summary>
/// Setores (docs/05 §5.20): pista com 3 setores do jogo em 0 / 25% / 60%. Você (carro 0) faz a volta em 60 s
/// (setores de 15, 21 e 24 s); o carro 1, da sua classe, em 58 s; o carro 2, de outra classe, em 50 s.
/// </summary>
public class SectorTimesTrackerTests
{
    private static readonly IReadOnlyList<double> GameSectors = [0, 0.25, 0.6];

    private static SessionInfo Session(IReadOnlyList<double>? sectors = null, int sessionNum = 1) =>
        TestData.Session(sessionNum: sessionNum) with { SectorStarts = sectors ?? GameSectors, Classes = [TestData.Gt3, TestData.Gtp] };

    /// <summary>Três carros a velocidade constante, a 60 quadros por segundo.</summary>
    private sealed class Race(SectorTimesTracker tracker, SessionInfo session)
    {
        private double _time = 100;
        private readonly double[] _progress = [0.9, 0.9, 0.9];
        private static readonly double[] LapSec = [60, 58, 50];

        public Func<int, double, bool> InPit { get; set; } = (_, _) => false;

        public void Run(double seconds)
        {
            var end = _time + seconds;
            while (_time < end - 1e-9)
            {
                _time += 1 / 60.0;
                for (var i = 0; i < 3; i++)
                    _progress[i] += 1 / 60.0 / LapSec[i];
                var cars = Enumerable.Range(0, 3).Select(i =>
                {
                    var pct = _progress[i] - Math.Floor(_progress[i]);
                    return TestData.Car(i, pct: pct, onPitRoad: InPit(i, pct), cls: i == 2 ? TestData.Gtp : TestData.Gt3);
                }).ToArray();
                tracker.Update(TestData.Snapshot(_time, session, SessionPhase.Racing, cars));
            }
        }

        public void Tow(int car, double pct)
        {
            _progress[car] = Math.Floor(_progress[car]) + pct;
        }

        public double Time => _time;
    }

    [Fact]
    public void Lap_sectors_come_from_the_game_boundaries()
    {
        var tracker = new SectorTimesTracker();
        var race = new Race(tracker, Session());
        race.Run(6 + 60 + 60 + 5); // começa a 90% da volta: a primeira volta inteira começa aos 6 s

        var t = tracker.Current;
        t.FromGame.Should().BeTrue();
        t.Starts.Should().Equal(GameSectors);
        t.Last.Should().HaveCount(3);
        t.Last[0].Should().BeApproximately(15, 0.02);
        t.Last[1].Should().BeApproximately(21, 0.02);
        t.Last[2].Should().BeApproximately(24, 0.02);
        for (var i = 0; i < 3; i++)
            t.Best[i].Should().BeApproximately(t.Last[i]!.Value, 0.02);
        t.Ideal.Should().BeApproximately(60, 0.05);
        t.CurrentSector.Should().Be(0, "5 s depois da linha, ainda no primeiro setor (15 s)");
        t.CurrentSectorStart.Should().NotBeNull();
        (race.Time - t.CurrentSectorStart!.Value).Should().BeApproximately(5, 0.05);
    }

    [Fact]
    public void Class_best_is_the_fastest_of_your_class_and_session_best_of_everyone()
    {
        var tracker = new SectorTimesTracker();
        var race = new Race(tracker, Session());
        race.Run(130);

        var t = tracker.Current;
        // Carro 1 (GT3, 58 s): 14,5 · 20,3 · 23,2. Carro 2 (GTP, 50 s): 12,5 · 17,5 · 20.
        t.ClassBest[0].Should().BeApproximately(14.5, 0.02);
        t.ClassBest[1].Should().BeApproximately(20.3, 0.02);
        t.ClassBest[2].Should().BeApproximately(23.2, 0.02);
        t.SessionBest[0].Should().BeApproximately(12.5, 0.02);
        t.SessionBest[2].Should().BeApproximately(20, 0.02);
    }

    [Fact]
    public void Track_without_game_sectors_uses_thirds()
    {
        var tracker = new SectorTimesTracker();
        new Race(tracker, Session(sectors: [])).Run(130);
        var t = tracker.Current;
        t.FromGame.Should().BeFalse();
        t.Count.Should().Be(3);
        t.Last[0].Should().BeApproximately(20, 0.02);
    }

    [Theory]
    [InlineData(new[] { 0.1, 0.5 })]       // não começa na linha
    [InlineData(new[] { 0.0, 0.6, 0.4 })]  // fora de ordem
    [InlineData(new[] { 0.0 })]            // um setor só
    public void Odd_game_sectors_fall_back_to_thirds(double[] sectors) =>
        SectorTimes.StartsFor(Session(sectors: sectors)).FromGame.Should().BeFalse();

    [Fact]
    public void A_sector_through_the_pits_does_not_count()
    {
        var tracker = new SectorTimesTracker();
        var race = new Race(tracker, Session()) { InPit = (car, pct) => car == 0 && pct is > 0.3 and < 0.4 };
        race.Run(6 + 60 + 1);

        var t = tracker.Current;
        t.Last[0].Should().BeApproximately(15, 0.02);
        t.Last[1].Should().BeNull("passou pelo pit no segundo setor");
        t.Last[2].Should().BeApproximately(24, 0.02);
        t.Best[1].Should().BeNull();
        t.Ideal.Should().BeNull("falta um setor");
    }

    [Fact]
    public void A_tow_or_reset_drops_the_sector_in_progress()
    {
        var tracker = new SectorTimesTracker();
        var race = new Race(tracker, Session());
        race.Run(6 + 20); // no segundo setor da primeira volta inteira
        race.Tow(0, 0.5);
        race.Run(30 + 25); // termina a volta e entra na seguinte

        var t = tracker.Current;
        t.Last[0].Should().BeApproximately(15, 0.02);
        t.Last[1].Should().BeNull("o pulo invalida o setor em curso");
    }

    [Fact]
    public void A_slightly_negative_position_after_the_line_is_the_line()
    {
        // Oulton Park (2026-11-14), início da volta 6: LapDistPct −0,0000 no primeiro quadro depois da linha. Antes, o
        // quadro contava como fora da volta: a passagem pela linha se perdia, o S1 da volta saía "—" e a linha Atual
        // continuava com os setores da volta anterior.
        var tracker = new SectorTimesTracker();
        var session = Session();
        var time = 100.0;
        var progress = 0.9;
        var last = progress;
        while (time < 100 + 6 + 60 + 1)
        {
            time += 1 / 60.0;
            progress += 1 / 60.0 / 60;
            var pct = progress - Math.Floor(progress);
            var crossed = pct < last;
            last = pct;
            var shown = crossed && progress < 2 ? -0.00001 : pct; // só na primeira passagem
            tracker.Update(TestData.Snapshot(time, session, SessionPhase.Racing, TestData.Car(0, pct: shown)));
        }

        var t = tracker.Current;
        t.Last[0].Should().BeApproximately(15, 0.02, "o S1 começou na linha do quadro −0,0000");
        t.Last[1].Should().BeApproximately(21, 0.02);
        t.Last[2].Should().BeApproximately(24, 0.02);
    }

    [Fact]
    public void Oulton_lap_5_current_row_dash_in_the_sector_that_will_not_count()
    {
        // Volta 5 em Oulton Park (7 setores): saiu da pista aos 5,7 % e ficou parado aos 11,3 %, ainda no S1, com a
        // volta marcando 1:13. A coluna Atual ficava toda em branco; agora o S1 é "—" e só o que vem depois fica vazio.
        var t = new SectorTimes([0, 0.12, 0.27, 0.41, 0.55, 0.70, 0.86], true, new double?[7], 0, null,
            new double?[7], new double?[7], new double?[7], new double?[7]);
        Enumerable.Range(0, 7).Select(t.ProgressOf).Should().Equal(SectorProgress.Missed, SectorProgress.Upcoming,
            SectorProgress.Upcoming, SectorProgress.Upcoming, SectorProgress.Upcoming, SectorProgress.Upcoming,
            SectorProgress.Upcoming);
    }

    [Fact]
    public void Progress_of_each_sector_in_the_current_lap()
    {
        // No S4, medido desde a fronteira; o S2 teve saída de pista (Oulton, volta 4: 12,0 · — · 18,0).
        var t = new SectorTimes([0, 0.12, 0.27, 0.41, 0.55, 0.70, 0.86], true,
            [12.0, null, 18.0, null, null, null, null], 3, 1000, new double?[7], new double?[7], new double?[7],
            new double?[7]);
        Enumerable.Range(0, 7).Select(t.ProgressOf).Should().Equal(SectorProgress.Measured, SectorProgress.Missed,
            SectorProgress.Measured, SectorProgress.Running, SectorProgress.Upcoming, SectorProgress.Upcoming,
            SectorProgress.Upcoming);
    }

    [Fact]
    public void Without_a_position_only_what_was_measured_shows()
    {
        // Reboque (fora do mundo por um quadro, Oulton volta 1): onde você está não se sabe.
        var t = new SectorTimes(SectorTimes.Thirds, false, [14.7, 14.6, null], -1, null,
            new double?[3], new double?[3], new double?[3], new double?[3]);
        Enumerable.Range(0, 3).Select(t.ProgressOf).Should().Equal(SectorProgress.Measured, SectorProgress.Measured,
            SectorProgress.Upcoming);
        Enumerable.Range(0, 3).Select(SectorTimes.Empty.ProgressOf).Should().OnlyContain(p => p == SectorProgress.Upcoming);
    }

    [Fact]
    public void A_new_session_starts_from_scratch()
    {
        var tracker = new SectorTimesTracker();
        new Race(tracker, Session(sessionNum: 1)).Run(130);
        tracker.Current.Best[0].Should().NotBeNull();

        new Race(tracker, Session(sessionNum: 2)).Run(1);
        tracker.Current.Best.Should().OnlyContain(v => v == null);
        tracker.Current.ClassBest.Should().OnlyContain(v => v == null);
    }
}
