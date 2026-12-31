using System.Globalization;
using System.Windows;
using PitWall.Overlays.Relative;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Gap e Intervalo mais estreitos (L.17, PAD-STD-4 e PAD-REL-3): os textos mais largos de cada coluna cabem nela, medidos
/// com as fontes do app, a 100 % e a 115 %.
/// </summary>
[Collection("Loc")]
public class ColumnWidthTests(ITestOutputHelper output)
{
    private const double Em = 13;

    public static TheoryData<string, double> Cases()
    {
        var data = new TheoryData<string, double>();
        foreach (var culture in new[] { "pt-BR", "en", "es" })
        {
            data.Add(culture, 1.0);
            data.Add(culture, 1.15);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Standings_gap_and_interval_fit_their_columns(string cultureName, double scale)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        OverlayText.OnSta(() =>
        {
            Loc.Instance.SetCulture(culture);
            var leader = Loc.Instance["Std.Leader"];
            var lapsDown = Loc.Instance.Format("Std.LapsDown", 12);
            // 1 casa (o padrão): "+125,4" (um gap de dois minutos), o líder e "+12L".
            var one = StandingsLayout.Build(new StandingsSettings(), false, false);
            Fits(one, StandingsColumn.Gap, scale, culture, "+125.4", leader, lapsDown);
            Fits(one, StandingsColumn.Interval, scale, culture, "+125.4", lapsDown, "—");
            // 3 casas: as larguras de antes.
            var three = StandingsLayout.Build(new StandingsSettings { GapDecimals = 3 }, false, false);
            Fits(three, StandingsColumn.Gap, scale, culture, "+125.412", leader, lapsDown);
            Fits(three, StandingsColumn.Interval, scale, culture, "+12.345", lapsDown);
            return 0;
        });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Status_badge_fits_its_column(string cultureName, double scale)
    {
        // O selo de status passou de 0,62 para 0,8 em (o degrau do rótulo, L.17): "OFF", "REB", "REM", "TOW" e "DC", na
        // fonte mono em negrito, com 0,4 em de folga de cada lado (StandingsCells.Badge), na coluna de 2,4 em.
        var culture = CultureInfo.GetCultureInfo(cultureName);
        OverlayText.OnSta(() =>
        {
            Loc.Instance.SetCulture(culture);
            var withStatus = new StandingsSettings { Columns = new StandingsSettings().Columns with { Status = true } };
            var column = StandingsLayout.Build(withStatus, false, false).Columns
                .Single(c => c.Key == StandingsColumn.Status).WidthEm * Em;
            foreach (var key in new[] { "Status.OffTrack", "Status.Towed", "Status.Disconnected" })
            {
                var text = Loc.Instance[key];
                var badge = OverlayText.Width(text, OverlayText.Mono, FontWeights.Bold, 0.8 * Em, scale) + 2 * 0.4 * Em;
                output.WriteLine($"{cultureName} {scale:P0} status \"{text}\": {badge:0.0} de {column:0.0}");
                badge.Should().BeLessThanOrEqualTo(column, $"o selo \"{text}\" cabe na coluna de status ({column:0.0} px)");
            }
            return 0;
        });
    }

    [Fact]
    public void Narrower_columns_with_one_decimal()
    {
        static double Width(StandingsSettings s, string key) =>
            StandingsLayout.Build(s, false, false).Columns.Single(c => c.Key == key).WidthEm;
        (Width(new StandingsSettings(), StandingsColumn.Gap), Width(new StandingsSettings(), StandingsColumn.Interval))
            .Should().Be((4.2, 3.8));
        var three = new StandingsSettings { GapDecimals = 3 };
        (Width(three, StandingsColumn.Gap), Width(three, StandingsColumn.Interval)).Should().Be((5, 4.8));

        static double Gap(RelativeSettings r) =>
            RelativeLayout.Build(r, new StandingsSettings(), false).Columns.Single(c => c.Key == RelativeColumn.Gap).WidthEm;
        Gap(new RelativeSettings()).Should().Be(4.1, "era 4,4 em");
        Gap(new RelativeSettings { GapDecimals = 3 }).Should().Be(4.8);
    }

    [Fact]
    public void Practice_table_with_the_best_lap_is_not_wider_than_the_race_one()
    {
        // L.18: a Melhor (5,4 em + 0,5 de vão) entra em treino e quali no lugar de Pit, Intervalo e do selo do ±iR, que
        // saem. Critério do Guilherme: a tabela em treino não fica mais larga que em corrida. Os padrões de cada pacote,
        // com e sem rating, com 1 e 3 casas. No Completo a Melhor já vem ligada e nada muda.
        foreach (var pack in new OverlayPack?[] { null, OverlayPack.Minimal, OverlayPack.Essential, OverlayPack.Complete })
        {
            foreach (var rated in new[] { true, false })
            {
                foreach (var decimals in new[] { 1, 3 })
                {
                    var s = PackDefaults.Standings(pack) with { GapDecimals = decimals };
                    var race = StandingsLayout.Build(s, hasCountry: true, trendAvailable: false,
                        session: new Core.Calc.TableSessionRules(RaceSession: true, HasRating: rated));
                    var practice = StandingsLayout.Build(s, hasCountry: true, trendAvailable: false,
                        session: new Core.Calc.TableSessionRules(RaceSession: false, HasRating: rated));
                    output.WriteLine($"{pack?.ToString() ?? "fábrica"} {(rated ? "com rating" : "sem rating")} {decimals} casa(s): "
                                     + $"corrida {race.WidthEm * Em:0} px · treino {practice.WidthEm * Em:0} px (a 100 %)");
                    practice.Columns.Should().Contain(c => c.Key == StandingsColumn.Best);
                    practice.WidthEm.Should().BeLessThanOrEqualTo(race.WidthEm,
                        $"o treino ({practice.WidthEm:0.00} em) não alarga a tabela da corrida ({race.WidthEm:0.00} em), {pack} {rated} {decimals}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Best_lap_fits_its_column(string cultureName, double scale)
    {
        // A Melhor de 5,4 em, agora no padrão de treino: uma volta de quase 10 min (Nordschleife) cabe.
        var culture = CultureInfo.GetCultureInfo(cultureName);
        OverlayText.OnSta(() =>
        {
            Loc.Instance.SetCulture(culture);
            var practice = StandingsLayout.Build(new StandingsSettings(), false, false,
                session: new Core.Calc.TableSessionRules(RaceSession: false, HasRating: true));
            Fits(practice, StandingsColumn.Best, scale, culture, "1:27.590", "9:59.999", "—");
            return 0;
        });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Relative_gap_in_bold_at_one_point_one_em_fits(string cultureName, double scale)
    {
        // PAD-REL-2: o gap a 1,1 em, em negrito. "−105,2" é meia volta em Le Mans; os 3,6 em pedidos só cabiam até "−99,9".
        var culture = CultureInfo.GetCultureInfo(cultureName);
        OverlayText.OnSta(() =>
        {
            var one = RelativeLayout.Build(new RelativeSettings(), new StandingsSettings(), false);
            FitsRelative(one, scale, culture, "−105.2", "+99.9");
            var three = RelativeLayout.Build(new RelativeSettings { GapDecimals = 3 }, new StandingsSettings(), false);
            FitsRelative(three, scale, culture, "−12.345");
            OverlayText.Width("−105,2", OverlayText.Mono, FontWeights.Bold, RelativeLayout.GapFontEm * Em, scale)
                .Should().BeGreaterThan(3.6 * Em, "por isso a coluna ficou em 4,1 em, e não em 3,6");
            return 0;
        });
    }

    private void Fits(StandingsLayout layout, string key, double scale, CultureInfo culture, params string[] texts)
    {
        var column = layout.Columns.Single(c => c.Key == key).WidthEm * Em;
        foreach (var text in texts.Select(t => t.Replace(".", culture.NumberFormat.NumberDecimalSeparator)))
        {
            // As células do Standings: JetBrains Mono Medium, 1 em (StandingsCells.Text).
            var width = OverlayText.Width(text, OverlayText.Mono, FontWeights.Medium, Em, scale);
            output.WriteLine($"{culture.Name} {scale:P0} {key} \"{text}\": {width:0.0} de {column:0.0}");
            width.Should().BeLessThanOrEqualTo(column, $"\"{text}\" cabe na coluna {key} ({column:0.0} px)");
        }
    }

    private void FitsRelative(RelativeLayout layout, double scale, CultureInfo culture, params string[] texts)
    {
        var column = layout.Columns.Single(c => c.Key == RelativeColumn.Gap).WidthEm * Em;
        foreach (var text in texts.Select(t => t.Replace(".", culture.NumberFormat.NumberDecimalSeparator)))
        {
            var width = OverlayText.Width(text, OverlayText.Mono, FontWeights.Bold, RelativeLayout.GapFontEm * Em, scale);
            output.WriteLine($"{culture.Name} {scale:P0} gap \"{text}\": {width:0.0} de {column:0.0}");
            width.Should().BeLessThanOrEqualTo(column, $"\"{text}\" cabe na coluna do gap ({column:0.0} px)");
        }
    }
}
