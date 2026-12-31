using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;
using PitWall.Settings.Diagnostics;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>Um guia rápido ou uma pergunta: título, texto e se está aberto.</summary>
public sealed partial class HelpItem(string key) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _body = "";
    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private bool _isVisible = true;

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}

/// <summary>Perguntas de um jogo (ou gerais), recolhível.</summary>
public sealed partial class FaqGroup(string key, IReadOnlyList<HelpItem> items) : ObservableObject
{
    public string Key { get; } = key;
    public IReadOnlyList<HelpItem> Items { get; } = items;

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _count = "";
    [ObservableProperty] private bool _isOpen = true;
    [ObservableProperty] private bool _isVisible = true;
}

/// <summary>
/// Tela Ajuda (docs/03 §5, mockup Main.dc.html): busca, 4 guias rápidos, perguntas frequentes por jogo, relatório de
/// diagnóstico, rever a introdução e os botões Reportar um problema / Sugerir um recurso, que abrem uma issue no GitHub,
/// no navegador (GR-020: o app não envia nada; o relatório fica no PC, e a pessoa anexa na issue se quiser).
/// </summary>
public sealed partial class HelpPageViewModel : ObservableObject
{
    private static readonly string[] GuideKeys = ["start", "position", "profiles", "hotkeys"];
    private static readonly (string Group, string[] Questions)[] FaqKeys =
    [
        ("general", ["fullscreen", "vr", "fps", "move", "ban", "windows", "waiting", "updates", "data"]),
        ("iracing", ["borderless", "sdk", "incidents", "irgain", "tires"]),
    ];

    private readonly SettingsService _settings;
    private readonly Func<IReadOnlyList<string>> _systemInfo;
    private readonly Action _reviewIntro;
    private readonly Action<Uri> _open;
    private readonly ILogger _logger;
    private string _faqFilter = "all";

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private bool _noResults;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _messageIsError;
    [ObservableProperty] private string _lastReportPath = "";

    /// <param name="open">Abre um endereço no navegador (os testes passam um que só anota).</param>
    public HelpPageViewModel(SettingsService settings, Func<IReadOnlyList<string>> systemInfo, Action reviewIntro,
        ILogger logger, Action<Uri>? open = null)
    {
        _settings = settings;
        _systemInfo = systemInfo;
        _reviewIntro = reviewIntro;
        _logger = logger;
        _open = open ?? OpenInBrowser;

        Guides = GuideKeys.Select(k => new HelpItem(k)).ToList();
        FaqGroups = FaqKeys.Select(g => new FaqGroup(g.Group, g.Questions.Select(q => new HelpItem(q)).ToList())).ToList();
        FaqFilter = new ChoiceGroup<string>([("all", "Help.Faq.All"), ("general", "Help.Faq.general"), ("iracing", "Help.Faq.iracing")],
            () => _faqFilter, v =>
            {
                _faqFilter = v;
                ApplyFilter();
            }, k => Loc.Instance[k]);

        Loc.Instance.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    public IReadOnlyList<HelpItem> Guides { get; }
    public IReadOnlyList<FaqGroup> FaqGroups { get; }
    public ChoiceGroup<string> FaqFilter { get; }

    public bool HasCommunity => AppLinks.Discord is not null;

    partial void OnSearchChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ReviewIntro() => _reviewIntro();

    [RelayCommand]
    private void Community()
    {
        if (AppLinks.Discord is { } url)
            _open(url);
    }

    [RelayCommand]
    private void GenerateReport()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "ZIP (*.zip)|*.zip",
            DefaultExt = ".zip",
            FileName = $"PitWallHUD-diagnostico-{DateTime.Now:yyyy-MM-dd}.zip",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            File.WriteAllBytes(dialog.FileName, BuildReport());
            LastReportPath = dialog.FileName;
            Show(Loc.Instance.Format("Help.ReportSaved", Path.GetFileName(dialog.FileName)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Relatório de diagnóstico falhou");
            Show(Loc.Instance["Help.ReportFailed"], error: true);
        }
    }

    [RelayCommand]
    private void ShowReport()
    {
        if (File.Exists(LastReportPath))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{LastReportPath}\"") { UseShellExecute = true });
    }

    /// <summary>Uma issue de problema no GitHub, no navegador.</summary>
    [RelayCommand]
    private void ReportProblem() => _open(AppLinks.NewIssue(IssueKind.Bug));

    /// <summary>Uma issue de ideia no GitHub, no navegador.</summary>
    [RelayCommand]
    private void Suggest() => _open(AppLinks.NewIssue(IssueKind.Idea));

    private void OpenInBrowser(Uri url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            _logger.LogWarning(ex, "Não abriu {Page}", url);
        }
    }

    private byte[] BuildReport()
    {
        return DiagnosticReport.Build(_settings.Paths, _systemInfo(), Redactor.ForCurrentUser(_settings.Settings.UserName));
    }

    private void Show(string text, bool error = false)
    {
        Message = text;
        MessageIsError = error;
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        foreach (var guide in Guides)
        {
            guide.Title = loc[$"Help.Guide.{guide.Key}"];
            guide.Description = loc[$"Help.Guide.{guide.Key}.Desc"];
            guide.Body = loc[$"Help.Guide.{guide.Key}.Body"];
        }
        foreach (var group in FaqGroups)
        {
            group.Title = loc[$"Help.Faq.{group.Key}"];
            group.Description = loc[$"Help.Faq.{group.Key}.Desc"];
            foreach (var q in group.Items)
            {
                q.Title = loc[$"Help.Q.{q.Key}"];
                q.Body = loc[$"Help.Q.{q.Key}.A"];
            }
        }
        FaqFilter.Sync();
        ApplyFilter();
    }

    /// <summary>Busca sem diferenciar maiúsculas nem acentos ("vr", "tela cheia", "FPS").</summary>
    private void ApplyFilter()
    {
        var terms = Fold(Search).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool Matches(HelpItem item) =>
            terms.Length == 0 || terms.All(t => Fold($"{item.Title} {item.Description} {item.Body}").Contains(t));

        var any = false;
        foreach (var guide in Guides)
        {
            guide.IsVisible = Matches(guide);
            any |= guide.IsVisible;
        }
        foreach (var group in FaqGroups)
        {
            var shown = 0;
            foreach (var q in group.Items)
            {
                q.IsVisible = Matches(q);
                // Buscando, abre as respostas encontradas.
                if (terms.Length > 0)
                    q.IsOpen = q.IsVisible;
                shown += q.IsVisible ? 1 : 0;
            }
            group.IsVisible = shown > 0 && (_faqFilter == "all" || _faqFilter == group.Key);
            group.Count = Loc.Instance.Format(shown == 1 ? "Help.Faq.CountOne" : "Help.Faq.Count", shown);
            any |= group.IsVisible;
        }
        NoResults = !any;
    }

    private static string Fold(string text)
    {
        var normalized = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString();
    }
}
