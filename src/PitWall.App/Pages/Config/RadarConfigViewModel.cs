using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.App.Services;
using PitWall.Core.Model;
using PitWall.Core.Rules;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Preview;
using PitWall.Overlays.Radar;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Configuração do Radar (docs/04 §7, canvas Config-Radar): seções Estilo, Avisos, Quando aparece e Aparência. Tudo
/// grátis (segurança). O "Aparecer" saiu de Avisos (redesenho de 2026-11-18): é o passo 2 de "Quando aparece", dentro das
/// sessões do passo 1, com a caixa Resultado em cima (<see cref="RadarAppearStep"/>).
/// </summary>
public sealed class RadarConfigViewModel : GenericConfigViewModel
{
    public RadarConfigViewModel(SettingsService settings, OverlayManager overlays, Action back)
        : base(OverlayIds.Radar, "Rad.Cfg.", settings, overlays, back, SampleRace.Radar(SampleRace.RadarScenarios[0]))
    {
        AppearStep = new RadarAppearStep(() => S, () => Config.ShowIn, Update);
        Sequence = new RadarPreviewSequence(() => S);
        SwitchEntry[] warnings =
        [
            new("textLabel", () => S.WarningText, v => Update(s => s with { WarningText = v }), line: "radar.warningText"),
            new("classColor", () => S.ClassColors, v => Update(s => s with { ClassColors = v }), line: "radar.classColors"),
            new("fastBehind", () => S.FasterCarBehind, v => Update(s => s with { FasterCarBehind = v }), line: "radar.fasterCarBehind"),
            new("sound", () => S.Sound, v => Update(s => s with { Sound = v }), line: "radar.sound"),
        ];
        SetGroups(
        [
            new ConfigGroup("style", "Rad.Cfg.Style",
            [
                PillRow.Of("Rad.Cfg.Style", "Rad.Cfg.Style.Desc",
                    [(RadarStyle.TopView, "Rad.Cfg.TopView"), (RadarStyle.SideBars, "Rad.Cfg.SideBars")],
                    () => S.Style, v => Update(s => s with { Style = v }), line: "radar.style"),
                new SwitchEntry("sideZones", () => S.SideZones, v => Update(s => s with { SideZones = v }),
                    enabled: () => S.Style == RadarStyle.TopView, line: "radar.sideZones"),
                PillRow.Of("Rad.Cfg.Size", null,
                    [(RadarSize.Small, "Rad.Cfg.Small"), (RadarSize.Medium, "Rad.Cfg.Medium"), (RadarSize.Large, "Rad.Cfg.Large")],
                    () => S.Size, v => Update(s => s with { Size = v }), line: "radar.size"),
            ], StyleSummary),
            new ConfigGroup("warnings", "Rad.Cfg.Warnings", warnings,
                () => Loc.Instance.Format("Settings.OnCount", warnings.Count(w => w.IsOn), warnings.Length)),
        ]);
        SetScenarios(SampleRace.RadarScenarios, SampleRace.Radar);
    }

    private RadarSettings S => Settings.Profile.Radar;

    /// <summary>"Visão de cima · médio".</summary>
    private string StyleSummary()
    {
        var loc = Loc.Instance;
        return loc[S.Style == RadarStyle.TopView ? "Rad.Cfg.TopView" : "Rad.Cfg.SideBars"] + " · "
               + loc["Rad.Cfg." + S.Size].ToLower(loc.Culture);
    }

    /// <summary>
    /// "Quando aparece" do Radar numa linha (docs/03 §9: o resumo diz as sessões marcadas em palavras). Com as três
    /// marcadas, o Aparecer ("com carro chegando"); com menos, as sessões ("Treino e quali"), porque as sessões e o modo
    /// juntos não cabem numa linha do trilho em inglês ("Practice and qualifying · car approaching"). No "Sempre", as
    /// sessões ("Todas as sessões").
    /// </summary>
    protected override string WhenSummary() => (Config.ShowIn & PitWall.Core.Rules.ShowIn.All, S.Appear) switch
    {
        (PitWall.Core.Rules.ShowIn.All, RadarAppear.CarsNearby) => Loc.Instance["Rad.CardShort.CarsNearby"],
        (PitWall.Core.Rules.ShowIn.All, RadarAppear.CarsApproaching) => Loc.Instance["Rad.CardShort.CarsApproaching"],
        _ => base.WhenSummary(),
    };

    protected override FrameworkElement CreatePreview() =>
        new RadarView(Preview, () => Settings.Profile.Radar, () => Settings.Profile.Relative);

    protected override void Refresh()
    {
        base.Refresh();
        // A legenda do canvas: troque a sessão e a cena para ver quando ele aparece e quando some.
        PreviewCaption = Loc.Instance["Rad.Cfg.PreviewCaption"];
    }

    private void Update(Func<RadarSettings, RadarSettings> change) =>
        Settings.UpdateProfile(p => p with { Radar = change(p.Radar) });
}

/// <summary>Um cartão do "Aparecer" (rádio em cartão de 44 px; docs/02, componente 16).</summary>
public sealed partial class AppearCard(RadarAppear value, Action<RadarAppear> select) : ObservableObject
{
    private bool _syncing;

    public RadarAppear Value { get; } = value;
    public bool IsApproaching => Value == RadarAppear.CarsApproaching;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isSelected;

    internal void Sync(RadarAppear current)
    {
        _syncing = true;
        Label = Loc.Instance["Rad.Cfg.Appear." + Value];
        Description = Loc.Instance[$"Rad.Cfg.Appear.{Value}.Desc"];
        IsSelected = current == Value;
        _syncing = false;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !_syncing)
            select(Value);
    }
}

/// <summary>
/// O que "Quando aparece" tem a mais no Radar (docs/03 §9): a caixa Resultado, uma frase com o que vai acontecer, e o
/// passo 2, "Aparecer, dentro dessas sessões": Sempre · Com carro ao lado · Com carro chegando, com a Distância (2, 3 ou 5
/// carros e os metros) dentro do cartão marcado. O Aparecer vale dentro das sessões do passo 1 (L.19).
/// </summary>
public sealed partial class RadarAppearStep : ObservableObject
{
    private readonly Func<RadarSettings> _get;
    private readonly Func<ShowIn> _sessions;
    private readonly ChoiceGroup<int> _distance;

    public RadarAppearStep(Func<RadarSettings> get, Func<ShowIn> sessions, Action<Func<RadarSettings, RadarSettings>> update)
    {
        _get = get;
        _sessions = sessions;
        Cards = [.. Enum.GetValues<RadarAppear>().Select(v => new AppearCard(v, a => update(s => s with { Appear = a })))];
        _distance = new ChoiceGroup<int>(RadarSettings.ApproachCarChoices.Select(n => (n, n.ToString(CultureInfo.InvariantCulture))),
            () => _get().ApproachCarsOrDefault, v => update(s => s with { ApproachCars = v }),
            n => Loc.Instance.Format("Rad.Cfg.Cars", n));
    }

    /// <summary>Sempre · Com carro ao lado · Com carro chegando, na ordem da tela.</summary>
    public IReadOnlyList<AppearCard> Cards { get; }

    public IReadOnlyList<ChoiceOption> Distance => _distance.Options;

    /// <summary>A frase da caixa Resultado, com os valores entre "**".</summary>
    [ObservableProperty] private string _result = "";

    /// <summary>A Distância em metros ("15 m"), ao lado das pílulas.</summary>
    [ObservableProperty] private string _meters = "";

    /// <summary>A Distância aparece dentro do cartão "Com carro chegando", só com ele marcado.</summary>
    [ObservableProperty] private bool _showsDistance;

    /// <summary>O "?" do passo 2 aberto (um "?" aberto por vez na tela).</summary>
    [ObservableProperty] private bool _isHelpOpen;

    public void Refresh()
    {
        var settings = _get();
        foreach (var card in Cards)
            card.Sync(settings.Appear);
        _distance.Sync();
        Meters = MetersText(settings.ApproachCarsOrDefault);
        ShowsDistance = settings.Appear == RadarAppear.CarsApproaching;
        Result = ResultText(_sessions(), settings.Appear, settings.ApproachCarsOrDefault);
    }

    /// <summary>"15 m": a conta do <see cref="Core.Calc.Radar.ApproachMeters"/> (um carro, 5 m; docs/05 §5.16).</summary>
    public static string MetersText(int cars) =>
        Core.Calc.Radar.ApproachMeters(cars).ToString("0", Loc.Instance.Culture) + " m";

    /// <summary>
    /// A frase da caixa Resultado, como no canvas: "O Radar aparece em **treino, quali e corrida**, quando um carro chega a
    /// **3 carros de distância** ou fica ao seu lado." Para "Sempre" e "Com carro ao lado", no mesmo molde (proposta da
    /// implementação, docs/09).
    /// </summary>
    public static string ResultText(ShowIn sessions, RadarAppear appear, int cars)
    {
        var loc = Loc.Instance;
        var where = loc[ShowInMarks.SummaryKey(sessions).Replace("ShowIn.Sum.", "When.Sessions.", StringComparison.Ordinal)];
        return appear switch
        {
            RadarAppear.CarsApproaching => loc.Format("When.ResultRadar.CarsApproaching", where, cars),
            RadarAppear.CarsNearby => loc.Format("When.ResultRadar.CarsNearby", where),
            _ => loc.Format("When.ResultRadar.Always", where),
        };
    }
}

/// <summary>Um passo da sequência da prévia: passou (✓), não passou (✗) ou o resultado (aparece / não aparece).</summary>
public enum PreviewStepKind { Passed, Failed, Shows, Hides }

/// <param name="First">O primeiro passo não leva a seta antes.</param>
public sealed record PreviewStep(string Text, PreviewStepKind Kind, bool First);

/// <summary>
/// A sequência embaixo da prévia do Radar (docs/03 §9, L.24): "Corrida está marcada → Carro a 11 m, dentro dos 15 m → O
/// Radar aparece". A decisão é a do <see cref="RadarAppearCheck"/> (Core), pela sessão escolhida na prévia, pelo passo 1,
/// pelo passo 2 e pela cena; a frase sai de <see cref="RadarSequence"/>. Sem timer: refeita quando a sessão, a cena ou o
/// perfil mudam.
/// </summary>
public sealed partial class RadarPreviewSequence(Func<RadarSettings> settings) : ObservableObject
{
    public ObservableCollection<PreviewStep> Steps { get; } = new();

    /// <summary>O Radar aparece na sessão e na cena da prévia.</summary>
    [ObservableProperty] private bool _shows;

    /// <summary>A sequência inteira numa frase, para o leitor de tela.</summary>
    [ObservableProperty] private string _spoken = "";

    public RadarAppearCheck Check { get; private set; }

    public void Refresh(RaceSnapshot snap, ShowIn showIn)
    {
        var s = settings();
        Check = RadarAppearCheck.For(showIn, s.Appear, s.ApproachCarsOrDefault, snap);
        Shows = Check.Shows;
        var steps = RadarSequence.Steps(Check);
        if (!Steps.SequenceEqual(steps))
        {
            Steps.Clear();
            foreach (var step in steps)
                Steps.Add(step);
        }
        Spoken = string.Join(" → ", steps.Select(x => x.Text));
    }
}

/// <summary>Os textos da sequência da prévia do Radar, no idioma do app (docs/09, "Na L.24").</summary>
public static class RadarSequence
{
    /// <summary>
    /// A sessão (marcada ou não); com ela marcada, o passo 2 (o modo e a distância na cena); e o resultado. Com a sessão
    /// desmarcada o passo 2 não entra: o passo 1 já decide.
    /// </summary>
    public static IReadOnlyList<PreviewStep> Steps(RadarAppearCheck check)
    {
        var loc = Loc.Instance;
        var session = check.Session switch
        {
            SessionKind.Practice or SessionKind.Warmup => SessionKind.Practice,
            SessionKind.Qualify => SessionKind.Qualify,
            _ => SessionKind.Race,
        };
        var steps = new List<PreviewStep>
        {
            new(loc[(check.SessionMarked ? "Rad.Seq.Marked." : "Rad.Seq.NotMarked.") + session],
                check.SessionMarked ? PreviewStepKind.Passed : PreviewStepKind.Failed, First: true),
        };
        if (check.SessionMarked)
            steps.Add(new(TriggerText(check), check.Shows ? PreviewStepKind.Passed : PreviewStepKind.Failed, First: false));
        steps.Add(new(loc[check.Shows ? "Rad.Seq.Shows" : "Rad.Seq.Hides"],
            check.Shows ? PreviewStepKind.Shows : PreviewStepKind.Hides, First: false));
        return steps;
    }

    /// <summary>"Carro a 11 m, dentro dos 15 m", "Ninguém ao seu lado", "Aparecer: sempre"…</summary>
    public static string TriggerText(RadarAppearCheck check)
    {
        var loc = Loc.Instance;
        string M(double meters) => Math.Round(meters).ToString("0", loc.Culture);
        return check.Trigger switch
        {
            RadarAppearTrigger.Always => loc["Rad.Seq.Always"],
            RadarAppearTrigger.Alongside => loc["Rad.Seq.Alongside"],
            RadarAppearTrigger.NoneAlongside => loc["Rad.Seq.NoneAlongside"],
            RadarAppearTrigger.Within => loc.Format("Rad.Seq.Within", M(check.NearestMeters), M(check.LimitMeters)),
            RadarAppearTrigger.Beyond => loc.Format("Rad.Seq.Beyond", M(check.NearestMeters), M(check.LimitMeters)),
            _ => loc.Format("Rad.Seq.NoneNear", M(check.LimitMeters)),
        };
    }
}
