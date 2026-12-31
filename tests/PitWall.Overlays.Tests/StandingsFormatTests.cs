using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Overlays.Standings;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

public class StandingsFormatTests
{
    [Theory]
    [InlineData("Rafael Almeida", NameFormat.Full, "Rafael Almeida")]
    [InlineData("Rafael Almeida", NameFormat.Initial, "R. Almeida")]
    [InlineData("Rafael Almeida", NameFormat.Last, "Almeida")]
    [InlineData("Rafael Almeida", NameFormat.Abbreviation, "ALM")]
    [InlineData("Tim van Dijk", NameFormat.Initial, "T. van Dijk")]
    [InlineData("Tim van Dijk", NameFormat.Abbreviation, "DIJ")]
    [InlineData("Teodoro Quintal Jr", NameFormat.Last, "Quintal Jr")]
    [InlineData("Madonna", NameFormat.Initial, "Madonna")]
    [InlineData("Madonna", NameFormat.Abbreviation, "MAD")]
    [InlineData("Luiz F", NameFormat.Initial, "L. F")]
    public void Name_formats(string name, NameFormat format, string expected) =>
        StandingsFormat.Name(name, format).Should().Be(expected);

    private static Driver TeamCar(string? team) =>
        new(7, "91", "Rafael Almeida", "Almeida, R", "RA", team, null, new CarClass(1, "GT3", null, null), "Ferrari 296 GT3",
            "296 GT3", null, 1987, null, 1007, 77);

    [Theory]
    [InlineData(TeamNameMode.Team, "Apex Endurance")]
    [InlineData(TeamNameMode.Driver, "R. Almeida")]
    [InlineData(TeamNameMode.Both, "Apex Endurance · R. Almeida")]
    public void Team_races_show_the_chosen_name(TeamNameMode mode, string expected) =>
        StandingsFormat.Driver(TeamCar(" Apex Endurance "), teamRace: true, NameFormat.Initial, mode).Should().Be(expected);

    [Theory]
    [InlineData(false, "Apex Endurance")]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    public void Outside_team_races_or_without_a_team_name_it_is_the_driver(bool teamRace, string? team) =>
        StandingsFormat.Driver(TeamCar(team), teamRace, NameFormat.Initial, TeamNameMode.Team).Should().Be("R. Almeida");

    [Theory]
    [InlineData("Ferrari 296 GT3", "296 GT3", "Ferrari", "296 GT3")]
    [InlineData("Porsche 963 GTP", "963 GTP", "Porsche", "963 GTP")]
    [InlineData("Mercedes-AMG GT3 2020", "AMG GT3", "Mercedes-AMG", "AMG GT3")]
    [InlineData("BMW M2 Racing (G87)", null, "BMW", "M2 Racing (G87)")]
    public void Splits_brand_and_model(string name, string? shortName, string brand, string model) =>
        StandingsFormat.SplitCar(name, shortName).Should().Be((brand, model));

    private static Driver Driver(string car, string? carShort) =>
        new(1, "1", "A B", "B, A", "AB", null, null, new CarClass(1, "GT3", null, null), car, carShort, null, 2000,
            null, 1, 0);

    [Theory]
    [InlineData(CarFormat.Model, "296 GT3")]
    [InlineData(CarFormat.Brand, "Ferrari")]
    [InlineData(CarFormat.BrandModel, "Ferrari 296 GT3")]
    [InlineData(CarFormat.Abbreviation, "FER")]
    [InlineData(CarFormat.Logo, "")]
    public void Car_text(CarFormat format, string expected) =>
        StandingsFormat.CarText(Driver("Ferrari 296 GT3", "296 GT3"), format).Should().Be(expected);

    [Fact]
    public void Car_monogram_uses_brand_letters()
    {
        StandingsFormat.CarMonogram(Driver("Mercedes-AMG GT3 2020", "AMG GT3")).Should().Be("ME");
        StandingsFormat.CarMonogram(Driver("BMW M4 GT3", "M4 GT3")).Should().Be("BM");
    }

    [Theory]
    [InlineData(LicenseFormat.Full, "B 3.21")]
    [InlineData(LicenseFormat.Letter, "B")]
    [InlineData(LicenseFormat.SafetyRatingOnly, "3.21")]
    public void License_formats(LicenseFormat format, string expected) =>
        StandingsFormat.License(new License(LicenseClass.B, 3.21, "B 3.21"), format).Should().Be(expected);

    [Fact]
    public void Pro_license_letter_is_P() =>
        StandingsFormat.License(new License(LicenseClass.Pro, 4.99, "P 4.99"), LicenseFormat.Full).Should().Be("P 4.99");

    [Fact]
    public void IRating_formats()
    {
        StandingsFormat.IRating(2412, IRatingFormat.Short, CultureInfo.GetCultureInfo("en")).Should().Be("2.4k");
        StandingsFormat.IRating(2412, IRatingFormat.Full, CultureInfo.GetCultureInfo("en")).Should().Be("2412");
    }
}

public class StandingsLayoutTests
{
    private static string Keys(StandingsLayout layout) => string.Join(" ", layout.Columns.Select(c => c.Key));

    [Fact]
    public void Default_order_and_columns_from_the_mockup()
    {
        var layout = StandingsLayout.Build(new StandingsSettings(), hasCountry: true, trendAvailable: true);
        Keys(layout).Should().Be("cl status num flag name car rating pit tire stint last gap int trend");
    }

    [Fact]
    public void Unavailable_data_hides_columns()
    {
        var layout = StandingsLayout.Build(new StandingsSettings(), hasCountry: false, trendAvailable: false);
        Keys(layout).Should().Be("cl status num name car rating pit tire stint last gap int");
    }

    [Theory]
    [InlineData(false, TeamNameMode.Both, 8.8)]
    [InlineData(true, TeamNameMode.Driver, 8.8)]
    [InlineData(true, TeamNameMode.Team, 9.5)]
    [InlineData(true, TeamNameMode.Both, 16.8)]
    public void Team_names_widen_the_driver_column_only_in_team_races(bool teamRace, TeamNameMode mode, double width)
    {
        var s = new StandingsSettings { TeamName = mode };
        StandingsLayout.Build(s, false, false, teamRace).Columns.Single(c => c.Key == "name").WidthEm.Should().Be(width);
    }

    [Fact]
    public void Separate_rating_expands_in_place()
    {
        var s = new StandingsSettings { RatingGrouping = RatingGrouping.Separate };
        Keys(StandingsLayout.Build(s, false, false)).Should().Be("cl status num name car lic ir irGain pit tire stint last gap int");
    }

    [Fact]
    public void Custom_order_is_kept_and_cl_stays_first()
    {
        var s = new StandingsSettings { ColumnOrder = ["gap", "name", "num", "status", "unknown"] };
        var keys = Keys(StandingsLayout.Build(s, false, false));
        keys.Should().StartWith("cl gap name num status");
        keys.Should().NotContain("unknown");
        keys.Should().EndWith("int", "colunas que faltam na ordem salva vão para o fim");
    }

    [Fact]
    public void Widths_follow_the_formats()
    {
        var full = StandingsLayout.Build(new StandingsSettings { Name = NameFormat.Full }, false, false);
        full.Columns.Single(c => c.Key == "name").WidthEm.Should().Be(10.5);
        var abbr = StandingsLayout.Build(new StandingsSettings { Name = NameFormat.Abbreviation }, false, false);
        abbr.WidthEm.Should().BeLessThan(full.WidthEm);
    }

    private static readonly TableSessionRules Practice = new(RaceSession: false, HasRating: true);
    private static readonly TableSessionRules AiRace = new(RaceSession: true, HasRating: false);

    [Fact]
    public void Practice_hides_gained_irating_delta_interval_and_pit()
    {
        var s = new StandingsSettings { Columns = new StandingsColumns { Gained = true } };
        Keys(StandingsLayout.Build(s, false, false)).Should().Be("cl status num name car rating gain pit tire stint last gap int");

        var practice = StandingsLayout.Build(s, false, false, session: Practice);
        // A melhor volta entra no lugar delas (L.18).
        Keys(practice).Should().Be("cl status num name car rating tire stint last best gap");
        practice.Settings.Columns.IRatingDelta.Should().BeFalse("a pílula fica sem o selo do ±iR");
        // 0,9 + (6+4)·0,62·0,85 + 1 separador = 7,17 → +0,4 = 7,57 em (sem os 0,5 do selo).
        practice.Columns.Single(c => c.Key == "rating").WidthEm.Should().BeApproximately(7.57, 0.01);

        s.Columns.Gained.Should().BeTrue("a configuração salva não muda");
        s.Columns.IRatingDelta.Should().BeTrue();
        s.Columns.Interval.Should().BeTrue();
        s.Columns.Pit.Should().BeTrue();
    }

    [Fact]
    public void Practice_with_separate_rating_keeps_license_and_irating()
    {
        var s = new StandingsSettings { RatingGrouping = RatingGrouping.Separate };
        Keys(StandingsLayout.Build(s, false, false, session: Practice)).Should().Be("cl status num name car lic ir tire stint last best gap");
    }

    [Fact]
    public void Practice_shows_the_best_lap_by_itself()
    {
        // L.18 (decisão do Guilherme de 2026-11-16): em treino, quali e warmup a tabela ordena pela melhor volta e não a
        // mostrava (PAD-STD-3). Com a opção ligada (o padrão), ela aparece no lugar das colunas de corrida que saem.
        var s = new StandingsSettings();
        s.BestOutsideRace.Should().BeTrue("ligada no padrão");
        s.Columns.Best.Should().BeFalse("na corrida, a Melhor continua desligada no padrão básico");

        var practice = StandingsLayout.Build(s, false, false, session: Practice);
        Keys(practice).Should().Be("cl status num name car rating tire stint last best gap");
        practice.Columns.Single(c => c.Key == StandingsColumn.Best).HeaderKey.Should().Be("Std.Col.Best");
        Keys(StandingsLayout.Build(s, false, false, session: TableSessionRules.All))
            .Should().Be("cl status num name car rating pit tire stint last gap int", "na corrida, nada muda");
        // Contra a IA, o treino também ordena pela melhor volta.
        Keys(StandingsLayout.Build(s, false, false, session: new TableSessionRules(RaceSession: false, HasRating: false)))
            .Should().Be("cl status num name car tire stint last best gap");
        s.Columns.Best.Should().BeFalse("a configuração salva não muda");
    }

    [Fact]
    public void Best_lap_option_off_follows_only_the_column()
    {
        var off = new StandingsSettings { BestOutsideRace = false };
        Keys(StandingsLayout.Build(off, false, false, session: Practice)).Should().Be("cl status num name car rating tire stint last gap");

        // Com a coluna ligada, ela aparece em toda sessão, com a opção ligada ou não: a regra só põe.
        foreach (var option in new[] { true, false })
        {
            var chosen = new StandingsSettings { Columns = new StandingsColumns { Best = true }, BestOutsideRace = option };
            Keys(StandingsLayout.Build(chosen, false, false, session: Practice)).Split(' ').Should().Contain("best");
            Keys(StandingsLayout.Build(chosen, false, false, session: TableSessionRules.All)).Split(' ').Should().Contain("best");
        }
    }

    [Fact]
    public void Best_lap_follows_the_saved_order()
    {
        // Ordem personalizada: a melhor volta entra onde ela está na ordem salva, e não no fim.
        var s = new StandingsSettings { ColumnOrder = ["best", "name", "gap"] };
        Keys(StandingsLayout.Build(s, false, false, session: Practice)).Should().StartWith("cl best name gap");
    }

    [Fact]
    public void Session_without_rating_hides_the_rating_block()
    {
        Keys(StandingsLayout.Build(new StandingsSettings(), false, false, session: AiRace))
            .Should().Be("cl status num name car pit tire stint last gap int");
        Keys(StandingsLayout.Build(new StandingsSettings { RatingGrouping = RatingGrouping.Separate }, false, false, session: AiRace))
            .Should().Be("cl status num name car pit tire stint last gap int");
    }

    [Fact]
    public void Columns_come_back_when_the_session_changes()
    {
        var s = new StandingsSettings();
        var quali = StandingsLayout.Build(s, false, false, session: Practice);
        var race = StandingsLayout.Build(s, false, false, session: TableSessionRules.All);
        Keys(quali).Split(' ').Should().NotContain("int");
        Keys(race).Should().Be("cl status num name car rating pit tire stint last gap int");
        race.Settings.Should().BeSameAs(s, "em corrida com rating nada muda: nem cópia");
    }

    [Fact]
    public void Gap_decimals_default_to_one()
    {
        new StandingsSettings().GapDecimals.Should().Be(1);
    }

    [Fact]
    public void Default_combined_pill_width_matches_the_mockup_estimate()
    {
        // 0,9 + (6+4+3)·0,62·0,85 + 2 separadores + 0,5 do selo ±iR = 10,25 → +0,4 = 10,65 em.
        StandingsLayout.Build(new StandingsSettings(), false, false).Columns.Single(c => c.Key == "rating")
            .WidthEm.Should().BeApproximately(10.65, 0.01);
    }

    [Theory]
    [InlineData(StintFormat.Laps, 0, 0)]
    [InlineData(StintFormat.Laps, 754.9, 0)]
    [InlineData(StintFormat.Time, 754.9, 754)]
    [InlineData(StintFormat.Both, 754.9, 754)]
    [InlineData(StintFormat.Time, -1.5, -1)]
    [InlineData(StintFormat.Both, double.NaN, -1)]
    [InlineData(StintFormat.Time, double.PositiveInfinity, -1)]
    public void Stint_seconds_key_follows_what_the_text_shows(StintFormat format, double seconds, double key) =>
        StandingsFormat.StintSecondsKey(seconds, format).Should().Be(key);

    /// <summary>
    /// Só com voltas (o padrão), o stint não é refeito a cada segundo; com o tempo, é refeito quando o segundo
    /// inteiro muda, e não entre um quadro e outro do mesmo segundo (L.8).
    /// </summary>
    [Theory]
    [InlineData(StintFormat.Laps, 1)]
    [InlineData(StintFormat.Time, 2)]
    [InlineData(StintFormat.Both, 2)]
    public void Stint_text_is_formatted_again_only_when_what_it_shows_changes(StintFormat format, int expectedFormats)
    {
        var cell = new CachedText<(int Laps, double Seconds, StintFormat Format)>();
        var calls = 0;
        string Format((int Laps, double Seconds, StintFormat Format) raw, int _)
        {
            calls++;
            return raw.Laps.ToString(CultureInfo.InvariantCulture) + "/" + raw.Seconds.ToString(CultureInfo.InvariantCulture);
        }

        foreach (var seconds in new[] { 61.1, 61.4, 61.9, 62.2, 62.8 })
            cell.Get((5, StandingsFormat.StintSecondsKey(seconds, format), format), 0, 0, Format);

        calls.Should().Be(expectedFormats);
    }
}
