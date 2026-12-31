using PitWall.Core.Abstractions;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using PitWall.Core.Tracking;
using static PitWall.Core.Tests.TestData;

namespace PitWall.Core.Tests;

public class VisibilityRulesTests
{
    private static readonly VisibilitySettings Defaults = new();

    private static RaceSnapshot Snap(SessionKind kind = SessionKind.Race, bool onTrack = true, bool garage = false,
        bool replay = false, NearbyCars nearby = NearbyCars.Clear)
    {
        var s = Snapshot(100, Session(kind), SessionPhase.Racing, Car(1));
        return s with
        {
            Player = s.Player with { IsOnTrack = onTrack, InGarage = garage, NearbyCars = nearby },
            State = s.State with { IsReplay = replay },
        };
    }

    [Fact]
    public void Game_closed_hides_unless_the_rule_is_off()
    {
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.WaitingForGame, null).Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults with { HideWhenGameClosed = false },
            ConnectionState.WaitingForGame, null).Should().BeTrue();
    }

    [Fact]
    public void Out_of_the_car_or_in_replay_hides()
    {
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(onTrack: false)).Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(garage: true)).Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(replay: true)).Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap()).Should().BeTrue();
    }

    // "Mostrar em" livre (L.19, decisões do Guilherme de 2026-11-17): as 5 sessões × as 8 combinações das marcações. Cada
    // linha é uma sessão; cada coluna, uma combinação, na ordem do valor (nenhuma, T, Q, TQ, C, TC, QC, TQC). O warmup
    // segue a marcação Treino; a sessão desconhecida mostra se qualquer marcação estiver ligada.
    //                                                          -  T  Q  TQ C  TC QC TQC
    [Theory]
    [InlineData(SessionKind.Practice, new[] { false, true, false, true, false, true, false, true })]
    [InlineData(SessionKind.Warmup, new[] { false, true, false, true, false, true, false, true })]
    [InlineData(SessionKind.Qualify, new[] { false, false, true, true, false, false, true, true })]
    [InlineData(SessionKind.Race, new[] { false, false, false, false, true, true, true, true })]
    [InlineData(SessionKind.Unknown, new[] { false, true, true, true, true, true, true, true })]
    public void Show_in_by_session_and_marks(SessionKind kind, bool[] expected)
    {
        for (var marks = 0; marks <= (int)ShowIn.All; marks++)
        {
            VisibilityRules.InSession((ShowIn)marks, kind).Should().Be(expected[marks], $"{kind} com {(ShowIn)marks}");
            VisibilityRules.ShouldShow((ShowIn)marks, Defaults, ConnectionState.Connected, Snap(kind))
                .Should().Be(expected[marks], $"{kind} com {(ShowIn)marks}");
        }
    }

    [Fact]
    public void Marks_do_not_override_the_automatic_rules()
    {
        // As marcações escolhem a sessão; fora do carro e no replay continua escondido, como antes da L.19.
        VisibilityRules.ShouldShow(ShowIn.Practice, Defaults, ConnectionState.Connected, Snap(SessionKind.Practice, onTrack: false))
            .Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.Race, Defaults, ConnectionState.Connected, Snap(SessionKind.Race, replay: true))
            .Should().BeFalse();
    }

    [Fact]
    public void Only_race_is_the_race_mark()
    {
        // A regra automática "Mostrar só em sessões de corrida" saiu na L.19 (decisão de 2026-11-17): o mesmo efeito é a
        // marcação Corrida sozinha.
        VisibilityRules.ShouldShow(ShowIn.Race, Defaults, ConnectionState.Connected, Snap(SessionKind.Practice)).Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.Race, Defaults, ConnectionState.Connected, Snap(SessionKind.Race)).Should().BeTrue();
    }

    [Fact]
    public void Radar_only_with_cars_alongside()
    {
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(), appear: RadarAppear.CarsNearby)
            .Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(nearby: NearbyCars.Left),
            appear: RadarAppear.CarsNearby).Should().BeTrue();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, Snap(), appear: RadarAppear.Always)
            .Should().BeTrue();
    }

    [Theory]
    [InlineData(RadarAppear.Always)]
    [InlineData(RadarAppear.CarsNearby)]
    [InlineData(RadarAppear.CarsApproaching)]
    public void Radar_appears_only_in_the_marked_sessions(RadarAppear appear)
    {
        // O "Aparecer" do Radar vale dentro das sessões marcadas (L.19): com carro ao lado na quali e só a Corrida
        // marcada, ele fica escondido; na corrida, aparece.
        var marks = ShowIn.Race;
        VisibilityRules.ShouldShow(marks, Defaults, ConnectionState.Connected, Snap(SessionKind.Qualify, nearby: NearbyCars.Left),
            requiresDriving: true, appear: appear, approachMeters: 15).Should().BeFalse();
        VisibilityRules.ShouldShow(marks, Defaults, ConnectionState.Connected, Snap(SessionKind.Race, nearby: NearbyCars.Left),
            requiresDriving: true, appear: appear, approachMeters: 15).Should().BeTrue();
    }

    [Fact]
    public void Visibility_does_not_allocate()
    {
        // Roda a cada passo do gerenciador para cada janela (regra 6): as marcações não podem custar memória.
        var bytes = AllocationProbe.FewestBytes(() =>
        {
            var snap = Snap(SessionKind.Warmup, nearby: NearbyCars.Left);
            return () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    VisibilityRules.ShouldShow(ShowIn.Practice | ShowIn.Race, Defaults, ConnectionState.Connected, snap);
                    VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, snap, requiresDriving: true,
                        appear: RadarAppear.CarsApproaching, approachMeters: 15);
                }
            };
        });
        bytes.Should().Be(0);
    }

    [Fact]
    public void Radar_waits_one_second_before_hiding()
    {
        var hold = new HideDelay(VisibilityRules.NearbyHideDelaySec);
        hold.Apply(false, 0).Should().BeFalse();
        hold.Apply(true, 10).Should().BeTrue();
        hold.Apply(false, 10.5).Should().BeTrue();
        hold.Apply(false, 11.0).Should().BeFalse();
    }

    [Fact]
    public void Team_race_spectating_your_car_keeps_overlays_but_not_inputs_and_radar()
    {
        var s = Snap(onTrack: false);
        s = s with
        {
            Session = s.Session with { IsTeamRace = true },
            Player = s.Player with { IsOnTrackCar = true },
        };
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, s).Should().BeTrue();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, s, requiresDriving: true)
            .Should().BeFalse();
        VisibilityRules.ShouldShow(ShowIn.All, Defaults, ConnectionState.Connected, s with
        {
            Session = s.Session with { IsTeamRace = false },
        }).Should().BeFalse();
    }
}

public class StandingsFilterTests
{
    private static ClassStandings Class(int count)
    {
        var rows = Enumerable.Range(1, count)
            .Select(i => new StandingsRow(Car(i, position: i, classPosition: i), default, null, false, null))
            .ToArray();
        return new ClassStandings(Gt3, 0, rows);
    }

    private static string Render(FilteredClass f) =>
        string.Join(" ", f.Rows.Select(r => r.IsSeparator ? "·" : r.Row!.Car.CarIdx.ToString()));

    [Fact]
    public void Top_3_plus_one_around_the_player()
    {
        var f = StandingsFilter.Select(Class(15), top: 3, around: 1, playerCarIdx: 11);
        Render(f).Should().Be("1 2 3 · 10 11 12");
        f.HiddenCount.Should().Be(9);
    }

    [Fact]
    public void Player_near_the_top_merges_without_separator()
    {
        Render(StandingsFilter.Select(Class(10), top: 3, around: 1, playerCarIdx: 4)).Should().Be("1 2 3 4 5");
    }

    [Fact]
    public void Other_class_top_1()
    {
        var f = StandingsFilter.Select(Class(6), top: 1, around: 0, playerCarIdx: 99);
        Render(f).Should().Be("1");
        f.HiddenCount.Should().Be(5);
    }

    [Fact]
    public void All_and_hidden()
    {
        Render(StandingsFilter.Select(Class(4), top: int.MaxValue, around: 0, playerCarIdx: 99)).Should().Be("1 2 3 4");
        StandingsFilter.Select(Class(4), top: 0, around: 0, playerCarIdx: 99).Rows.Should().BeEmpty();
    }

    [Fact]
    public void Player_at_the_bottom()
    {
        Render(StandingsFilter.Select(Class(8), top: 3, around: 1, playerCarIdx: 8)).Should().Be("1 2 3 · 7 8");
    }
}
