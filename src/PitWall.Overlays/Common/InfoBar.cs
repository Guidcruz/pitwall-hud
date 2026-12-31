using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Standings;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Common;

/// <summary>
/// O que as barras precisam de fora do overlay: as unidades de velocidade e de temperatura (Configurações › Unidades) e
/// para onde a seta do vento aponta (a opção do Sessão, "Ao meu carro" ou "Ao norte"). O valor padrão é km/h e °C, ao
/// carro.
/// </summary>
public readonly record struct InfoBarOptions(SpeedUnit Speed, WindReference Wind,
    TemperatureUnit Temperature = TemperatureUnit.Celsius);

/// <summary>
/// Itens de informação do topo/rodapé, os mesmos 14 no Standings e no Relative (docs/04 §1 · Aba Informações),
/// cada overlay com a sua configuração.
/// </summary>
internal static class InfoBar
{
    private static readonly SolidColorBrush TextBrush = StandingsCells.Brush(0xE8EAEE);
    private static readonly List<Shown> Top = new();
    private static readonly List<Shown> Bottom = new();

    // Tendência da pista já em texto: o objeto da tendência só muda a cada 30 s (TrackTempTrendTracker), e o texto é
    // refeito só quando ele ou o idioma mudam, não a cada atualização da tabela.
    private static TempTrend? _trendFor;
    private static CultureInfo? _trendCulture;
    private static TemperatureUnit _trendUnit;
    private static string _trendText = "";
    private static Brush _trendBrush = TextBrush;

    // Velocidade do vento já em texto ("12 km/h"): refeita só quando o número inteiro, a unidade ou o idioma mudam. A
    // seta é uma das 8 strings guardadas no Core (Wind.Arrow).
    private static readonly CachedText<(long Speed, SpeedUnit Unit, CultureInfo Culture)> WindText = new();

    // Condição da pista já em texto, pelo mesmo motivo (o item fica ligado no Completo).
    private static readonly CachedText<(TrackWetness Wetness, long Rain, CultureInfo Culture)> WetnessCache = new();

    // Temperaturas já em texto ("38°C" ou "100°F"): refeitas só quando o número inteiro, a unidade ou o idioma mudam (antes,
    // a cada atualização da tabela).
    private static readonly CachedText<(long Value, TemperatureUnit Unit, CultureInfo Culture)> TrackTempText = new();
    private static readonly CachedText<(long Value, TemperatureUnit Unit, CultureInfo Culture)> AirTempText = new();

    // As 8 setas do Core já com o espaço que as separa da velocidade ("↗ "), para o Run da fonte mono: montadas uma vez.
    private static readonly Dictionary<string, string> ArrowRuns =
        Enumerable.Range(0, 8).Select(i => Wind.Arrow(i * 45)).ToDictionary(a => a, a => a + " ");

    private readonly record struct Shown(string Key, string Arrow, string Pre, string Val, Brush Color, bool Mono, string Suffix,
        Brush SuffixColor, bool Title);

    /// <summary>Atualiza as listas do topo e do rodapé; retorna se cada uma tem itens.</summary>
    /// <param name="trend">Tendência da temperatura da pista (docs/05 §5.13), mostrada ao lado dela; nula sem tendência.</param>
    /// <param name="options">Unidade de velocidade e referência da seta do vento.</param>
    public static (bool HasTop, bool HasBottom) Update(ObservableCollection<InfoEntry> topTarget,
        ObservableCollection<InfoEntry> bottomTarget, IReadOnlyList<InfoItem> items, RaceSnapshot snap,
        Core.Calc.Standings standings, StandingsRow? me, TempTrend? trend, InfoBarOptions options, CultureInfo culture)
    {
        // Reaproveitadas: só a thread da interface chama (Standings e Relative, um de cada vez).
        var top = Top;
        var bottom = Bottom;
        top.Clear();
        bottom.Clear();
        foreach (var info in items)
        {
            if (info.Position == InfoPosition.Hidden || InfoValue(info.Key, snap, standings, me, options, culture) is not { } v)
                continue;
            var (suffix, suffixColor) = info.Key == StandingsInfo.TrackTemp
                ? TrendSuffix(trend, options.Temperature, culture)
                : ("", TextBrush);
            var arrow = info.Key == StandingsInfo.Wind ? ArrowRun(snap, options) : "";
            // O tipo de sessão, em cima, faz o papel de título (PAD-GER-1): o Standings o desenha como os outros títulos.
            var title = info.Key == StandingsInfo.SessionType && info.Position == InfoPosition.Top;
            (info.Position == InfoPosition.Top ? top : bottom)
                .Add(new Shown(info.Key, arrow, v.Pre, v.Val, v.Color, v.Mono, suffix, suffixColor, title));
        }
        Sync(topTarget, top);
        Sync(bottomTarget, bottom);
        return (topTarget.Count > 0, bottomTarget.Count > 0);
    }

    /// <summary>
    /// " ▲ +3°" depois da temperatura da pista: o valor e as cores do Sessão (<see cref="Session.SessionPresenter.TrendValue"/>),
    /// sem o "nos últimos 20 min"; vazio sem tendência ou com a pista estável. Na unidade das Configurações, como a
    /// temperatura da barra.
    /// </summary>
    public static (string Text, Brush Color) TrendSuffix(TempTrend? trend, TemperatureUnit unit, CultureInfo culture)
    {
        if (!ReferenceEquals(trend, _trendFor) || !ReferenceEquals(culture, _trendCulture) || unit != _trendUnit)
        {
            _trendFor = trend;
            _trendCulture = culture;
            _trendUnit = unit;
            var value = Session.SessionPresenter.TrendValue(trend, unit, culture);
            _trendText = value is { } v ? " " + v.Text + "°" : "";
            _trendBrush = value is { } t ? ToneBrushes.Get(t.Tone) : TextBrush;
        }
        return (_trendText, _trendBrush);
    }

    /// <summary>
    /// Vento: a velocidade em negrito ("12 km/h"), nas unidades das Configurações; a seta vai antes, no Run da fonte mono
    /// (<see cref="ArrowRun"/>). Nulo sem a velocidade.
    /// </summary>
    public static string? WindValue(RaceSnapshot snap, InfoBarOptions options, CultureInfo culture)
    {
        if (snap.Weather.WindSpeedMs is not { } ms)
            return null;
        var speed = (long)Math.Round(Units.Speed(ms, options.Speed), MidpointRounding.AwayFromZero);
        return WindText.Get((speed, options.Speed, culture), 0, 0,
            static (v, _) => v.Speed.ToString(v.Culture) + " " + Units.Symbol(v.Unit));
    }

    /// <summary>
    /// A seta do vento (uma das 8 do Core), a mesma conta do Sessão (docs/05 §5.14: ao carro sem a direção do carro vira
    /// ao norte), ou vazio sem a direção do vento.
    /// </summary>
    private static string WindArrow(RaceSnapshot snap, InfoBarOptions options) =>
        Wind.ArrowDegrees(snap.Weather.WindDirRad, snap.Player.YawNorthRad, options.Wind == WindReference.Car) is { } angle
            ? Wind.Arrow(angle)
            : "";

    /// <summary>
    /// O texto do Run da seta, na fonte mono do app (JetBrains Mono, que tem as setas; a Barlow não tem): a seta com o
    /// espaço ("↗ "), ou vazio sem a direção do vento. Sempre uma das 8 strings guardadas.
    /// </summary>
    public static string ArrowRun(RaceSnapshot snap, InfoBarOptions options) =>
        ArrowRuns.TryGetValue(WindArrow(snap, options), out var run) ? run : "";

    /// <summary>
    /// "Seca", ou "Molhada · 40% chuva": a chuva só aparece acima de 0,5 %, como no Sessão (antes a barra mostrava
    /// "Seca · 0% chuva"). Refeito só quando a condição, a chuva arredondada ou o idioma mudam.
    /// </summary>
    public static string WetnessText(WeatherState weather, CultureInfo culture)
    {
        var rain = weather.PrecipitationPct is > Precipitation.ShownAbovePct and var pct ? (long)Math.Round(pct, MidpointRounding.AwayFromZero) : -1;
        return WetnessCache.Get((weather.Wetness, rain, culture), 0, 0, static (v, _) =>
        {
            var loc = Loc.Instance;
            var text = loc["Wet." + v.Wetness];
            return v.Rain < 0 ? text : text + " · " + loc.Format("Std.Info.Rain", v.Rain.ToString(v.Culture));
        });
    }

    /// <summary>
    /// "38°C" ou "100°F", nas unidades das Configurações, como o Sessão (antes, a barra escrevia "°C" fixo): a temperatura
    /// convertida e arredondada sem casas. O texto fica guardado em <paramref name="cache"/> até o número mudar.
    /// </summary>
    private static string Temperature(CachedText<(long Value, TemperatureUnit Unit, CultureInfo Culture)> cache, double celsius,
        TemperatureUnit unit, CultureInfo culture)
    {
        var value = (long)Math.Round(Units.Temperature(celsius, unit), MidpointRounding.AwayFromZero);
        return cache.Get((value, unit, culture), 0, 0,
            static (v, _) => v.Value.ToString(v.Culture) + Units.Symbol(v.Unit));
    }

    public static (string Pre, string Val, Brush Color, bool Mono)? InfoValue(string key, RaceSnapshot snap,
        Core.Calc.Standings standings, StandingsRow? me, InfoBarOptions options, CultureInfo culture)
    {
        var session = snap.Session;
        var loc = Loc.Instance;
        return key switch
        {
            StandingsInfo.Track => ("", TrackNames.Display(session), TextBrush, false),
            // Título (PAD-GER-1): na cor do texto, como "RELATIVE" e "COMBUSTÍVEL" (antes, no acento).
            StandingsInfo.SessionType => ("", loc["Session." + session.Kind].ToUpper(culture), TextBrush, false),
            // "Resta 1:12:40": o rótulo antes do valor, como nos outros itens e no Sessão (L.17).
            StandingsInfo.TimeRemaining => SessionClock.Remaining(snap) is { } t
                ? (loc["Std.Info.TimeLeft"], RaceFormat.Duration(t), TextBrush, true) : null,
            StandingsInfo.LapsRemaining => snap.State.LapsRemaining is { } laps && !session.IsTimed
                ? (loc["Std.Info.LapsPrefix"], loc.Format("Std.Info.LapsValue", laps), TextBrush, false) : null,
            StandingsInfo.Lap => snap.Player.Lap > 0
                ? (loc["Std.Info.Lap"], session.TotalLaps is { } total
                    ? $"{snap.Player.Lap}/{total}" : snap.Player.Lap.ToString(culture), TextBrush, false) : null,
            StandingsInfo.TrackTemp => snap.Weather.TrackTempC is { } tt
                ? (loc["Std.Info.TrackTemp"], Temperature(TrackTempText, tt, options.Temperature, culture), TextBrush, false) : null,
            StandingsInfo.AirTemp => snap.Weather.AirTempC is { } at
                ? (loc["Std.Info.AirTemp"], Temperature(AirTempText, at, options.Temperature, culture), TextBrush, false) : null,
            // Só o valor ("Seca"): ao lado de "Pista 38°C", o prefixo "Pista" se repetia (L.17).
            StandingsInfo.Wetness => snap.Weather.Wetness != TrackWetness.Unknown
                ? ("", WetnessText(snap.Weather, culture), TextBrush, false) : null,
            StandingsInfo.TimeOfDay => snap.State.TimeOfDaySec is { } tod
                ? (loc["Std.Info.TimeOfDay"], TimeSpan.FromSeconds(tod % 86400).ToString(@"hh\:mm", culture), TextBrush, false) : null,
            StandingsInfo.Sof => standings.Sof > 0 ? ("SOF", RaceFormat.Thousands(standings.Sof, culture), TextBrush, false) : null,
            StandingsInfo.Incidents => ("Inc", session.IncidentLimit is { } limit
                ? $"{snap.Player.IncidentCount}x / {limit}x" : $"{snap.Player.IncidentCount}x", TextBrush, false),
            StandingsInfo.MyIRating => me?.IRatingDelta is { } delta
                ? (loc["Std.Info.MyIRating"], RaceFormat.Signed(delta, culture), GainBrush(Math.Round(delta)), false) : null,
            // A seta vai no Run da fonte mono (ArrowRun), antes do valor; aqui só a velocidade.
            StandingsInfo.Wind => WindValue(snap, options, culture) is { } speed ? ("", speed, TextBrush, false) : null,
            _ => null, // projeção após o pit: cálculo 2.7
        };
    }

    private static void Sync(ObservableCollection<InfoEntry> target, List<Shown> wanted)
    {
        if (!SameKeys(target, wanted))
        {
            target.Clear();
            foreach (var w in wanted)
                target.Add(new InfoEntry(w.Key));
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            // "Pista" + " ": só monta a string nova quando o prefixo muda (antes, a cada atualização).
            if (!IsPrefix(target[i].Prefix, wanted[i].Pre))
                target[i].Prefix = wanted[i].Pre.Length > 0 ? wanted[i].Pre + " " : "";
            target[i].Arrow = wanted[i].Arrow;
            target[i].Value = wanted[i].Val;
            target[i].ValueForeground = wanted[i].Color;
            target[i].Monospace = wanted[i].Mono;
            target[i].Suffix = wanted[i].Suffix;
            target[i].SuffixForeground = wanted[i].SuffixColor;
            target[i].IsTitle = wanted[i].Title;
        }
    }

    /// <summary>O prefixo mostrado já é <paramref name="pre"/> seguido de espaço (ou vazio, sem prefixo)?</summary>
    private static bool IsPrefix(string shown, string pre) =>
        pre.Length == 0
            ? shown.Length == 0
            : shown.Length == pre.Length + 1 && shown[^1] == ' ' && shown.StartsWith(pre, StringComparison.Ordinal);

    private static bool SameKeys(ObservableCollection<InfoEntry> target, List<Shown> wanted)
    {
        if (target.Count != wanted.Count)
            return false;
        for (var i = 0; i < wanted.Count; i++)
        {
            if (target[i].Key != wanted[i].Key)
                return false;
        }
        return true;
    }

    public static Brush GainBrush(double value) =>
        value > 0 ? Resource("RaceGain") : value < 0 ? Resource("RaceLoss") : Resource("RaceNeutral");

    /// <summary>Cor do tema; cinza sem ela (ou sem o app, nos testes que medem a barra).</summary>
    public static Brush Resource(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
}
