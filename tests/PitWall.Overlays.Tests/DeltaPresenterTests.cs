using System.Globalization;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Delta;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Cenários "Ganhando tempo" e "Perdendo tempo" do mockup Delta.dc.html, contra a melhor na sessão (o padrão), e a
/// volta 4 da corrida de conferência em Oulton Park (2026-11-14).
/// </summary>
[Collection("Loc")]
public class DeltaPresenterTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly DeltaSettings Defaults = new();

    /// <summary>Melhor na sessão 1:27,590 (a do mockup).</summary>
    private static readonly DeltaReferenceTimes Mockup = Times(eventBest: 87.41, sessionBest: 87.59, lastClean: 87.843);

    public DeltaPresenterTests()
    {
        Loc.Instance.SetCulture(Pt);
    }

    [Fact]
    public void Session_best_is_the_default_like_the_car_dashboard() =>
        Defaults.Reference.Should().Be(DeltaReference.SessionBest);

    [Fact]
    public void Gaining_time_against_the_session_best()
    {
        var d = DeltaPresenter.Build(Snapshot(sessionBest: -0.342), Mockup, Sectors(-0.12, -0.25, 0.03), Defaults, Pt);
        d.ReferenceText.Should().Be("vs Sua melhor na sessão · 1:27,590");
        d.Number.Should().Be("−0,34");
        d.NumberTone.Should().Be(Tone.Good);
        d.Faster.Should().BeTrue();
        d.Fill.Should().BeApproximately(0.342, 1e-9);
        d.RangeText.Should().Be("1,0s");
        d.Predicted.Should().Be("1:27,248");
        d.Sectors.Select(x => x.Text).Should().Equal("S1 −0,12", "S2 −0,25", "S3 +0,03");
        d.Sectors.Select(x => x.Tone).Should().Equal(Tone.Good, Tone.Good, Tone.Bad);
        d.Sectors.Should().OnlyContain(x => !x.Stale);
    }

    [Fact]
    public void Losing_time_fills_to_the_right_and_caps_at_the_range()
    {
        var d = DeltaPresenter.Build(Snapshot(sessionBest: 0.215), Mockup, Sectors(0.08, 0.19, -0.05),
            Defaults with { Range = 0.5 }, Pt);
        d.Number.Should().Be("+0,22");
        d.NumberTone.Should().Be(Tone.Bad);
        d.Faster.Should().BeFalse();
        d.Fill.Should().BeApproximately(0.43, 1e-9);
        d.Predicted.Should().Be("1:27,805");

        var big = DeltaPresenter.Build(Snapshot(sessionBest: 1.4), Mockup, DeltaSectors.Empty, Defaults, Pt);
        big.Fill.Should().Be(1);
    }

    [Fact]
    public void Plain_number_when_coloring_is_off()
    {
        var d = DeltaPresenter.Build(Snapshot(sessionBest: -0.342), Mockup, DeltaSectors.Empty,
            Defaults with { ColorNumber = false }, Pt);
        d.NumberTone.Should().Be(Tone.Normal);
    }

    [Fact]
    public void Oulton_lap_4_at_60_percent()
    {
        // Volta 4 aos 60 %: dB −0,820 contra 101,07 (a melhor da classificação) e dSB −2,053 contra 103,43.
        var snap = Snapshot(eventBest: -0.820, sessionBest: -2.053, lastClean: -2.053);
        var times = Times(eventBest: 101.07, sessionBest: 103.43, lastClean: 103.43);

        var session = DeltaPresenter.Build(snap, times, DeltaSectors.Empty, Defaults, Pt);
        session.ReferenceText.Should().Be("vs Sua melhor na sessão · 1:43,430");
        session.Number.Should().Be("−2,05");
        session.Predicted.Should().Be("1:41,377");

        var ev = DeltaPresenter.Build(snap, times, DeltaSectors.Empty, Defaults with { Reference = DeltaReference.EventBest }, Pt);
        ev.ReferenceText.Should().Be("vs Sua melhor no evento · 1:41,070");
        ev.Number.Should().Be("−0,82");
        ev.Predicted.Should().Be("1:40,250");

        var last = DeltaPresenter.Build(snap, times, DeltaSectors.Empty,
            Defaults with { Reference = DeltaReference.LastCleanLap }, Pt);
        last.ReferenceText.Should().Be("vs Última volta limpa · 1:43,430");
    }

    [Fact]
    public void The_number_shows_even_without_the_reference_time()
    {
        // Voltas 1 a 3 da corrida: o jogo já dava o delta (com o _OK), mas o tempo da referência era nulo e o overlay
        // mostrava "—" por 258 s.
        var d = DeltaPresenter.Build(Snapshot(eventBest: 2.364), DeltaReferenceTimes.Empty, DeltaSectors.Empty,
            Defaults with { Reference = DeltaReference.EventBest }, Pt);
        d.ReferenceText.Should().Be("vs Sua melhor no evento · —");
        d.Number.Should().Be("+2,36");
        d.Fill.Should().Be(1);
        d.Predicted.Should().Be("—");
    }

    [Fact]
    public void Without_the_game_delta_everything_is_a_dash()
    {
        var d = DeltaPresenter.Build(Snapshot(), DeltaReferenceTimes.Empty, DeltaSectors.Empty, Defaults, Pt);
        d.ReferenceText.Should().Be("vs Sua melhor na sessão · —");
        d.Number.Should().Be("—");
        d.Predicted.Should().Be("—");
        d.Fill.Should().Be(0);
        d.Sectors.Select(x => x.Text).Should().Equal("S1 —", "S2 —", "S3 —");
    }

    [Fact]
    public void Above_the_ceiling_the_number_is_a_dash_with_an_empty_bar()
    {
        // Oulton Park, volta 5 (2026-11-14): parado na pista aos 11,3 %, o jogo deu +60,973 contra 1:43,434 com o _OK
        // ligado. O print mostrou "+61,192" com a barra cheia e "Volta prevista 2:44,640".
        var times = Times(eventBest: 101.07, sessionBest: 103.434, lastClean: 103.434);
        var d = DeltaPresenter.Build(Snapshot(sessionBest: 60.973), times, DeltaSectors.Empty,
            Defaults with { Items = new DeltaItems { Predicted = true } }, Pt);
        d.Number.Should().Be("—");
        d.NumberTone.Should().Be(Tone.Normal);
        d.Fill.Should().Be(0);
        d.Faster.Should().BeFalse();
        d.Predicted.Should().Be("—");
        d.ReferenceText.Should().Be("vs Sua melhor na sessão · 1:43,434", "a referência continua");

        var below = DeltaPresenter.Build(Snapshot(sessionBest: 28.833), times, DeltaSectors.Empty, Defaults, Pt);
        below.Number.Should().Be("+28,83");
        below.Fill.Should().Be(1);
    }

    [Fact]
    public void Ceiling_without_the_reference_time_is_30_s()
    {
        var d = DeltaPresenter.Build(Snapshot(sessionBest: 30.5), DeltaReferenceTimes.Empty, DeltaSectors.Empty, Defaults, Pt);
        d.Number.Should().Be("—");
        DeltaPresenter.Build(Snapshot(sessionBest: 29.5), DeltaReferenceTimes.Empty, DeltaSectors.Empty, Defaults, Pt)
            .Number.Should().Be("+29,50");
    }

    [Fact]
    public void A_delta_that_rounds_to_zero_is_plain()
    {
        var d = DeltaPresenter.Build(Snapshot(sessionBest: -0.004), Mockup, DeltaSectors.Empty, Defaults, Pt);
        d.Number.Should().Be("+0,00");
        d.NumberTone.Should().Be(Tone.Normal);
    }

    [Fact]
    public void The_overlay_cache_keeps_the_same_text_while_the_hundredth_holds()
    {
        var cache = new Core.Formatting.DeltaNumberText();
        var a = DeltaPresenter.Build(Snapshot(sessionBest: -0.3411), Mockup, DeltaSectors.Empty, Defaults, Pt, cache);
        var b = DeltaPresenter.Build(Snapshot(sessionBest: -0.3438), Mockup, DeltaSectors.Empty, Defaults, Pt, cache);
        a.Number.Should().Be("−0,34");
        b.Number.Should().BeSameAs(a.Number);
    }

    [Fact]
    public void Minimal_delta_is_the_default()
    {
        Defaults.Items.Predicted.Should().BeFalse();
        Defaults.Items.Sectors.Should().BeFalse();
        (Defaults.Items.Bar && Defaults.Items.Number && Defaults.Items.Reference).Should().BeTrue();
    }

    [Fact]
    public void Sectors_from_the_previous_lap_are_dimmed()
    {
        var sectors = new DeltaSectors([7, 6, 6], Values(-0.1, 0.2, 0.05));
        var d = DeltaPresenter.Build(Snapshot(sessionBest: -0.1), Mockup, sectors, Defaults, Pt);
        d.Sectors.Select(x => x.Stale).Should().Equal(false, true, true);
    }

    private static DeltaReferenceTimes Times(double? eventBest, double? sessionBest, double? lastClean) =>
        new([eventBest, sessionBest, lastClean]);

    private static DeltaSectors Sectors(double s1, double s2, double s3) => new([7, 7, 7], Values(s1, s2, s3));

    /// <summary>Só a referência "Sua melhor na sessão" preenchida (índice = referência × 3 + setor).</summary>
    private static double?[] Values(double s1, double s2, double s3)
    {
        var values = new double?[DeltaSectors.Count * DeltaReferences.Count];
        var at = (int)DeltaReference.SessionBest * DeltaSectors.Count;
        values[at] = s1;
        values[at + 1] = s2;
        values[at + 2] = s3;
        return values;
    }

    /// <summary>Volta 7, com os deltas que o jogo publica (nulo = <c>_OK</c> desligado).</summary>
    private static RaceSnapshot Snapshot(double? eventBest = null, double? sessionBest = null, double? lastClean = null)
    {
        var gt3 = new CarClass(1, "GT3", null, null);
        var car = new CarState(
            new Driver(0, "0", "P", "P", "P", null, null, gt3, "Car", null, null, 2000, null, 0, 0),
            1, 1, 7, 6, 0.6, null, 87.59, null, null, false, TrackSurface.OnTrack, RaceFlags.None, null, null);
        var player = new PlayerState(50, 0.5, null, 100, 100, 0, 0, 0, 0, 0, 0, 0, false, 7, 6, 0.6,
            null, null, 87.59, eventBest, sessionBest, lastClean, null, 0, 0, PitServiceRequest.None, true, false, true,
            NearbyCars.Clear, null, null);
        return new RaceSnapshot(1, 100, DateTime.UnixEpoch, SessionInfo.Empty with { Kind = SessionKind.Race },
            new SessionState(1, SessionPhase.Racing, RaceFlags.Green, null, null, null, false),
            new WeatherState(null, null, null, null, null, null, null, TrackWetness.Dry, null),
            player, [car], 0);
    }
}
