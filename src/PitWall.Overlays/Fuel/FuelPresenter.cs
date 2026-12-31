using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Overlays.Common;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Fuel;

/// <summary>O que o overlay precisa saber da corrida, já tirado do snapshot.</summary>
/// <param name="TotalLaps">Voltas da corrida; em corrida por tempo, a estimativa (5.2); nulo se não dá para saber.</param>
/// <param name="Average">Consumo médio por volta (ou a estimativa por L/h), nulo sem dados.</param>
/// <param name="TestStintLaps">Treino: voltas desde a saída do box.</param>
/// <param name="Standing">Para a posição após o pit: seu gap e posição na classe e os gaps dos outros carros da classe.</param>
/// <param name="ValidLaps">Voltas válidas suas nesta sessão: a estratégia espera 2 (docs/11 · largada).</param>
/// <param name="Planner">Antes da largada de uma corrida: o que o planejador precisa; nulo depois da largada.</param>
/// <param name="PitMenu">O menu de pit do jogo (docs/05 §5.1.9); nulo quando o jogo não informa.</param>
public sealed record FuelContext(
    SessionKind Kind,
    double FuelLiters,
    double CapacityLiters,
    double UsableCapacity,
    int Lap,
    double LapPct,
    double? TotalLaps,
    bool TotalLapsEstimated,
    double? Average,
    bool AverageEstimated,
    double? LastLapFuel,
    int? TestStintLaps,
    bool MandatoryStop,
    (double MyGap, int MyPosition, IReadOnlyList<(int CarIdx, double Gap)> Rivals)? Standing,
    int ValidLaps = 0,
    PlannerContext? Planner = null,
    PitServiceRequest? PitMenu = null);

/// <summary>O planejador pré-corrida (docs/05 §5.1.8).</summary>
/// <param name="CarTrack">"Ferrari 296 GT3 · Interlagos GP".</param>
/// <param name="Saved">Consumo salvo desta combinação; nulo = ainda não correu com ela (o cartão explica).</param>
/// <param name="RaceTimeSec">Corrida por tempo: a duração; nulo em corrida por voltas.</param>
public sealed record PlannerContext(string CarTrack, SavedConsumption? Saved, double? RaceTimeSec);

/// <summary>Um cartão da estratégia: "Parar cedo · V56", "P9 (−3)", "+82,3 L · ~47s parado · …", conselho.</summary>
/// <param name="Highlight">Contorno verde: poupar compensa.</param>
public sealed record StrategyCard(string Title, string Head, Tone HeadTone, bool Highlight, string Line, string Note);

/// <summary>O cartão do planejador, já em texto.</summary>
/// <param name="Message">Sem consumo salvo: no lugar dos números, explica que o planejador aprende a cada corrida.</param>
public sealed record PlannerDisplay(
    string CarTrack,
    string ConsumptionLabel,
    string Consumption,
    string ConsumptionSub,
    string Race,
    string RaceSub,
    string Stops,
    string StopsSub,
    string Start,
    string StartNote,
    string Message = "")
{
    public bool HasNumbers => Message.Length == 0;
}

public sealed record FuelStat(string Key, string Label, string Value, string Sub, Tone ValueTone, Tone SubTone);

public sealed record CompactItem(string Label, string Value, Tone Tone);

/// <summary>Tudo que o overlay mostra, já em texto (docs/04 §3, mockup Fuel.dc.html).</summary>
/// <param name="Alert">Combustível baixo ou última volta para parar, mesmo com a barra vermelha e a faixa desligadas (aviso sonoro).</param>
/// <param name="AddText">A frase inteira da caixa de pit ("Abastecer 82,3 L").</param>
/// <param name="AddBefore">
/// A mesma frase partida em volta do número, para o número sair grande ("Abastecer " · "82,3 L" · ""). Sem número
/// ("Sem parada necessária"), a frase inteira fica aqui e <paramref name="AddValue"/> vem vazio.
/// </param>
/// <param name="MenuText">"no menu: 60 L" / "no menu: sem abastecer"; vazio sem nada a comparar.</param>
/// <param name="MenuWarn">Em vermelho: o menu põe menos que o necessário ou está sem abastecer.</param>
/// <param name="ShowPitMath">
/// A conta da posição após o pit (o selo "cruzado com o Standings" e as linhas da perda e sem pneus): só com "Mostrar a
/// conta" ligado (PAD-FUEL-2).
/// </param>
public sealed record FuelDisplay(
    string LapLine,
    bool BoxBanner,
    string BoxText,
    string FuelText,
    string CapacityText,
    string PercentText,
    double Fill,
    bool Low,
    IReadOnlyList<FuelStat> Stats,
    bool ShowPitBox,
    string PitHead,
    string AddText,
    string WindowText,
    bool ShowProjection,
    bool ShowPitMath,
    string ProjectionText,
    string ProjectionBreak,
    string ProjectionAlt,
    IReadOnlyList<CompactItem> Compact,
    FuelPlan? Plan,
    bool Alert,
    bool ShowStrategy = false,
    bool StrategyBelow = false,
    IReadOnlyList<StrategyCard>? Strategy = null,
    string StrategyMessage = "",
    PlannerDisplay? PreRace = null,
    string AddBefore = "",
    string AddValue = "",
    string AddAfter = "",
    string MenuText = "",
    bool MenuWarn = false);

/// <summary>
/// Escolhe os textos de cada estado do Combustível: na corrida, combustível baixo, sem parada, no limite, parada
/// obrigatória, treino (docs/11) e sem dados. Separado da tela para ser testado com os exemplos do mockup.
/// </summary>
public static class FuelPresenter
{
    /// <summary>Precisa de tantas voltas válidas para comparar estratégias (docs/11 · largada).</summary>
    public const int StrategyMinLaps = 2;

    /// <param name="unit">Litros ou galões (Configurações › Unidades); toda conta continua em litros.</param>
    public static FuelDisplay Build(FuelContext c, FuelSettings s, PitLossParams pit, CultureInfo culture,
        FuelUnit unit = FuelUnit.Liters)
    {
        var loc = Loc.Instance;
        var symbol = Units.Symbol(unit);
        double U(double liters) => Units.Fuel(liters, unit);
        string L(double liters) => U(liters).ToString("0.0", culture) + " " + symbol;
        string N1(double v) => v.ToString("0.0", culture);
        string N2(double v) => v.ToString("0.00", culture);
        // Quantidades por volta, já na unidade escolhida.
        string Q2(double liters) => N2(U(liters));
        var perLap = loc[unit == FuelUnit.Gallons ? "Unit.GallonsPerLap" : "Unit.LitersPerLap"];

        var practice = c.Kind != SessionKind.Race || c.TotalLaps is null;
        var plan = !practice && c.Average is { } a
            ? FuelCalculator.Compute(new FuelInputs(c.FuelLiters, a, c.Lap, c.LapPct, c.TotalLaps!.Value, s.MarginLaps,
                c.UsableCapacity, c.MandatoryStop))
            : null;
        var lapsTank = FuelCalculator.LapsInTank(c.FuelLiters, c.Average);
        var low = FuelCalculator.IsLow(lapsTank, s.WarnLapsInTank, plan?.Finishes ?? false);

        var lapLine = practice || c.TotalLaps is null
            ? loc.Format("Fuel.LapOnly", c.Lap)
            : loc.Format("Fuel.LapOf", c.Lap, (c.TotalLapsEstimated ? "~" : "") + Math.Round(c.TotalLaps.Value).ToString(culture));

        // ---- Estatísticas (grade de 2 colunas) ----
        var stats = new List<FuelStat>();
        var avgSub = c.AverageEstimated ? loc["Fuel.Sub.Estimated"]
            : s.AverageLaps > 0 ? loc.Format("Fuel.Sub.LastN", s.AverageLaps) : loc["Fuel.Sub.WholeRace"];
        if (s.Items.LapsInTank)
        {
            var sub = lapsTank is null ? loc["Fuel.Sub.NoData"]
                : plan?.Finishes == true ? loc["Fuel.Sub.ToFlag"]
                : low ? loc["Fuel.Sub.BelowWarning"]
                : c.AverageEstimated ? loc["Fuel.Sub.Estimated"] : loc["Fuel.Sub.AtAverage"];
            stats.Add(new("lapsTank", loc["Fuel.Stat.LapsInTank"], lapsTank is { } v ? N1(v) : "—", sub,
                low ? Tone.Bad : Tone.Normal, Tone.Muted));
        }
        if (s.Items.Average)
            stats.Add(new("avg", loc["Fuel.Stat.Average"], c.Average is { } v ? $"{Q2(v)} {perLap}" : "—",
                c.Average is null ? loc["Fuel.Sub.NoData"] : avgSub, Tone.Normal, Tone.Muted));
        if (s.Items.LastLap)
        {
            var diff = c.LastLapFuel is { } last && c.Average is { } av ? Math.Round(last - av, 2) : (double?)null;
            stats.Add(new("last", loc["Fuel.Stat.LastLap"], c.LastLapFuel is { } l ? Q2(l) + " " + symbol : "—",
                diff is { } d ? loc.Format("Fuel.Sub.VsAverage", (d >= 0 ? "+" : "−") + Q2(Math.Abs(d))) : "",
                Tone.Normal, diff > 0 ? Tone.Bad : Tone.Good));
        }
        if (practice)
        {
            if (c.TestStintLaps is { } stint)
                stats.Add(new("stint", loc["Fuel.Stat.TestStint"], loc.Format("Unit.LapsShort", stint),
                    loc["Fuel.Sub.SincePit"], Tone.Normal, Tone.Muted));
        }
        else if (plan is not null)
        {
            if (s.Items.LapsRemaining)
                stats.Add(new("lapsLeft", loc["Fuel.Stat.LapsLeft"], (c.TotalLapsEstimated ? "~" : "") + N1(plan.LapsLeft),
                    c.TotalLapsEstimated ? loc["Fuel.Sub.Estimated"] : loc["Fuel.Sub.UntilFlag"], Tone.Normal, Tone.Muted));
            if (s.Items.Stops)
                stats.Add(new("stops", loc["Fuel.Stat.Stops"], plan.Stops.ToString(culture),
                    plan.Mandatory ? loc["Fuel.Sub.Mandatory"]
                    : plan.NeedSave ? loc["Fuel.Sub.OrNoneSaving"]
                    : plan.Stops == 0 ? loc["Fuel.Sub.NoStop"]
                    : plan.Stops == 1 ? loc["Fuel.Sub.OneStop"] : loc["Fuel.Sub.Stops"], Tone.Normal, Tone.Muted));
            if (s.Items.Stretch)
                stats.Add(new("stretch", loc["Fuel.Stat.Stretch"],
                    plan.StretchStatus == StretchStatus.Ok ? $"{Q2(plan.Stretch)} {perLap}" : "—",
                    plan.StretchStatus switch
                    {
                        StretchStatus.NotNeeded => loc["Fuel.Sub.NotNeeded"],
                        StretchStatus.OutOfReach => loc["Fuel.Sub.OutOfReach"],
                        _ => loc.Format("Fuel.Sub.StretchPlus", Q2(c.Average!.Value - plan.Stretch)),
                    }, Tone.Normal, Tone.Muted));
        }

        // ---- Caixa de pit ----
        var showPitBox = plan is not null && (s.Items.Add || s.Items.Window || s.Items.PositionAfterPit);
        string pitHead = "", addText = "", windowText = "", addBefore = "", addValue = "", addAfter = "", menuText = "";
        var menu = PitMenuFuel.None;
        if (plan is not null)
        {
            var stopsText = plan.Stops == 1 ? loc["Fuel.OneStop"] : loc.Format("Fuel.NStops", plan.Stops);
            pitHead = plan.NoStop && !plan.Mandatory ? loc["Fuel.ToFlag"] : loc["Fuel.NextPit"];
            string addKey;
            double? addLiters = null;
            if (plan.Mandatory && plan.NoStop)
                addKey = "Fuel.MandatoryNoFuel";
            else if (plan.Mandatory)
                (addKey, addLiters) = ("Fuel.MandatorySplash", plan.Add);
            else if (plan.NoStop)
                addKey = "Fuel.NoStop";
            else if (plan.NeedSave)
                addKey = "Fuel.CanSave";
            else if (plan.MultiStop)
                (addKey, addLiters) = ("Fuel.FillUp", plan.NextAdd);
            else
                (addKey, addLiters) = ("Fuel.Add", plan.Add);
            addText = addLiters is { } liters ? loc.Format(addKey, L(liters)) : loc[addKey];
            // A resposta grande é o número (docs/04 §3): a frase é partida em volta dele, nos três idiomas.
            (addBefore, addValue, addAfter) = addLiters is { } big
                ? AroundValue(loc[addKey], L(big).Replace(' ', ' '))
                : (addText, "", "");

            // O que está marcado no menu de pit, ao lado do número (docs/05 §5.1.9), com 1 casa na unidade
            // mostrada: o que aparece igual não fica vermelho, também em galões.
            menu = PitMenu.Compare(PitMenu.Need(plan), c.PitMenu, unit == FuelUnit.Gallons ? Units.LitersPerGallon : 1);
            menuText = menu.State switch
            {
                PitMenuFuelState.Unchecked => loc["Fuel.MenuNoFuel"],
                PitMenuFuelState.Enough or PitMenuFuelState.Short => loc.Format("Fuel.Menu",
                    U(menu.MenuLiters).ToString("0.#", culture) + " " + symbol),
                _ => "",
            };
            windowText = plan.Mandatory
                ? loc.Format("Fuel.MandatoryWindow", plan.WindowEnd)
                  + (plan.NoStop ? loc.Format("Fuel.MandatorySpare", L(Math.Max(0, plan.FinishSpare))) : "")
                : plan.NoStop ? loc.Format("Fuel.Spare", L(Math.Max(0, plan.FinishSpare)), N1(plan.FinishSpareLaps))
                : plan.NeedSave ? loc.Format("Fuel.SaveTarget", $"{Q2(plan.TargetToFinish)} {perLap}",
                    Q2(c.Average!.Value - plan.TargetToFinish), L(Math.Max(1, plan.Add)))
                : plan.StopAsap ? $"{loc["Fuel.StopAsap"]} · {stopsText}"
                : plan.MultiStop ? $"{loc.Format("Fuel.WindowNext", plan.WindowStart, plan.WindowEnd)} · {stopsText}"
                : plan.WindowEnd == plan.WindowStart ? $"{loc.Format("Fuel.LastPossible", plan.WindowStart)} · {stopsText}"
                : $"{loc.Format("Fuel.Window", plan.WindowStart, plan.WindowEnd)} · {stopsText}";
        }

        // ---- Posição após o pit (grátis no Combustível, docs/05 §5.6) ----
        var showProjection = plan is not null && s.Items.PositionAfterPit && c.Standing is not null
                             && (plan.Mandatory || (!plan.NoStop && !plan.NeedSave));
        string projText = "", projBreak = "", projAlt = "";
        if (showProjection && plan is not null && c.Standing is { } st)
        {
            var add = plan.MultiStop ? plan.NextAdd : plan.Add;
            var loss = PitStopModel.Loss(add, true, pit);
            var withTires = PitStopModel.Project(st.MyGap, st.MyPosition, st.Rivals, loss);
            string Pos(PitProjection p) => $"P{p.Position} ({(p.Delta > 0 ? "−" + p.Delta : p.Delta < 0 ? "+" + -p.Delta : "=")})";
            projText = loc.Format("Fuel.ProjPos", Pos(withTires));
            // A conta só com "Mostrar a conta" (PAD-FUEL-2): no padrão, a caixa fica com "Volta em P9 (−3) da classe".
            if (s.Items.PitMath)
            {
                var lossNoTires = PitStopModel.Loss(add, false, pit);
                var noTires = PitStopModel.Project(st.MyGap, st.MyPosition, st.Rivals, lossNoTires);
                var fuelPart = add > 0
                    ? loc.Format("Fuel.ProjFuel", L(add), Math.Round(add / pit.FuelRateLitersPerSec).ToString(culture))
                    : loc["Fuel.ProjNoFuel"];
                projBreak = loc.Format(pit.Mode == PitServiceMode.Simultaneous ? "Fuel.ProjBreakSim" : "Fuel.ProjBreak",
                    Math.Round(pit.PitLaneSec).ToString(culture), fuelPart,
                    Math.Round(pit.TireChangeSec).ToString(culture), Math.Round(loss).ToString(culture));
                projAlt = loc.Format("Fuel.ProjAlt", Pos(noTires), Math.Round(lossNoTires).ToString(culture));
            }
        }

        // ---- Compacto: "COMB · Tanque 61,4 L · Voltas 21,6 · Média 2,84 · Abastecer +82,3 L" ----
        var compact = new List<CompactItem>();
        if (s.Items.Bar)
            compact.Add(new(loc["Fuel.Compact.Tank"], L(c.FuelLiters), low ? Tone.Bad : Tone.Normal));
        if (s.Items.LapsInTank)
            compact.Add(new(loc["Fuel.Compact.Laps"], lapsTank is { } lt2 ? N1(lt2) : "—", low ? Tone.Bad : Tone.Normal));
        if (s.Items.Average)
            compact.Add(new(loc["Fuel.Stat.Average"], c.Average is { } a2 ? Q2(a2) : "—", Tone.Normal));
        if (s.Items.Add && plan is not null)
        {
            var needs = !plan.NoStop || plan.Mandatory;
            compact.Add(needs
                ? new(loc["Fuel.Compact.Add"], plan.MultiStop ? loc["Fuel.Compact.Fill"] : "+" + L(plan.Add), Tone.Accent)
                : new(loc["Fuel.Compact.Flag"], loc.Format("Fuel.Compact.Spare", L(Math.Max(0, plan.FinishSpare))), Tone.Accent));
        }

        // ---- Estratégia (docs/05 §5.1.7) ----
        var alert = low || plan?.BoxThisLap == true;
        var cards = new List<StrategyCard>();
        var strategyMessage = "";
        if (s.Items.Strategy && s.Layout == FuelLayout.Full && plan is not null && !alert)
        {
            if (c.ValidLaps >= StrategyMinLaps)
                AddStrategy(cards, c, s, plan, pit, culture, L, Q2, perLap);
            // Sem a opção de esconder, o quadro fica no lugar (o overlay não muda de tamanho) e explica por quê.
            if (cards.Count == 0 && !s.HideStrategyWithoutStop && !plan.MultiStop)
                strategyMessage = loc[c.ValidLaps < StrategyMinLaps ? "Fuel.Strat.Waiting" : "Fuel.Strat.NoStop"];
        }

        // ---- Planejador pré-corrida (docs/05 §5.1.8) ----
        // Só com o consumo salvo: no grid, o L/h do jogo é o do carro parado ou devagar e enganaria o "Largar com".
        PlannerDisplay? preRace = null;
        if (s.ShowPlanner && c.Planner is { Saved: null } first)
        {
            preRace = new PlannerDisplay(first.CarTrack, "", "", "", "", "", "", "", "", "", loc["Fuel.Plan.NoSaved"]);
        }
        else if (s.ShowPlanner && c.Planner is { Saved: { } saved } pc && c.TotalLaps is { } raceLaps
                 && saved.PerLap > 0 && c.UsableCapacity > 0)
        {
            var cons = saved.PerLap;
            var p = FuelStrategy.Plan(raceLaps, cons, s.MarginLaps, c.UsableCapacity);
            var margin = Laps(s.MarginLaps, culture);
            preRace = new PlannerDisplay(
                CarTrack: pc.CarTrack,
                ConsumptionLabel: loc["Fuel.Plan.Saved"],
                Consumption: $"{Q2(cons)} {perLap}",
                ConsumptionSub: saved.Count == 1 ? loc["Fuel.Plan.OneRace"] : loc.Format("Fuel.Plan.Races", saved.Count),
                Race: (c.TotalLapsEstimated ? "~" : "") + Laps(Math.Round(raceLaps), culture),
                RaceSub: pc.RaceTimeSec is { } time ? loc.Format("Fuel.Plan.Timed", Duration(time)) : "",
                Stops: p.Stops == 0 ? loc["Fuel.Plan.None"] : p.Stops.ToString(culture),
                StopsSub: loc.Format("Fuel.Plan.Tank", Math.Round(U(c.UsableCapacity)).ToString(culture) + " " + symbol),
                Start: L(p.StartFuel),
                StartNote: p.Stops == 0 ? loc.Format("Fuel.Plan.StartAll", margin)
                    : loc.Format("Fuel.Plan.StartEven", p.Stops + 1, margin));
        }

        var fill = FuelCalculator.TankFill(c.FuelLiters, c.CapacityLiters);
        return new FuelDisplay(
            LapLine: lapLine,
            BoxBanner: s.BoxBanner && plan?.BoxThisLap == true,
            BoxText: loc.Format("Fuel.BoxNowLaps", lapsTank is { } lt3 ? N1(lt3) : "—"),
            FuelText: L(c.FuelLiters),
            CapacityText: Math.Round(U(c.CapacityLiters)).ToString(culture) + " " + symbol,
            PercentText: Math.Round(fill * 100).ToString(culture) + "%",
            Fill: fill,
            Low: low && s.RedBar,
            Stats: stats,
            ShowPitBox: showPitBox,
            PitHead: pitHead,
            AddText: s.Items.Add ? addText : "",
            WindowText: s.Items.Window ? windowText : "",
            ShowProjection: showProjection,
            ShowPitMath: showProjection && s.Items.PitMath,
            ProjectionText: projText,
            ProjectionBreak: projBreak,
            ProjectionAlt: projAlt,
            Compact: compact,
            Plan: plan,
            Alert: alert,
            ShowStrategy: cards.Count > 0 || strategyMessage.Length > 0,
            StrategyBelow: s.StrategyPlacement == StrategyPlacement.Below,
            Strategy: cards,
            StrategyMessage: strategyMessage,
            PreRace: preRace,
            AddBefore: s.Items.Add ? addBefore : "",
            AddValue: s.Items.Add ? addValue : "",
            AddAfter: s.Items.Add ? addAfter : "",
            MenuText: s.Items.Add ? menuText : "",
            MenuWarn: s.Items.Add && menu.Warn);
    }

    /// <summary>
    /// Parte uma frase com "{0}" em volta do valor: "Abastecer {0}" → ("Abastecer ", "82,3 L", ""); "Mandatory stop ·
    /// {0} splash" → ("Mandatory stop · ", "4,7 L", " splash"). Sem "{0}", a frase fica antes e o valor depois.
    /// </summary>
    public static (string Before, string Value, string After) AroundValue(string format, string value)
    {
        var at = format.IndexOf("{0}", StringComparison.Ordinal);
        return at < 0 ? (format + " ", value, "") : (format[..at], value, format[(at + 3)..]);
    }

    /// <summary>
    /// Parar cedo (1ª volta da janela), parar tarde (última) e poupar X L/v (docs/05 §5.1.7). Só com uma parada pela
    /// frente: várias paradas ficam para uma fase futura. Com parada obrigatória, "Poupar" some.
    /// </summary>
    private static void AddStrategy(List<StrategyCard> cards, FuelContext c, FuelSettings s, FuelPlan plan,
        PitLossParams pit, CultureInfo culture, Func<double, string> L, Func<double, string> Q2, string perLap)
    {
        var loc = Loc.Instance;
        if (plan.WindowEnd < plan.WindowStart || plan.MultiStop || (plan.Add <= 0 && !plan.Mandatory))
            return;
        var inputs = new FuelInputs(c.FuelLiters, c.Average!.Value, c.Lap, c.LapPct, c.TotalLaps!.Value, s.MarginLaps,
            c.UsableCapacity, c.MandatoryStop);
        string Sec(double v) => Math.Round(v).ToString(culture);

        StrategyCard Stop(string titleKey, int lap, string noteKey)
        {
            var o = FuelStrategy.StopAt(lap, inputs, pit);
            var add = o.Refuel;
            var head = "";
            if (c.Standing is { } st)
            {
                var p = PitStopModel.Project(st.MyGap, st.MyPosition, st.Rivals, o.LossSec);
                head = $"P{p.Position} ({(p.Delta > 0 ? "−" + p.Delta : p.Delta < 0 ? "+" + -p.Delta : "=")})";
            }
            var line = loc.Format("Fuel.Strat.StopLine", add > 0 ? "+" + L(add) : loc["Fuel.Strat.NoFuel"], Sec(o.LossSec),
                Laps(o.FinalStintLaps, culture));
            return new StrategyCard(loc.Format(titleKey, lap), head, Tone.Accent, false, line, loc[noteKey]);
        }

        if (s.StrategyEarly)
            cards.Add(Stop("Fuel.Strat.Early", plan.WindowStart, "Fuel.Strat.EarlyNote"));
        // Janela de uma volta só: cedo e tarde são a mesma parada.
        if (s.StrategyLate && (plan.WindowEnd != plan.WindowStart || !s.StrategyEarly))
            cards.Add(Stop("Fuel.Strat.Late", plan.WindowEnd, "Fuel.Strat.LateNote"));
        if (s.StrategySave && !plan.Mandatory)
        {
            var o = FuelStrategy.Save(s.SaveLitersPerLap, inputs, plan, pit);
            var target = $"{Q2(o.Target)} {perLap}";
            var (line, note) = o.AvoidsStop
                ? (loc.Format("Fuel.Strat.SaveAvoidLine", target, Sec(o.StopLossSec)),
                    o.Worth ? loc.Format("Fuel.Strat.SaveAvoidNote", Sec(o.TrackCostSec), Sec(o.GainSec))
                        : loc.Format("Fuel.Strat.SaveAvoidNoteBad", Sec(o.TrackCostSec)))
                : (loc.Format("Fuel.Strat.SaveLine", target, plan.WindowEnd, L(o.LitersSaved),
                        o.PitTimeSaved.ToString("0.00", culture)),
                    o.ExtraLaps > 0 ? loc.Format("Fuel.Strat.SaveNote", Sec(o.TrackCostSec), Laps(o.ExtraLaps, culture))
                        : loc.Format("Fuel.Strat.SaveNoteNoGain", Sec(o.TrackCostSec)));
            cards.Add(new StrategyCard(loc.Format("Fuel.Strat.Save", $"{Q2(s.SaveLitersPerLap)} {perLap}"),
                loc[o.Worth ? "Fuel.Strat.Worth" : "Fuel.Strat.NotWorth"], o.Worth ? Tone.Good : Tone.Bad, o.Worth, line, note));
        }
    }

    /// <summary>"1 volta", "½ volta", "34 voltas".</summary>
    private static string Laps(double laps, CultureInfo culture)
    {
        var loc = Loc.Instance;
        var text = laps == 0.5 ? "½" : laps.ToString("0.#", culture);
        return laps == 1 ? loc["Fuel.Cfg.OneLap"] : loc.Format(laps < 1 ? "Fuel.Cfg.LapFraction" : "Fuel.Cfg.NLaps", text);
    }

    /// <summary>"2h", "1h30", "45 min" (os formatos nos .resx: Unit.Hours, Unit.HoursMinutes, Unit.Minutes).</summary>
    internal static string Duration(double seconds)
    {
        var loc = Loc.Instance;
        var minutes = (int)Math.Round(seconds / 60);
        var (h, m) = (minutes / 60, minutes % 60);
        return h == 0 ? loc.Format("Unit.Minutes", m) : m == 0 ? loc.Format("Unit.Hours", h) : loc.Format("Unit.HoursMinutes", h, m);
    }
}
