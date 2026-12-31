using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Relative;
using PitWall.Overlays.Session;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;
using Xunit.Abstractions;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Barras de informação do Standings e do Relative com os padrões de 2026-11-15 (PAD-STD-1, PAD-REL-1), as do Completo
/// (L.16, com o Standings de todas as colunas) e a corrida de exemplo do modo edição: o que aparece e, critério do
/// Guilherme, a barra nunca deixa a caixa mais larga que a tabela.
/// </summary>
[Collection("Loc")]
public class InfoBarDefaultsTests(ITestOutputHelper output)
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    [Fact]
    public void Standings_defaults_show_session_temperatures_and_sof_on_top_only()
    {
        var (top, bottom) = OnSta(() => Bars(new StandingsSettings().Info, SampleRace.Race(), Pt));
        top.Should().Equal("CORRIDA", "Pista 38°C ▲ +3°", "Ar 24°C", "SOF 2,8k");
        bottom.Should().BeEmpty();
    }

    [Fact]
    public void Relative_defaults_show_time_lap_and_incidents_on_top_only()
    {
        var (top, bottom) = OnSta(() => Bars(new RelativeSettings().Info, SampleRace.Relative(), Pt));
        new RelativeSettings().Title.Should().BeTrue();
        // A cena única do modo edição (PAD-GER-3): volta 41 de 90, como o Combustível; tempo como o Sessão.
        top.Should().Equal("Resta 1:12:40", "Volta 41/90", "Inc 2x / 25x");
        bottom.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("es")]
    public void Time_left_reads_like_the_session(string cultureName)
    {
        // Um formato só para o tempo restante (L.17): o rótulo antes do valor, nas barras e no Sessão em linha ("Resta
        // 1:12:40"); no cartão do Sessão, o rótulo longo em cima e o mesmo valor.
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var (bar, tile) = OnSta(() =>
        {
            var scene = SampleRace.Race();
            var (top, _) = Entries(new RelativeSettings().Info, scene, culture);
            var time = top.Single(e => e.Key == StandingsInfo.TimeRemaining);
            var session = SessionPresenter.Build(new SessionContext(scene.Snapshot, null, null, 0, 0),
                new SessionSettings { Items = new SessionItems { TimeRemaining = true } }, new UnitSettings(), culture);
            var t = session.Tiles.Single(x => x.Key == SessionPresenter.Time);
            return ((time.Prefix, time.Value), (t.Short + " ", t.Value));
        });
        bar.Should().Be(tile);
        bar.Value.Should().Be("1:12:40");
    }

    [Fact]
    public void Temperatures_follow_the_units()
    {
        // As barras escreviam "°C" fixo; agora seguem Configurações › Unidades, como o Sessão (38 °C = 100 °F; 24 °C =
        // 75 °F; a tendência de +3 °C vira +5 °F).
        var fahrenheit = new InfoBarOptions(Core.Formatting.SpeedUnit.Mph, WindReference.Car, Core.Formatting.TemperatureUnit.Fahrenheit);
        var (top, _) = OnSta(() => Bars(new StandingsSettings().Info, SampleRace.Race(), Pt, fahrenheit));
        top.Should().Equal("CORRIDA", "Pista 100°F ▲ +5°", "Ar 75°F", "SOF 2,8k");
        var (celsius, _) = OnSta(() => Bars(new StandingsSettings().Info, SampleRace.Race(), Pt));
        celsius.Should().Equal("CORRIDA", "Pista 38°C ▲ +3°", "Ar 24°C", "SOF 2,8k");

        // O mesmo número do Sessão nas duas unidades.
        OnSta(() =>
        {
            foreach (var unit in new[] { Core.Formatting.TemperatureUnit.Celsius, Core.Formatting.TemperatureUnit.Fahrenheit })
            {
                var scene = SampleRace.Race();
                var session = SessionPresenter.Build(new SessionContext(scene.Snapshot, null, null, 0, 0), new SessionSettings(),
                    new UnitSettings { Temperature = unit }, Pt);
                var (bar, _) = Entries(new StandingsSettings().Info, scene, Pt, new InfoBarOptions(default, default, unit));
                bar.Single(e => e.Key == StandingsInfo.TrackTemp).Value
                    .Should().Be(session.Tiles.Single(t => t.Key == SessionPresenter.TrackTemp).Value);
            }
            return 0;
        });
    }

    [Fact]
    public void Temperature_text_is_kept_until_the_number_changes()
    {
        OnSta(() =>
        {
            var scene = SampleRace.Race();
            var first = Entries(new StandingsSettings().Info, scene, Pt).Top.Single(e => e.Key == StandingsInfo.TrackTemp).Value;
            var warmer = scene with { Snapshot = scene.Snapshot with { Weather = scene.Snapshot.Weather with { TrackTempC = 38.2 } } };
            Entries(new StandingsSettings().Info, warmer, Pt).Top.Single(e => e.Key == StandingsInfo.TrackTemp).Value
                .Should().BeSameAs(first);
            return 0;
        });
    }

    [Fact]
    public void Session_type_on_top_is_the_standings_title()
    {
        var (top, bottom) = OnSta(() =>
        {
            var bottomType = new StandingsSettings().Info
                .Select(i => i.Key == StandingsInfo.SessionType ? i with { Position = InfoPosition.Bottom } : i).ToArray();
            return (Entries(new StandingsSettings().Info, SampleRace.Race(), Pt).Top.Single(e => e.Key == StandingsInfo.SessionType),
                Entries(bottomType, SampleRace.Race(), Pt).Bottom.Single(e => e.Key == StandingsInfo.SessionType));
        });
        top.IsTitle.Should().BeTrue();
        bottom.IsTitle.Should().BeFalse("embaixo é um item como os outros");
        // Na cor do texto, como os outros títulos (antes, no acento).
        ((SolidColorBrush)top.ValueForeground).Color.Should().Be(Color.FromRgb(0xE8, 0xEA, 0xEE));
    }

    [Fact]
    public void Track_temperature_trend_is_the_session_one_without_the_minutes()
    {
        OnSta(() =>
        {
            Loc.Instance.SetCulture(Pt);
            var c = Core.Formatting.TemperatureUnit.Celsius;
            InfoBar.TrendSuffix(new TempTrend(3, 20), c, Pt).Text.Should().Be(" ▲ +3°");
            InfoBar.TrendSuffix(new TempTrend(-4.4, 20), c, Pt).Text.Should().Be(" ▼ −4°");
            InfoBar.TrendSuffix(new TempTrend(3, 20), Core.Formatting.TemperatureUnit.Fahrenheit, Pt).Text.Should().Be(" ▲ +5°");
            // Estável (menos de meio grau) ou sem tendência ainda: só a temperatura.
            InfoBar.TrendSuffix(new TempTrend(0.3, 20), c, Pt).Text.Should().BeEmpty();
            InfoBar.TrendSuffix(null, c, Pt).Text.Should().BeEmpty();
            SessionPresenter.TrendValue(new TempTrend(3, 20), Core.Formatting.TemperatureUnit.Celsius, Pt)
                .Should().Be(("▲ +3", Tone.Warm));
            SessionPresenter.TrendValue(new TempTrend(-4, 20), Core.Formatting.TemperatureUnit.Celsius, Pt)
                .Should().Be(("▼ −4", Tone.Cool));
            return 0;
        });
    }

    [Fact]
    public void Track_temperature_trend_text_is_kept_until_the_trend_changes()
    {
        OnSta(() =>
        {
            // A tendência muda a cada 30 s e a tabela atualiza até 20 vezes por segundo: o texto não é refeito a cada vez.
            var trend = new TempTrend(3, 20);
            var c = Core.Formatting.TemperatureUnit.Celsius;
            var first = InfoBar.TrendSuffix(trend, c, Pt).Text;
            InfoBar.TrendSuffix(trend, c, Pt).Text.Should().BeSameAs(first);
            return 0;
        });
    }

    public static TheoryData<string, double, bool> Cases()
    {
        var data = new TheoryData<string, double, bool>();
        foreach (var culture in new[] { "pt-BR", "en", "es" })
        {
            foreach (var scale in new[] { 1.0, 1.15 })
            {
                data.Add(culture, scale, true);
                data.Add(culture, scale, false);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Standings_top_bar_is_not_wider_than_the_table(string cultureName, double scale, bool race)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var (bar, table) = OnSta(() =>
        {
            var scene = Scene(SampleRace.Race(), race);
            var settings = new StandingsSettings();
            var entries = Entries(settings.Info, scene, culture).Top;
            var layout = StandingsLayout.Build(settings, hasCountry: true, trendAvailable: false,
                session: new TableSessionRules(RaceSession: race, HasRating: true));
            // Borda com 10 px de cada lado; cada item com 13 px à direita (StandingsView.xaml, 12,4 px).
            var bar = 2 * 10 + entries.Sum(e => Item(e, 12.4, scale) + 13);
            return (bar * scale, layout.WidthEm * StandingsCells.Em * scale);
        });
        output.WriteLine($"{cultureName} {scale:P0} {(race ? "corrida" : "treino")}: barra {bar:0.0} · tabela {table:0.0}");
        bar.Should().BeLessThanOrEqualTo(table, $"a barra ({bar:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Relative_top_bar_is_not_wider_than_the_table(string cultureName, double scale, bool race)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var (bar, table) = OnSta(() => RelativeWidths(new RelativeSettings(), culture, scale, race));
        output.WriteLine($"{cultureName} {scale:P0} {(race ? "corrida" : "treino")}: barra {bar:0.0} · tabela {table:0.0}");
        bar.Should().BeLessThanOrEqualTo(table, $"a barra ({bar:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}");
    }

    [Fact]
    public void Measurement_catches_a_bar_that_widens_the_box()
    {
        // Controle: os 13 itens no topo do Relative passam da tabela. Sem isso, uma medida errada (fonte que não
        // carregou, texto vazio) deixaria os testes acima verdes à toa.
        var all = new RelativeSettings().Info.Select(i => i with { Position = InfoPosition.Top }).ToArray();
        var (bar, table) = OnSta(() => RelativeWidths(new RelativeSettings { Info = all }, Pt, 1.0, race: true));
        bar.Should().BeGreaterThan(table);
    }

    // ---------------------------------------------------------------- Completo (L.16)

    [Fact]
    public void Complete_standings_bars_show_conditions_on_top_and_track_and_time_below()
    {
        var (top, bottom) = OnSta(() => Bars(PackDefaults.Standings(OverlayPack.Complete).Info, SampleRace.Race(), Pt));
        output.WriteLine(string.Join(" | ", top) + " // " + string.Join(" | ", bottom));
        // O vento da corrida de exemplo, em relação ao carro (a opção padrão do Sessão); a condição sem o "Pista", que já
        // está na temperatura ao lado (L.17).
        top.Should().Equal("CORRIDA", "Pista 38°C ▲ +3°", "Ar 24°C", "Seca", "→ 12 km/h", "SOF 2,8k");
        // A posição após o pit ainda não mostra nada (cálculo 2.7, de apoiador).
        bottom.Should().Equal("Interlagos · GP", "Hora 14:32");
    }

    [Fact]
    public void Track_condition_shows_the_rain_only_above_half_a_percent()
    {
        // Como no Sessão: com 0 % a barra mostrava "Pista Seca · 0% chuva".
        OnSta(() =>
        {
            Loc.Instance.SetCulture(Pt);
            var weather = SampleRace.Race().Snapshot.Weather;
            InfoBar.WetnessText(weather with { PrecipitationPct = 0 }, Pt).Should().Be("Seca");
            InfoBar.WetnessText(weather with { PrecipitationPct = 0.4 }, Pt).Should().Be("Seca");
            InfoBar.WetnessText(weather with { Wetness = TrackWetness.ModeratelyWet, PrecipitationPct = 40 }, Pt)
                .Should().Be("Molhada · 40% chuva");
            // O texto é guardado: o mesmo valor devolve a mesma string.
            InfoBar.WetnessText(weather with { PrecipitationPct = 0 }, Pt)
                .Should().BeSameAs(InfoBar.WetnessText(weather with { PrecipitationPct = 0.2 }, Pt));
            return 0;
        });
    }

    [Fact]
    public void Complete_relative_bars_show_the_race_clock_on_top_and_your_ir_below()
    {
        // A cena de exemplo é por voltas (PAD-GER-3): as voltas restantes vão para o rodapé, antes do seu iR (decisão do
        // Guilherme, 2026-11-16).
        var (top, bottom) = OnSta(() => Bars(PackDefaults.Relative(OverlayPack.Complete).Info, SampleRace.Relative(), Pt));
        output.WriteLine(string.Join(" | ", top) + " // " + string.Join(" | ", bottom));
        top.Should().Equal("Resta 1:12:40", "Volta 41/90", "Inc 2x / 25x");
        bottom.Should().HaveCount(2);
        bottom[0].Should().Be("Faltam 50 voltas");
        bottom[1].Should().StartWith("Seu iR ");
        // Corrida por tempo: as voltas restantes não aparecem, e a volta fica sem o total.
        var timed = OnSta(() =>
        {
            var scene = SampleRace.Relative();
            var snap = scene.Snapshot;
            return Bars(PackDefaults.Relative(OverlayPack.Complete).Info,
                scene with { Snapshot = snap with { Session = snap.Session with { IsTimed = true, TotalLaps = null } } }, Pt);
        });
        output.WriteLine(string.Join(" | ", timed.Top) + " // " + string.Join(" | ", timed.Bottom));
        timed.Top.Should().Equal("Resta 1:12:40", "Volta 41", "Inc 2x / 25x");
        timed.Bottom.Should().ContainSingle().Which.Should().StartWith("Seu iR ");
    }

    [Fact]
    public void Wind_follows_the_units_and_the_session_option()
    {
        OnSta(() =>
        {
            Loc.Instance.SetCulture(Pt);
            var snap = SampleRace.Race().Snapshot;
            // Corrida de exemplo: 12 km/h vindo de 155°, com o carro a 90° do norte (docs/05 §5.14: 65°, ↗).
            snap = snap with
            {
                Weather = snap.Weather with { WindDirRad = 155 * Math.PI / 180 },
                Player = snap.Player with { YawNorthRad = 90 * Math.PI / 180 },
            };
            var kmhCar = new InfoBarOptions(Core.Formatting.SpeedUnit.Kmh, WindReference.Car);
            var kmhNorth = new InfoBarOptions(Core.Formatting.SpeedUnit.Kmh, WindReference.North);
            var mphCar = new InfoBarOptions(Core.Formatting.SpeedUnit.Mph, WindReference.Car);
            (InfoBar.ArrowRun(snap, kmhCar), InfoBar.WindValue(snap, kmhCar, Pt)).Should().Be(("↗ ", "12 km/h"));
            (InfoBar.ArrowRun(snap, kmhNorth), InfoBar.WindValue(snap, kmhNorth, Pt)).Should().Be(("↘ ", "12 km/h"));
            (InfoBar.ArrowRun(snap, mphCar), InfoBar.WindValue(snap, mphCar, Pt)).Should().Be(("↗ ", "7 mph"));
            // Fora do carro, ao norte; sem a direção do vento, só a velocidade; sem a velocidade, o item some.
            var outOfCar = snap with { Player = snap.Player with { YawNorthRad = null } };
            (InfoBar.ArrowRun(outOfCar, default), InfoBar.WindValue(outOfCar, default, Pt)).Should().Be(("↘ ", "12 km/h"));
            var noDirection = snap with { Weather = snap.Weather with { WindDirRad = null } };
            (InfoBar.ArrowRun(noDirection, default), InfoBar.WindValue(noDirection, default, Pt)).Should().Be(("", "12 km/h"));
            InfoBar.WindValue(snap with { Weather = snap.Weather with { WindSpeedMs = null } }, default, Pt).Should().BeNull();
            return 0;
        });
    }

    [Fact]
    public void Wind_arrow_goes_in_the_mono_font_that_has_it()
    {
        OnSta(() =>
        {
            // A Barlow não tem as setas (U+2190 a U+2199) e o WPF cairia numa fonte do sistema; a JetBrains Mono do app
            // tem as 8 que o Core usa. A seta vai num Run próprio, nessa fonte, com o espaço ("↗ ").
            var arrows = Enumerable.Range(0, 8).Select(i => Wind.Arrow(i * 45)[0]).ToArray();
            new Typeface(Mono, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal).TryGetGlyphTypeface(out var mono)
                .Should().BeTrue();
            arrows.Should().OnlyContain(c => mono.CharacterToGlyphMap.ContainsKey(c), "a JetBrains Mono tem as setas");
            new Typeface(Ui, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal).TryGetGlyphTypeface(out var barlow)
                .Should().BeTrue();
            arrows.Should().NotContain(c => barlow.CharacterToGlyphMap.ContainsKey(c), "por isso a seta não vai na Barlow");

            Loc.Instance.SetCulture(Pt);
            var snap = SampleRace.Race().Snapshot;
            var (top, _) = Entries(PackDefaults.Standings(OverlayPack.Complete).Info, SampleRace.Race(), Pt);
            var wind = top.Single(e => e.Key == StandingsInfo.Wind);
            (wind.Arrow, wind.Prefix, wind.Value).Should().Be(("→ ", "", "12 km/h"));
            // Sempre uma das 8 strings guardadas, sem montar texto a cada atualização.
            InfoBar.ArrowRun(snap, default).Should().BeSameAs(InfoBar.ArrowRun(snap, default));
            InfoBar.ArrowRun(snap with { Weather = snap.Weather with { WindDirRad = null } }, default).Should().BeEmpty();
            return 0;
        });
    }

    [Fact]
    public void Wind_text_is_kept_while_the_speed_does_not_change()
    {
        OnSta(() =>
        {
            // A seta gira com o carro, a cada atualização da tabela: o texto da velocidade só muda com o número inteiro.
            var snap = SampleRace.Race().Snapshot;
            var first = InfoBar.WindValue(snap, default, Pt)!;
            var turned = snap with { Player = snap.Player with { YawNorthRad = 1.234 } };
            var gust = snap with { Weather = snap.Weather with { WindSpeedMs = 12.2 / 3.6 } };
            InfoBar.WindValue(turned, default, Pt)!.Should().BeSameAs(first);
            InfoBar.WindValue(gust, default, Pt)!.Should().BeSameAs(first);
            InfoBar.WindValue(snap with { Weather = snap.Weather with { WindSpeedMs = 13 / 3.6 } }, default, Pt)!
                .Should().Be("13 km/h");
            return 0;
        });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_standings_bars_are_not_wider_than_the_table(string cultureName, double scale, bool race)
    {
        // A corrida de exemplo (a do modo edição) e o pior caso: corrida por voltas, com chuva.
        foreach (var (name, scene) in new[] { ("exemplo", SampleRace.Race()), ("por voltas, com chuva", Widest(SampleRace.Race())) })
        {
            var (top, bottom, table) = OnSta(() => CompleteStandingsWidths(CultureInfo.GetCultureInfo(cultureName), scale,
                Scene(scene, race), race));
            output.WriteLine($"{cultureName} {scale:P0} {(race ? "corrida" : "treino")}, {name}: topo {top:0.0} · rodapé {bottom:0.0} · tabela {table:0.0}");
            top.Should().BeLessThanOrEqualTo(table, $"o topo ({top:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}, {name}");
            bottom.Should().BeLessThanOrEqualTo(table, $"o rodapé ({bottom:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}, {name}");
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Complete_relative_bars_are_not_wider_than_the_table(string cultureName, double scale, bool race)
    {
        // A corrida de exemplo (por voltas desde a L.17: "Volta 41/90" e as voltas restantes no rodapé) e o pior caso, com
        // incidentes com dois dígitos e chuva. Em cima, em espanhol a 115 %, as voltas restantes passavam 6 px da tabela
        // (517 × 511); por isso foram para o rodapé, ao lado do seu iR (decisão do Guilherme, 2026-11-16).
        foreach (var (name, scene) in new[] { ("exemplo", SampleRace.Relative()), ("por voltas, com chuva", Widest(SampleRace.Relative())) })
        {
            var (top, bottom, table) = OnSta(() => CompleteRelativeWidths(CultureInfo.GetCultureInfo(cultureName), scale,
                Scene(scene, race), race));
            output.WriteLine($"{cultureName} {scale:P0} {(race ? "corrida" : "treino")}, {name}: topo {top:0.0} · rodapé {bottom:0.0} · tabela {table:0.0}");
            top.Should().BeLessThanOrEqualTo(table, $"o topo ({top:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}, {name}");
            bottom.Should().BeLessThanOrEqualTo(table, $"o rodapé ({bottom:0}) não pode alargar a tabela ({table:0}) em {cultureName} a {scale:P0}, {name}");
        }
    }

    /// <summary>Larguras, em pixels lógicos, do topo, do rodapé e da tabela do Standings do Completo (todas as colunas).</summary>
    private static (double Top, double Bottom, double Table) CompleteStandingsWidths(CultureInfo culture, double scale,
        PreviewScene scene, bool race)
    {
        var settings = PackDefaults.Standings(OverlayPack.Complete);
        var (top, bottom) = Entries(settings.Info, scene, culture);
        var layout = StandingsLayout.Build(settings, hasCountry: true, trendAvailable: false,
            session: new TableSessionRules(RaceSession: race, HasRating: true));
        // Topo em 12,4 px e rodapé em 11,4 px, os dois com a borda de 10 px de cada lado (StandingsView.xaml).
        return ((2 * 10 + top.Sum(e => Item(e, 12.4, scale) + 13)) * scale,
            (2 * 10 + bottom.Sum(e => Item(e, 11.4, scale) + 13)) * scale,
            layout.WidthEm * StandingsCells.Em * scale);
    }

    /// <summary>Larguras, em pixels lógicos, do topo (com o título), do rodapé e da tabela do Relative do Completo.</summary>
    private static (double Top, double Bottom, double Table) CompleteRelativeWidths(CultureInfo culture, double scale,
        PreviewScene scene, bool race)
    {
        var settings = PackDefaults.Relative(OverlayPack.Complete);
        var (top, table) = RelativeWidths(settings, culture, scale, race, scene);
        // Rodapé em 11,4 px, com a borda de 10 px de cada lado (RelativeView.xaml).
        var bottom = (2 * 10 + Entries(settings.Info, scene, culture).Bottom.Sum(e => Item(e, 11.4, scale) + 13)) * scale;
        return (top, bottom, table);
    }

    [Fact]
    public void Complete_bars_do_not_repeat_between_standings_and_relative()
    {
        static IEnumerable<string> Shown(IReadOnlyList<InfoItem> items) =>
            items.Where(i => i.Position != InfoPosition.Hidden).Select(i => i.Key);
        var standings = Shown(PackDefaults.Standings(OverlayPack.Complete).Info).ToList();
        var relative = Shown(PackDefaults.Relative(OverlayPack.Complete).Info).ToList();
        standings.Intersect(relative).Should().BeEmpty();
        // Os 14 itens aparecem numa das duas (a posição após o pit, no rodapé do Standings, ainda não mostra nada).
        standings.Concat(relative).Should().HaveCount(14);
    }

    /// <summary>Larguras, em pixels lógicos, da barra de cima e da tabela do Relative.</summary>
    private static (double Bar, double Table) RelativeWidths(RelativeSettings settings, CultureInfo culture, double scale, bool race,
        PreviewScene? scene = null)
    {
        scene ??= Scene(SampleRace.Relative(), race);
        var entries = Entries(settings.Info, scene, culture).Top;
        var layout = RelativeLayout.Build(settings, new StandingsSettings(), trendAvailable: false,
            session: new TableSessionRules(RaceSession: race, HasRating: true));
        // Título "RELATIVE" (14,3 px, 13 px à direita) e os itens (12 px), na borda de 10 px de cada lado
        // (RelativeView.xaml).
        var title = Text(Loc.Instance["Rel.Title"], Display, FontWeights.Bold, 14.3, scale) + 13;
        var bar = 2 * 10 + title + entries.Sum(e => Item(e, 12, scale) + 13);
        // Linha: faixa da classe (0,3 em, 1 px para fora), cada coluna com o vão de 0,5 em à esquerda e 0,8 em à
        // direita (RelativeRowView).
        var em = StandingsCells.Em;
        var row = RelativeLayout.StripeEm * em - 1
                  + layout.Columns.Sum(c => (c.WidthEm + RelativeLayout.GapEm) * em) + RelativeLayout.PaddingRightEm * em;
        return (bar * scale, row * scale);
    }

    // ---------------------------------------------------------------- Apoio

    private static readonly FontFamily Ui = OverlayText.Ui;
    private static readonly FontFamily Mono = OverlayText.Mono;
    private static readonly FontFamily Display = OverlayText.Display;

    /// <summary>
    /// Corrida por voltas (90, faltando 50) com 12 incidentes: a cena de exemplo já é por voltas (PAD-GER-3); aqui os
    /// incidentes ganham um dígito.
    /// </summary>
    private static PreviewScene LapRace(PreviewScene scene)
    {
        var snap = scene.Snapshot;
        return scene with
        {
            Snapshot = snap with
            {
                Session = snap.Session with { IsTimed = false, TotalLaps = 90 },
                State = snap.State with { LapsRemaining = 50 },
                Player = snap.Player with { IncidentCount = 12 },
            },
        };
    }

    /// <summary>
    /// O caso mais largo das barras do Completo: a corrida por voltas (<see cref="LapRace"/>) com a pista "Muito pouco
    /// molhada" e 40 % de chuva, a condição mais comprida nos três idiomas.
    /// </summary>
    private static PreviewScene Widest(PreviewScene scene)
    {
        var lap = LapRace(scene);
        var snap = lap.Snapshot;
        return lap with
        {
            Snapshot = snap with
            {
                Weather = snap.Weather with { Wetness = TrackWetness.VeryLightlyWet, PrecipitationPct = 40 },
            },
        };
    }

    /// <summary>Treino: mesma cena, sem as colunas que só valem em corrida (a tabela fica mais estreita).</summary>
    private static PreviewScene Scene(PreviewScene scene, bool race) => race ? scene
        : scene with { Snapshot = scene.Snapshot with { Session = scene.Snapshot.Session with { Kind = SessionKind.Practice } } };

    private static (string[] Top, string[] Bottom) Bars(IReadOnlyList<InfoItem> items, PreviewScene scene, CultureInfo culture,
        InfoBarOptions options = default)
    {
        var (top, bottom) = Entries(items, scene, culture, options);
        return (top.Select(Shown).ToArray(), bottom.Select(Shown).ToArray());
    }

    private static string Shown(InfoEntry e) => e.Arrow + e.Prefix + e.Value + e.Suffix;

    private static (ObservableCollection<InfoEntry> Top, ObservableCollection<InfoEntry> Bottom) Entries(
        IReadOnlyList<InfoItem> items, PreviewScene scene, CultureInfo culture, InfoBarOptions options = default)
    {
        Loc.Instance.SetCulture(culture);
        var snap = scene.Snapshot;
        var standings = StandingsBuilder.Build(snap, scene.Tracking);
        var me = standings.Classes.SelectMany(c => c.Rows).FirstOrDefault(r => r.Car.CarIdx == snap.PlayerCarIdx);
        var top = new ObservableCollection<InfoEntry>();
        var bottom = new ObservableCollection<InfoEntry>();
        InfoBar.Update(top, bottom, items, snap, standings, me, scene.TrackTempTrend, options, culture);
        return (top, bottom);
    }

    /// <summary>
    /// Um item: seta do vento (mono Medium), prefixo (Medium, herdado do overlay), valor (Bold, ou mono Medium; o título,
    /// Barlow Condensed Bold a 14,3 px) e tendência (Bold).
    /// </summary>
    private static double Item(InfoEntry e, double size, double scale) => Math.Ceiling(
        Text(e.Arrow, Mono, FontWeights.Medium, size, scale)
        + Text(e.Prefix, Ui, FontWeights.Medium, size, scale)
        + (e.IsTitle ? Text(e.Value, Display, FontWeights.Bold, 14.3, scale)
            : e.Monospace ? Text(e.Value, Mono, FontWeights.Medium, size, scale)
            : Text(e.Value, Ui, FontWeights.Bold, size, scale))
        + Text(e.Suffix, Ui, FontWeights.Bold, size, scale));

    private static double Text(string text, FontFamily family, FontWeight weight, double size, double scale) =>
        OverlayText.Width(text, family, weight, size, scale);

    private static T OnSta<T>(Func<T> body) => OverlayText.OnSta(body);
}
