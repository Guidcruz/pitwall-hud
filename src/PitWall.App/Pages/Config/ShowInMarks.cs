using CommunityToolkit.Mvvm.ComponentModel;
using PitWall.Core.Rules;
using PitWall.UI.Localization;

namespace PitWall.App.Pages.Config;

/// <summary>
/// "Mostrar em" de um overlay (docs/03 §1, L.19): três marcações livres, Treino · Quali · Corrida, com o "?" que explica
/// o warmup e a sessão desconhecida. A última marcada não desmarca (fica apagada): para não ver o overlay em sessão
/// nenhuma, a pessoa o desliga. A regra de cada sessão fica no <see cref="VisibilityRules.InSession"/>.
/// </summary>
public sealed partial class ShowInMarks : ObservableObject
{
    private readonly Func<ShowIn> _get;
    private readonly Action<ShowIn> _set;

    public ShowInMarks(Func<ShowIn> get, Action<ShowIn> set)
    {
        _get = get;
        _set = set;
        Marks =
        [
            new ShowInMark(ShowIn.Practice, "ShowIn.Practice", this),
            new ShowInMark(ShowIn.Qualify, "ShowIn.Qualify", this),
            new ShowInMark(ShowIn.Race, "ShowIn.Race", this),
        ];
        Sync();
    }

    public IReadOnlyList<ShowInMark> Marks { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _isHelpOpen;

    public void Sync()
    {
        var loc = Loc.Instance;
        Label = loc["Cfg.ShowIn"];
        Description = loc["Cfg.ShowIn.Desc"];
        var current = _get();
        foreach (var mark in Marks)
            mark.Sync(current, loc);
    }

    internal void Toggle(ShowIn session, bool on)
    {
        var next = Toggle(_get(), session, on);
        if (next != _get())
            _set(next);
        Sync();
    }

    /// <summary>A marcação de uma sessão ligada ou desligada; a última marcada continua marcada.</summary>
    public static ShowIn Toggle(ShowIn current, ShowIn session, bool on)
    {
        var next = on ? current | session : current & ~session;
        return (next & ShowIn.All) == 0 ? current : next;
    }

    /// <summary>
    /// Chave do resumo (cartão do overlay e grupo Aparência): "Treino, quali e corrida", "Quali e corrida", "Só em
    /// corrida"…
    /// </summary>
    public static string SummaryKey(ShowIn value) => (value & ShowIn.All) switch
    {
        ShowIn.All => "ShowIn.Sum.All",
        ShowIn.Practice | ShowIn.Qualify => "ShowIn.Sum.PracticeQualify",
        ShowIn.Practice | ShowIn.Race => "ShowIn.Sum.PracticeRace",
        ShowIn.Qualify | ShowIn.Race => "ShowIn.Sum.QualifyRace",
        ShowIn.Practice => "ShowIn.Sum.Practice",
        ShowIn.Qualify => "ShowIn.Sum.Qualify",
        ShowIn.Race => "ShowIn.Sum.Race",
        _ => "ShowIn.Sum.None",
    };

    /// <summary>O resumo no idioma atual.</summary>
    public static string Summary(ShowIn value) => Loc.Instance[SummaryKey(value)];

    /// <summary>
    /// O resumo do Radar no cartão do overlay: as sessões e, fora do "Sempre", o Aparecer ("Treino, quali e corrida ·
    /// com carro chegando"). No "Sempre" ele aparece em toda a sessão marcada, como os outros overlays.
    /// </summary>
    public static string Summary(ShowIn value, RadarAppear appear) => appear switch
    {
        RadarAppear.CarsNearby => Summary(value) + " · " + Loc.Instance["Rad.Card.CarsNearby"],
        RadarAppear.CarsApproaching => Summary(value) + " · " + Loc.Instance["Rad.Card.CarsApproaching"],
        _ => Summary(value),
    };

    /// <summary>
    /// A frase curta do cartão da tela Overlays, numa linha (decisão do Guilherme de 2026-11-18, L.21): como o "quali"
    /// do português, o espanhol usa "qualy" e o modo do Radar vai sem o artigo ("car approaching", "coche
    /// acercándose"). A frase longa (<see cref="Summary(ShowIn, RadarAppear)"/>) fica na dica e nas telas de configurar.
    /// </summary>
    public static string CardSummary(ShowIn value, RadarAppear? appear = null)
    {
        var sessions = Loc.Instance[SummaryKey(value).Replace("ShowIn.Sum.", "ShowIn.Card.", StringComparison.Ordinal)];
        return appear switch
        {
            RadarAppear.CarsNearby => sessions + " · " + Loc.Instance["Rad.CardShort.CarsNearby"],
            RadarAppear.CarsApproaching => sessions + " · " + Loc.Instance["Rad.CardShort.CarsApproaching"],
            _ => sessions,
        };
    }
}

/// <summary>Uma das três marcações do "Mostrar em".</summary>
public sealed partial class ShowInMark : ObservableObject
{
    private readonly ShowInMarks _owner;
    private readonly string _labelKey;
    private bool _syncing;

    internal ShowInMark(ShowIn session, string labelKey, ShowInMarks owner)
    {
        Session = session;
        _labelKey = labelKey;
        _owner = owner;
    }

    public ShowIn Session { get; }

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private bool _isChecked;

    /// <summary>Falso na única marcada: a última não desmarca.</summary>
    [ObservableProperty] private bool _canChange = true;

    internal void Sync(ShowIn current, Loc loc)
    {
        _syncing = true;
        Label = loc[_labelKey];
        IsChecked = (current & Session) != 0;
        CanChange = !IsChecked || (current & ShowIn.All & ~Session) != 0;
        _syncing = false;
    }

    partial void OnIsCheckedChanged(bool value)
    {
        if (!_syncing)
            _owner.Toggle(Session, value);
    }
}
