using PitWall.Core.Model;
using PitWall.Core.Tracking;

namespace PitWall.Core.Tests;

/// <summary>
/// Mapa oficial antes da primeira volta; o traçado gravado substitui o oficial, encaixado na mesma orientação; o pit
/// lane gravado sobre o oficial girado fica no lugar (docs/04 §8).
/// </summary>
public class OfficialTrackMapTests
{
    private const double TrackMeters = 2000;
    private const double LapSec = 60;

    /// <summary>O traçado de uma volta limpa na pista circular de teste (norte para cima).</summary>
    private static TrackMap Recorded()
    {
        var tracker = new TrackMapTracker();
        new Driving(tracker).Run(fromPct: 0.9, laps: 1.2);
        return tracker.Current!;
    }

    /// <summary>O mesmo traçado como o mapa oficial: girado 90°, menor e deslocado (como o desenho do jogo).</summary>
    private static TrackMap Official(TrackMap recorded, double degrees = 90, double scale = 0.8) =>
        new(recorded.Key, recorded.Line.Select(p => Turn(p, degrees, scale)).ToArray(), [], 0, Official: true);

    private static MapPoint Turn(MapPoint p, double degrees, double scale)
    {
        var a = degrees * Math.PI / 180;
        double x = p.X - 0.5, y = p.Y - 0.5;
        return new MapPoint(0.6 + scale * (x * Math.Cos(a) - y * Math.Sin(a)), 0.4 + scale * (x * Math.Sin(a) + y * Math.Cos(a)));
    }

    private static double Distance(MapPoint a, MapPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    [Fact]
    public void Recorded_track_is_turned_into_the_official_orientation()
    {
        var recorded = Recorded();
        var official = Official(recorded);
        var aligned = TrackMapAlign.ToOfficial(recorded, official)!;
        aligned.Aligned.Should().BeTrue();
        aligned.Official.Should().BeFalse();
        for (var i = 0; i < TrackMap.Points; i += 10)
            Distance(aligned.Line[i], official.Line[i]).Should().BeLessThan(0.002);
        aligned.UnitsPerMeter.Should().BeApproximately(recorded.UnitsPerMeter * 0.8, 1e-6);
    }

    /// <summary>Pista assimétrica (um rim com três lóbulos): um deslocamento da linha de chegada não vira rotação.</summary>
    private static TrackMap Kidney(string key = "spa")
    {
        var line = new MapPoint[TrackMap.Points];
        for (var i = 0; i < line.Length; i++)
        {
            var t = 2 * Math.PI * i / line.Length;
            var r = 0.5 + 0.2 * Math.Sin(2 * t) + 0.1 * Math.Cos(3 * t) + 0.05 * Math.Sin(5 * t);
            line[i] = new MapPoint(0.5 + r * Math.Cos(t) * 0.6, 0.5 + r * Math.Sin(t) * 0.6);
        }
        return new TrackMap(key, line, [new PitPoint(line[10].X + 0.02, line[10].Y, 0.05)], 1);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(37, false)]
    [InlineData(0, true)]
    [InlineData(163, true)]
    public void Official_with_another_start_line_or_the_other_direction_still_fits(int shift, bool reversed)
    {
        // O oficial começa noutro ponto e pode estar desenhado no sentido contrário: o ponto i do gravado é o
        // ponto shift ± i do oficial.
        var recorded = Kidney();
        var n = TrackMap.Points;
        int Index(int i) => ((shift + (reversed ? -i : i)) % n + n) % n;
        var officialLine = new MapPoint[n];
        for (var i = 0; i < n; i++)
            officialLine[Index(i)] = Turn(recorded.Line[i], 77, 0.6);
        var official = new TrackMap(recorded.Key, officialLine, [], 0, Official: true);

        var aligned = TrackMapAlign.ToOfficial(recorded, official, out var fit);

        aligned.Should().NotBeNull();
        fit.Fits.Should().BeTrue();
        fit.Error.Should().BeLessThan(0.001);
        fit.Shift.Should().Be(shift);
        fit.Reversed.Should().Be(reversed);
        for (var i = 0; i < n; i += 7)
            Distance(aligned!.Line[i], official.Line[Index(i)]).Should().BeLessThan(0.001, "o gravado mantém a numeração da corrida");
        // O pit lane acompanha a mesma transformação.
        Distance(new MapPoint(aligned!.PitLane[0].X, aligned.PitLane[0].Y), Turn(new MapPoint(recorded.Line[10].X + 0.02, recorded.Line[10].Y), 77, 0.6))
            .Should().BeLessThan(0.001);
        aligned.PitLane[0].Pct.Should().Be(0.05);
    }

    [Fact]
    public void Official_that_does_not_fit_stays_on_screen_and_the_lap_is_only_saved()
    {
        var tracker = new TrackMapTracker();
        var maps = new List<TrackMap>();
        tracker.MapReady += maps.Add;
        var drive = new Driving(tracker);
        var recorded = Recorded();
        var other = new TrackMap(recorded.Key,
            recorded.Line.Select(p => new MapPoint(p.X, 0.5 + (p.Y - 0.5) * 0.2)).ToArray(), [], 0, Official: true);

        drive.Run(fromPct: 0.9, laps: 0.01);
        tracker.Load(other, other);
        drive.Run(laps: 1.2);

        tracker.Current.Should().BeSameAs(other, "o desenho nunca gira: sem encaixe, fica o oficial");
        maps.Should().ContainSingle().Which.Aligned.Should().BeFalse("o gravado é publicado para ser salvo");
        tracker.LastAlignment.Should().NotBeNull();
        tracker.LastAlignment!.Value.Fits.Should().BeFalse();
        tracker.LastAlignment.Value.Error.Should().BeGreaterThan(TrackMapAlign.MaxError);
    }

    [Fact]
    public void Another_layout_does_not_fit()
    {
        var recorded = Recorded();
        // Uma elipse bem achatada não é a mesma pista: não encaixa.
        var other = new TrackMap(recorded.Key,
            recorded.Line.Select(p => new MapPoint(p.X, 0.5 + (p.Y - 0.5) * 0.2)).ToArray(), [], 0, Official: true);
        TrackMapAlign.ToOfficial(recorded, other).Should().BeNull();
    }

    [Fact]
    public void Official_map_shows_until_the_first_clean_lap_then_the_recorded_one_takes_over()
    {
        var tracker = new TrackMapTracker();
        var maps = new List<TrackMap>();
        tracker.MapReady += maps.Add;
        var drive = new Driving(tracker);
        var official = Official(Recorded());

        drive.Run(fromPct: 0.9, laps: 0.01); // abre a pista
        tracker.Load(official, official);
        tracker.Current.Should().BeSameAs(official);

        drive.Run(laps: 1.2); // primeira volta limpa
        var map = tracker.Current!;
        map.Official.Should().BeFalse();
        map.Aligned.Should().BeTrue();
        maps.Should().ContainSingle().Which.Should().BeSameAs(map);
        Distance(map.Line[50], official.Line[50]).Should().BeLessThan(0.002, "o desenho não gira ao trocar");
    }

    [Fact]
    public void Pit_lane_on_the_turned_official_map_stays_anchored_and_survives_the_swap()
    {
        var tracker = new TrackMapTracker();
        var drive = new Driving(tracker) { PitFromPct = 0.95, PitUntilPct = 0.05 };
        var official = Official(Recorded(), degrees: 120, scale: 0.7);
        drive.Run(fromPct: 0.5, laps: 0.01);
        tracker.Load(official, official);

        drive.Run(laps: 0.6); // passa pelo pit de 0,95 a 0,05: a volta não vale para o traçado
        var withPit = tracker.Current!;
        withPit.Official.Should().BeTrue();
        withPit.PitLane.Should().HaveCountGreaterThan(20);
        var first = withPit.PitLane[0];
        var last = withPit.PitLane[^1];
        Distance(new MapPoint(first.X, first.Y), withPit.At(first.Pct)).Should().BeLessThan(0.01);
        Distance(new MapPoint(last.X, last.Y), withPit.At(last.Pct)).Should().BeLessThan(0.01);

        drive.PitFromPct = drive.PitUntilPct = -1;
        drive.Run(laps: 2.0); // uma volta limpa inteira: o gravado entra, com o pit lane já gravado
        var map = tracker.Current!;
        map.Aligned.Should().BeTrue();
        map.PitLane.Should().BeEquivalentTo(withPit.PitLane);
    }

    /// <summary>Jogador numa pista circular de 2 km, a 60 quadros por segundo, direção = 360° × LapDistPct.</summary>
    private sealed class Driving(TrackMapTracker tracker)
    {
        private double _time;
        private double _progress;

        public double PitFromPct { get; set; } = -1;
        public double PitUntilPct { get; set; } = -1;

        public void Run(double laps, double? fromPct = null)
        {
            if (fromPct is { } start)
                _progress = start;
            var end = _progress + laps;
            while (_progress < end - 1e-9)
            {
                _time += 1 / 60.0;
                _progress = Math.Min(end, _progress + 1 / 60.0 / LapSec);
                var pct = _progress - Math.Floor(_progress);
                var inPit = PitFromPct >= 0 && (PitFromPct <= PitUntilPct
                    ? pct >= PitFromPct && pct < PitUntilPct
                    : pct >= PitFromPct || pct < PitUntilPct);
                var snap = TestData.Snapshot(_time, TestData.Session() with { TrackName = "Spa", TrackLengthKm = 2 },
                    SessionPhase.Racing, TestData.Car(0, pct: pct, onPitRoad: inPit));
                tracker.Update(snap with
                {
                    Player = snap.Player with { LapDistPct = pct, SpeedMs = TrackMeters / LapSec, YawNorthRad = 2 * Math.PI * pct },
                });
            }
        }
    }
}
