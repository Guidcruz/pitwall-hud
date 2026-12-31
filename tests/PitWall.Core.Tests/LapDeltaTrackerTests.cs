using FluentAssertions;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using Xunit;

namespace PitWall.Core.Tests;

/// <summary>
/// Referências e setores do Delta (docs/05 §5.12), com os números da corrida de conferência em Oulton Park
/// (2026-11-14, Mercedes-AMG GT3): na volta 4 o jogo comparava com 101,07 (a melhor da classificação) no
/// <c>LapDeltaToBestLap</c> e com 103,43 (a melhor volta limpa da corrida) no <c>LapDeltaToSessionBestLap</c>.
/// </summary>
public class LapDeltaTrackerTests
{
    private static double? Get(LapDeltaTracker t, DeltaReference r) => t.ReferenceTimes.Get(r);

    [Fact]
    public void Implied_reference_is_the_lap_time_minus_the_delta_just_before_the_line()
    {
        // Volta 4: 100,96 s com 0,8 s fora da pista (o jogo não a conta como limpa); o jogo comparava com 101,07 e
        // com 103,43 (na sessão e na última limpa).
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker)
        {
            EventDelta = Against(101.07),
            SessionDelta = Against(103.43),
            LastDelta = Against(103.43),
            OffTrack = pct => pct is >= 0.655 and < 0.663,
        };
        driver.Drive(lapSec: 100.962, fromPct: 0.9, laps: 1.1);

        Get(tracker, DeltaReference.EventBest).Should().BeApproximately(101.07, 0.02);
        Get(tracker, DeltaReference.SessionBest).Should().BeApproximately(103.43, 0.02);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeApproximately(103.43, 0.02);

        // Volta seguinte aos 60 %: dB −0,820 e dSB −2,053 → previstas 1:40,250 e 1:41,377.
        DeltaReferences.Predicted(101.07, -0.820).Should().BeApproximately(100.25, 1e-9);
        DeltaReferences.Predicted(103.43, -2.053).Should().BeApproximately(101.377, 1e-9);
        DeltaReferences.Predicted(null, -2.053).Should().BeNull();
        DeltaReferences.Predicted(103.43, null).Should().BeNull();
    }

    [Fact]
    public void Implied_needs_a_lap_and_a_delta()
    {
        DeltaReferences.Implied(100.962, -0.108).Should().BeApproximately(101.07, 1e-9);
        DeltaReferences.Implied(null, -0.108).Should().BeNull();
        DeltaReferences.Implied(100.962, null).Should().BeNull();
        DeltaReferences.Implied(5, 0.1).Should().BeNull("menos de 10 s não é uma volta");
    }

    [Fact]
    public void A_variable_that_went_off_during_the_lap_keeps_the_old_reference()
    {
        // Volta 7: depois de sair da pista o jogo desliga o _OK e volta com o delta zerado. Fechando a volta com
        // 114,9 s e +1,17, a referência "implícita" seria 113,7, que não é volta nenhuma.
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker) { EventDelta = Against(101.07), OffTrack = _ => true };
        driver.Drive(lapSec: 100, fromPct: 0.9, laps: 1.1);
        Get(tracker, DeltaReference.EventBest).Should().BeApproximately(101.07, 0.02);

        driver.EventDelta = (pct, cur) => pct is >= 0.086 and < 0.1377 ? null
            : pct < 0.086 ? cur - 101.07 * pct
            : cur - 12 - 101.07 * (pct - 0.1377) / (1 - 0.1377) * 0.8623;
        driver.Drive(lapSec: 114.9, laps: 1);
        Get(tracker, DeltaReference.EventBest).Should().BeApproximately(101.07, 0.02);
    }

    [Fact]
    public void Event_best_comes_from_the_earlier_session_and_survives_the_session_change()
    {
        // Classificação: o jogo publica a melhor volta (1:41,081) logo depois da linha.
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker) { OffTrack = _ => true };
        driver.Drive(lapSec: 101.1, fromPct: 0.5, laps: 0.6);
        Get(tracker, DeltaReference.EventBest).Should().BeNull();
        driver.BestLap = 101.081;
        driver.Drive(lapSec: 101.1, laps: 0.1);
        Get(tracker, DeltaReference.EventBest).Should().Be(101.081);
        Get(tracker, DeltaReference.SessionBest).Should().Be(101.081);
        Get(tracker, DeltaReference.LastCleanLap).Should().Be(101.081);

        // Corrida da mesma inscrição: o evento continua; a sessão e a última limpa começam do zero.
        driver.Session = TestData.Session(sessionNum: 2);
        driver.BestLap = null;
        driver.Drive(lapSec: 101.1, laps: 0.1);
        Get(tracker, DeltaReference.EventBest).Should().Be(101.081);
        Get(tracker, DeltaReference.SessionBest).Should().BeNull();
        Get(tracker, DeltaReference.LastCleanLap).Should().BeNull();

        // Volta 3 da corrida: o jogo publica 1:43,448 como a melhor da sessão; o evento fica com a da classificação.
        driver.BestLap = 103.448;
        driver.Drive(lapSec: 101.1, laps: 0.1);
        Get(tracker, DeltaReference.SessionBest).Should().Be(103.448);
        Get(tracker, DeltaReference.LastCleanLap).Should().Be(103.448);
        Get(tracker, DeltaReference.EventBest).Should().Be(101.081);

        // Outra inscrição: o evento também começa do zero.
        driver.Session = TestData.Session() with { SubSessionId = 2 };
        driver.BestLap = null;
        driver.Drive(lapSec: 101.1, laps: 0.1);
        Get(tracker, DeltaReference.EventBest).Should().BeNull();
    }

    [Fact]
    public void Best_already_known_when_the_app_opens_is_not_the_last_clean_lap()
    {
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker) { BestLap = 103.448, OffTrack = _ => true };
        driver.Drive(lapSec: 101, fromPct: 0.5, laps: 0.1);
        Get(tracker, DeltaReference.SessionBest).Should().Be(103.448);
        Get(tracker, DeltaReference.EventBest).Should().Be(103.448);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeNull("não se sabe qual foi a última volta limpa");
    }

    [Fact]
    public void A_clean_lap_becomes_the_reference_right_after_the_line()
    {
        // Sem os deltas do jogo: a volta limpa (sem pit lane nem fora da pista) é a que o jogo passa a usar.
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker);
        driver.Drive(lapSec: 90, fromPct: 0.9, laps: 1.1);
        Get(tracker, DeltaReference.SessionBest).Should().BeApproximately(90, 0.02);
        Get(tracker, DeltaReference.EventBest).Should().BeApproximately(90, 0.02);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeApproximately(90, 0.02);

        // Mais rápida, mas com saída de pista: não muda nada.
        driver.OffTrack = pct => pct is > 0.4 and < 0.45;
        driver.Drive(lapSec: 88, laps: 1);
        Get(tracker, DeltaReference.SessionBest).Should().BeApproximately(90, 0.02);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeApproximately(90, 0.02);

        // Limpa e mais lenta: só a última limpa muda.
        driver.OffTrack = null;
        driver.Drive(lapSec: 92, laps: 1);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeApproximately(92, 0.02);
        Get(tracker, DeltaReference.SessionBest).Should().BeApproximately(90, 0.02);

        // Pelo pit lane: não é limpa.
        driver.OnPitRoad = pct => pct < 0.1;
        driver.Drive(lapSec: 85, laps: 1);
        Get(tracker, DeltaReference.LastCleanLap).Should().BeApproximately(92, 0.02);
    }

    [Fact]
    public void A_slightly_negative_position_after_the_line_is_the_line()
    {
        // Oulton, início da volta 6: o jogo deu −0,0000 logo depois da linha, e a volta inteira se perdia (setores e
        // a referência implícita da volta seguinte).
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker) { NegativeAtLine = true, EventDelta = (pct, _) => 0.3 * pct, OffTrack = _ => true };
        driver.Drive(lapSec: 90, fromPct: 0.9, laps: 1.4);
        tracker.Sectors.Get(DeltaReference.EventBest, 0).Should().BeApproximately(0.1, 0.002);

        driver.EventDelta = Against(101.07);
        driver.Drive(lapSec: 100, laps: 0.6);
        driver.Drive(lapSec: 100, laps: 1);
        Get(tracker, DeltaReference.EventBest).Should().BeApproximately(101.07, 0.02);
    }

    [Fact]
    public void After_a_jump_the_next_sector_is_measured_again()
    {
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker) { EventDelta = (pct, _) => 0.3 * pct };
        driver.Drive(lapSec: 90, fromPct: 0.9, laps: 0.2);
        driver.Drive(lapSec: 90, fromPct: 0.2, laps: 0.5); // reboque: pulou de 10 % para 20 %
        var sectors = tracker.Sectors;
        sectors.Get(DeltaReference.EventBest, 0).Should().BeNull();
        sectors.Get(DeltaReference.EventBest, 1).Should().BeApproximately(0.1, 0.002);
    }

    [Fact]
    public void Sector_deltas_match_the_mockup_example()
    {
        // Delta ao fim de cada setor: −0,12 · −0,37 · −0,34 → setores −0,12 · −0,25 · +0,03.
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker)
        {
            EventDelta = (pct, _) => pct <= 1 / 3.0 ? -0.12 * pct * 3
                : pct <= 2 / 3.0 ? -0.12 - 0.25 * (pct - 1 / 3.0) * 3
                : -0.37 + 0.03 * (pct - 2 / 3.0) * 3,
        };
        driver.Drive(lapSec: 90, fromPct: 0.95, laps: 0.75);
        var sectors = tracker.Sectors;
        sectors.Get(DeltaReference.EventBest, 0).Should().BeApproximately(-0.12, 0.002);
        sectors.Get(DeltaReference.EventBest, 1).Should().BeApproximately(-0.25, 0.002);
        sectors.Get(DeltaReference.EventBest, 2).Should().BeNull("o S3 ainda é da volta anterior, que começou no meio");

        driver.Drive(lapSec: 90, laps: 0.35);
        sectors = tracker.Sectors;
        sectors.Get(DeltaReference.EventBest, 2).Should().BeApproximately(0.03, 0.002);
        sectors.LapOf(0).Should().Be(sectors.LapOf(2));
        sectors.Get(DeltaReference.SessionBest, 0).Should().BeNull("o jogo não mandou esse delta");
    }

    [Fact]
    public void A_sector_where_the_game_turned_its_delta_off_has_no_value()
    {
        // O jogo desliga o _OK entre 8 % e 14 % e volta com o delta zerado: o S1 não tem como ser medido.
        var tracker = new LapDeltaTracker();
        var driver = new Driving(tracker)
        {
            SessionDelta = (pct, _) => pct is >= 0.08 and < 0.14 ? null : pct < 0.08 ? 3 * pct : 0.5 * (pct - 0.14),
        };
        driver.Drive(lapSec: 90, fromPct: 0.95, laps: 0.75);
        var sectors = tracker.Sectors;
        sectors.Get(DeltaReference.SessionBest, 0).Should().BeNull();
        sectors.Get(DeltaReference.SessionBest, 1).Should().BeApproximately(0.5 / 3, 0.002);
    }

    [Fact]
    public void Frames_inside_a_sector_do_not_allocate()
    {
        AllocationProbe.FewestBytes(() =>
        {
            var tracker = new LapDeltaTracker();
            var driver = new Driving(tracker)
            {
                EventDelta = Against(101.07),
                SessionDelta = Against(103.43),
                LastDelta = Against(103.43),
                BestLap = 103.448,
            };
            driver.Drive(lapSec: 100, fromPct: 0.9, laps: 0.45); // aquece: cruza a linha e o S1 começa
            var frames = driver.Frames(lapSec: 100, laps: 0.2); // de 35 % a 55 %, sem fronteira de setor
            return () =>
            {
                foreach (var frame in frames)
                    tracker.Update(frame);
            };
        }).Should().Be(0);
    }

    /// <summary>Delta do jogo contra uma volta de <paramref name="referenceSec"/> em ritmo constante.</summary>
    private static Func<double, double, double?> Against(double referenceSec) =>
        (pct, current) => current - referenceSec * pct;

    /// <summary>Jogador (carro 0, GT3) em ritmo constante, a 60 quadros por segundo.</summary>
    private sealed class Driving(LapDeltaTracker tracker)
    {
        private const double Dt = 1 / 60.0;
        private double _time;
        private double _progress = double.NaN;
        private double _lapStart;

        public SessionInfo Session { get; set; } = TestData.Session();

        /// <summary>A melhor volta da sessão que o jogo publica (<c>LapBestLapTime</c>).</summary>
        public double? BestLap { get; set; }

        /// <summary>Deltas do jogo (fração da volta, tempo da volta) → delta; nulo = <c>_OK</c> desligado.</summary>
        public Func<double, double, double?>? EventDelta { get; set; }
        public Func<double, double, double?>? SessionDelta { get; set; }
        public Func<double, double, double?>? LastDelta { get; set; }
        public Func<double, bool>? OffTrack { get; set; }
        public Func<double, bool>? OnPitRoad { get; set; }

        /// <summary>Como o jogo às vezes faz: logo depois da linha, a posição vem um pouco negativa.</summary>
        public bool NegativeAtLine { get; set; }

        public void Drive(double lapSec, double laps, double? fromPct = null)
        {
            foreach (var frame in Frames(lapSec, laps, fromPct))
                tracker.Update(frame);
        }

        /// <summary>Os quadros do trecho, já montados (e o relógio andando), sem passar pelo tracker.</summary>
        public List<RaceSnapshot> Frames(double lapSec, double laps, double? fromPct = null)
        {
            if (fromPct is { } start)
            {
                _progress = start;
                _lapStart = _time - start * lapSec;
            }
            var frames = new List<RaceSnapshot>();
            var end = _progress + laps;
            while (_progress < end - 1e-9)
            {
                _time += Dt;
                var lapBefore = Math.Floor(_progress);
                _progress = Math.Min(end, _progress + Dt / lapSec);
                if (end - _progress < 1e-9)
                    _progress = end;
                if (Math.Floor(_progress) > lapBefore)
                    _lapStart = _time - (_progress - Math.Floor(_progress)) * lapSec;
                frames.Add(Frame());
            }
            return frames;
        }

        private RaceSnapshot Frame()
        {
            var completed = (int)Math.Floor(_progress);
            var pct = _progress - completed;
            if (NegativeAtLine && pct < 0.0002)
                pct = -0.00001;
            var current = _time - _lapStart;
            var me = TestData.Car(0, lapCompleted: completed, pct: pct, onPitRoad: OnPitRoad?.Invoke(pct) == true,
                surface: OffTrack?.Invoke(pct) == true ? TrackSurface.OffTrack : TrackSurface.OnTrack);
            var snap = TestData.Snapshot(_time, Session, SessionPhase.Racing, me);
            return snap with
            {
                Player = snap.Player with
                {
                    Lap = completed + 1,
                    LapCompleted = completed,
                    LapDistPct = pct,
                    CurrentLapSec = current,
                    BestLapSec = BestLap,
                    DeltaToBest = EventDelta?.Invoke(pct, current),
                    DeltaToSessionBest = SessionDelta?.Invoke(pct, current),
                    DeltaToLast = LastDelta?.Invoke(pct, current),
                },
            };
        }
    }
}
