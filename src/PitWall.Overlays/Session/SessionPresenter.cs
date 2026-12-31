using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Session;

/// <summary>O que o overlay precisa além do snapshot: tendência da pista, voltas estimadas e a força do grid.</summary>
/// <param name="TimedLapsLeft">Corrida por tempo: suas voltas restantes pela estimativa de 5.2.</param>
public sealed record SessionContext(
    RaceSnapshot Snapshot,
    TempTrend? Trend,
    double? TimedLapsLeft,
    double Sof,
    int Drivers);

/// <param name="Short">Rótulo curto do layout horizontal.</param>
/// <param name="WindDegrees">Só no vento: ângulo da seta (0 = para cima).</param>
public sealed record SessionTile(
    string Key,
    string Label,
    string Short,
    string Value,
    string Sub,
    Tone ValueTone,
    Tone SubTone,
    double? WindDegrees = null);

/// <summary>Tudo que o overlay mostra, já em texto (docs/04 §5, mockup Session.dc.html).</summary>
/// <param name="Track">"Interlagos · GP" no cartão; o layout horizontal usa só <paramref name="TrackShort"/>.</param>
public sealed record SessionDisplay(string Track, string TrackShort, string SessionType, IReadOnlyList<SessionTile> Tiles);

/// <summary>Monta os itens do Sessão e clima. Separado da tela para ser testado com os exemplos do mockup.</summary>
public static class SessionPresenter
{
    public const string Time = "time";
    public const string Laps = "laps";
    public const string TrackTemp = "track";
    public const string AirTemp = "air";
    public const string Wind = "wind";
    public const string Wet = "wet";
    public const string Humidity = "humidity";
    public const string Sof = "sof";
    public const string TimeOfDay = "tod";

    public static SessionDisplay Build(SessionContext ctx, SessionSettings settings, UnitSettings units, CultureInfo culture)
    {
        var snap = ctx.Snapshot;
        var session = snap.Session;
        var weather = snap.Weather;
        var items = settings.Items;
        var loc = Loc.Instance;
        var tiles = new List<SessionTile>();

        if (items.TimeRemaining && SessionClock.Remaining(snap) is { } remaining)
        {
            // Sem a legenda parada "corrida por tempo" (PAD-SES-2): o rótulo já diz o que é.
            tiles.Add(new SessionTile(Time, loc["Ses.Time"], loc["Ses.TimeShort"], RaceFormat.Duration(remaining),
                "", Tone.Normal, Tone.Muted));
        }

        if (items.LapsRemaining && LapsTile(ctx, culture) is { } laps)
            tiles.Add(laps);

        if (items.Temperatures && weather.TrackTempC is { } track)
        {
            var (sub, tone) = items.Trend ? Trend(ctx.Trend, units.Temperature, culture) : ("", Tone.Muted);
            tiles.Add(new SessionTile(TrackTemp, loc["Ses.TrackTemp"], loc["Ses.TrackShort"],
                Temperature(track, units.Temperature, culture), sub, Tone.Normal, tone));
        }
        if (items.Temperatures && weather.AirTempC is { } air)
        {
            tiles.Add(new SessionTile(AirTemp, loc["Ses.AirTemp"], loc["Ses.AirShort"],
                Temperature(air, units.Temperature, culture), "", Tone.Normal, Tone.Muted));
        }

        if (items.Wind && weather.WindSpeedMs is { } windSpeed)
        {
            // Sem a direção do carro (fora do carro), a seta passa a apontar em relação ao norte: a mesma conta das barras
            // do Standings e do Relative (Wind.ArrowDegrees). A legenda só diz quando a seta é ao norte: "em relação ao seu
            // carro", o padrão, era uma legenda parada (PAD-SES-2).
            var toCar = settings.Wind == WindReference.Car && snap.Player.YawNorthRad is not null;
            var angle = Core.Calc.Wind.ArrowDegrees(weather.WindDirRad, snap.Player.YawNorthRad, toCar);
            var speed = Units.Speed(windSpeed, units.Speed).ToString("0", culture) + " " + Units.Symbol(units.Speed);
            tiles.Add(new SessionTile(Wind, loc["Ses.Wind"], loc["Ses.Wind"], speed,
                angle is null || toCar ? "" : loc["Ses.WindNorth"], Tone.Normal, Tone.Muted, angle));
        }

        if (items.Wetness && weather.Wetness != TrackWetness.Unknown)
        {
            var sub = new List<string>();
            if (weather.Skies is >= 0 and <= 3)
                sub.Add(loc["Sky." + weather.Skies.Value]);
            if (weather.PrecipitationPct is > Precipitation.ShownAbovePct and var rain)
                sub.Add(loc.Format("Std.Info.Rain", rain.ToString("0", culture)));
            var wet = weather.Wetness > TrackWetness.MostlyDry;
            tiles.Add(new SessionTile(Wet, loc["Ses.Condition"], loc["Ses.ConditionShort"], loc["Wet." + weather.Wetness],
                string.Join(" · ", sub), wet ? Tone.Cool : Tone.Normal, Tone.Muted));
        }

        if (items.Humidity && weather.HumidityPct is { } humidity)
        {
            tiles.Add(new SessionTile(Humidity, loc["Ses.Humidity"], loc["Ses.HumidityShort"],
                humidity.ToString("0", culture) + "%", "", Tone.Normal, Tone.Muted));
        }

        if (items.Sof && ctx.Sof > 0)
        {
            tiles.Add(new SessionTile(Sof, "SOF", "SOF", RaceFormat.Thousands(ctx.Sof, culture),
                loc.Format("Ses.Drivers", ctx.Drivers), Tone.Normal, Tone.Muted));
        }

        if (items.TimeOfDay && snap.State.TimeOfDaySec is { } tod)
        {
            tiles.Add(new SessionTile(TimeOfDay, loc["Ses.TimeOfDay"], loc["Ses.TimeOfDayShort"],
                TimeSpan.FromSeconds(tod % 86400).ToString(@"hh\:mm", culture), "", Tone.Normal, Tone.Muted));
        }

        var trackShort = items.Track ? session.TrackName : "";
        var trackFull = items.Track ? TrackNames.Display(session) : "";
        var type = items.SessionType && session.Kind != SessionKind.Unknown
            ? loc["Session." + session.Kind].ToUpper(culture)
            : "";
        return new SessionDisplay(trackFull, trackShort, type, tiles);
    }

    /// <summary>"▲ +3° nos últimos 20 min" (esquentando, laranja) / "▼ −4° …" (esfriando, azul).</summary>
    public static (string Text, Tone Tone) Trend(TempTrend? trend, TemperatureUnit unit, CultureInfo culture)
    {
        if (trend is null)
            return ("", Tone.Muted);
        var loc = Loc.Instance;
        var minutes = Math.Max(1, (int)Math.Round(trend.SpanMinutes));
        if (TrendValue(trend, unit, culture) is not { } value)
            return (loc.Format("Ses.TrendSteady", minutes), Tone.Muted);
        return (loc.Format("Ses.TrendText", value.Text, minutes), value.Tone);
    }

    /// <summary>
    /// A variação da tendência sem o grau: "▲ +3" (esquentando, laranja) / "▼ −4" (esfriando, azul); nula sem tendência
    /// ou com a pista estável (menos de meio grau). É o mesmo valor do Sessão e da barra do Standings e do Relative.
    /// </summary>
    public static (string Text, Tone Tone)? TrendValue(TempTrend? trend, TemperatureUnit unit, CultureInfo culture)
    {
        if (trend is null)
            return null;
        var delta = Math.Round(Units.TemperatureDelta(trend.DeltaC, unit), MidpointRounding.AwayFromZero);
        if (delta == 0)
            return null;
        return ((delta > 0 ? "▲ +" : "▼ −") + Math.Abs(delta).ToString("0", culture), delta > 0 ? Tone.Warm : Tone.Cool);
    }

    private static SessionTile? LapsTile(SessionContext ctx, CultureInfo culture)
    {
        var snap = ctx.Snapshot;
        var loc = Loc.Instance;
        if (snap.Session.Kind == SessionKind.Race && snap.Session.IsTimed)
        {
            return ctx.TimedLapsLeft is { } left
                ? new SessionTile(Laps, loc["Ses.Laps"], loc["Ses.LapsShort"], "~" + Math.Ceiling(left - 1e-9).ToString("0", culture),
                    loc["Ses.LapsEstimated"], Tone.Normal, Tone.Muted)
                : null;
        }
        return snap.State.LapsRemaining is { } laps
            ? new SessionTile(Laps, loc["Ses.Laps"], loc["Ses.LapsShort"], laps.ToString(culture), "", Tone.Normal, Tone.Muted)
            : null;
    }

    private static string Temperature(double celsius, TemperatureUnit unit, CultureInfo culture) =>
        Units.Temperature(celsius, unit).ToString("0", culture) + Units.Symbol(unit);
}
