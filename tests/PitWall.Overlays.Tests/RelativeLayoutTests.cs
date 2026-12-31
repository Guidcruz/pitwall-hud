using PitWall.Core.Calc;
using PitWall.Overlays.Relative;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

public class RelativeLayoutTests
{
    private static string Keys(RelativeLayout layout) => string.Join(" ", layout.Columns.Select(c => c.Key));

    [Fact]
    public void Default_columns_from_the_mockup()
    {
        // Cl · Nº · Piloto · Lic·iR · Ritmo · Gap — ritmo é de apoiador e começa desligado.
        Keys(RelativeLayout.Build(new RelativeSettings(), new StandingsSettings(), trendAvailable: true))
            .Should().Be("pos num name rating gap");
    }

    [Fact]
    public void Custom_order_and_trend_when_available()
    {
        var r = new RelativeSettings
        {
            ColumnOrder = ["gap", "name", "pos"],
            Columns = new RelativeColumns { Trend = true },
        };
        Keys(RelativeLayout.Build(r, new StandingsSettings(), trendAvailable: true)).Should().Be("gap name pos num rating trend");
        Keys(RelativeLayout.Build(r, new StandingsSettings(), trendAvailable: false)).Should().Be("gap name pos num rating");
    }

    [Fact]
    public void Rating_follows_the_standings_and_disappears_when_empty()
    {
        var noRating = new StandingsSettings
        {
            Columns = new StandingsColumns { License = false, IRating = false, IRatingDelta = false },
        };
        Keys(RelativeLayout.Build(new RelativeSettings(), noRating, false)).Should().Be("pos num name gap");

        var rating = RelativeLayout.Build(new RelativeSettings(), new StandingsSettings(), false)
            .Columns.Single(c => c.Key == "rating");
        rating.WidthEm.Should().BeApproximately(10.65, 0.01, "mesma pílula do Standings");
    }

    [Fact]
    public void Session_without_rating_closes_the_pill_column()
    {
        // Oulton Park contra a IA: "R 0.00 · — · —" em vermelho era a maior mancha de cor do overlay.
        var ai = new TableSessionRules(RaceSession: true, HasRating: false);
        Keys(RelativeLayout.Build(new RelativeSettings(), new StandingsSettings(), false, session: ai))
            .Should().Be("pos num name gap");
    }

    [Fact]
    public void Practice_pill_has_no_irating_delta_badge()
    {
        var rating = new StandingsSettings();
        var layout = RelativeLayout.Build(new RelativeSettings(), rating, false,
            session: new TableSessionRules(RaceSession: false, HasRating: true));

        Keys(layout).Should().Be("pos num name rating gap");
        layout.Rating.Columns.IRatingDelta.Should().BeFalse("sem o \"—\" do ±iR em treino, quali e warmup");
        layout.Rating.Columns.License.Should().BeTrue();
        layout.Rating.Columns.IRating.Should().BeTrue();
        layout.Columns.Single(c => c.Key == "rating").WidthEm.Should().BeApproximately(7.57, 0.01, "a pílula fecha sem o selo");
        rating.Columns.IRatingDelta.Should().BeTrue("a configuração do Standings não muda");
    }

    [Theory]
    [InlineData(NameFormat.Full, 11.5)]
    [InlineData(NameFormat.Initial, 10)]
    [InlineData(NameFormat.Last, 8.5)]
    [InlineData(NameFormat.Abbreviation, 5.6)]
    public void Name_width(NameFormat format, double width) =>
        RelativeLayout.Build(new RelativeSettings { Name = format }, new StandingsSettings(), false)
            .Columns.Single(c => c.Key == "name").WidthEm.Should().Be(width);
}
