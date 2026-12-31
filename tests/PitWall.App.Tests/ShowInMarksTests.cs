using PitWall.App.Pages.Config;
using PitWall.Core.Rules;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// "Mostrar em" livre nas telas de configurar (L.19): três marcações, Treino · Quali · Corrida, com a última sempre
/// marcada, e o resumo do cartão e do grupo Aparência.
/// </summary>
[Collection("Loc")]
public class ShowInMarksTests
{
    [Theory]
    [InlineData(ShowIn.All, ShowIn.Practice, false, ShowIn.Qualify | ShowIn.Race)]
    [InlineData(ShowIn.Qualify | ShowIn.Race, ShowIn.Practice, true, ShowIn.All)]
    [InlineData(ShowIn.Race, ShowIn.Race, false, ShowIn.Race)]
    [InlineData(ShowIn.Race, ShowIn.Qualify, true, ShowIn.Qualify | ShowIn.Race)]
    public void Toggle_keeps_at_least_one_session(ShowIn current, ShowIn session, bool on, ShowIn expected) =>
        ShowInMarks.Toggle(current, session, on).Should().Be(expected);

    [Fact]
    public void Marks_follow_the_profile_and_the_last_one_does_not_uncheck()
    {
        var value = ShowIn.All;
        var marks = new ShowInMarks(() => value, v => value = v);
        marks.Marks.Select(m => m.Session).Should().Equal(ShowIn.Practice, ShowIn.Qualify, ShowIn.Race);
        marks.Marks.Should().OnlyContain(m => m.IsChecked && m.CanChange);

        marks.Marks[0].IsChecked = false;
        marks.Marks[1].IsChecked = false;
        value.Should().Be(ShowIn.Race);
        marks.Marks[2].CanChange.Should().BeFalse("a última marcada fica apagada");

        marks.Marks[2].IsChecked = false;
        value.Should().Be(ShowIn.Race, "para não ver o overlay em sessão nenhuma, a pessoa o desliga");
        marks.Marks[2].IsChecked.Should().BeTrue("a marcação volta");

        marks.Marks[0].IsChecked = true;
        value.Should().Be(ShowIn.Practice | ShowIn.Race);
        marks.Marks.Where(m => m.IsChecked).Should().OnlyContain(m => m.CanChange);
    }

    [Fact]
    public void Every_combination_has_its_own_summary()
    {
        var keys = Enumerable.Range(0, 8).Select(v => ShowInMarks.SummaryKey((ShowIn)v)).ToList();
        keys.Should().OnlyHaveUniqueItems();
        keys.Should().OnlyContain(k => !Loc.Instance.Get(k).StartsWith('‹'), "o texto existe no .resx");
        ShowInMarks.SummaryKey(ShowIn.All).Should().Be("ShowIn.Sum.All");
        ShowInMarks.SummaryKey(ShowIn.Qualify | ShowIn.Race).Should().Be("ShowIn.Sum.QualifyRace");
        new[] { "ShowIn.Practice", "ShowIn.Qualify", "ShowIn.Race", "Cfg.ShowIn.Desc", "Rad.Cfg.Appear.Always",
                "Rad.Cfg.Appear.CarsNearby", "Rad.Cfg.Appear.CarsApproaching" }
            .Should().OnlyContain(k => !Loc.Instance.Get(k).StartsWith('‹'));
    }

    [Fact]
    public void Radar_card_says_the_sessions_and_the_mode()
    {
        // Revisão da L.19: no cartão do Radar, as sessões e o Aparecer ("Treino, quali e corrida · com carro chegando").
        var loc = Loc.Instance;
        ShowInMarks.Summary(ShowIn.All, RadarAppear.CarsApproaching)
            .Should().Be(loc["ShowIn.Sum.All"] + " · " + loc["Rad.Card.CarsApproaching"]);
        ShowInMarks.Summary(ShowIn.Race, RadarAppear.CarsNearby)
            .Should().Be(loc["ShowIn.Sum.Race"] + " · " + loc["Rad.Card.CarsNearby"]);
        ShowInMarks.Summary(ShowIn.All, RadarAppear.Always).Should().Be(loc["ShowIn.Sum.All"], "no Sempre, só as sessões");
        new[] { "Rad.Card.CarsNearby", "Rad.Card.CarsApproaching" }.Should().OnlyContain(k => !loc.Get(k).StartsWith('‹'));
    }
}
