using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using PitWall.App.Pages.Config;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>Uma versão em Novidades.</summary>
public sealed record ChangeEntry(string Version, string Text);

/// <summary>Um bloco de Créditos e avisos (título + itens).</summary>
public sealed record CreditBlock(string Title, IReadOnlyList<string> Lines);

/// <summary>Uma biblioteca ou fonte usada pelo app e a licença dela.</summary>
public sealed record ThirdParty(string Name, string License);

/// <summary>
/// Tela Sobre (docs/03 §6, mockup Main.dc.html): versão, atualizações (automático, canal, procurar, baixar e instalar),
/// novidades, créditos e avisos, as licenças de terceiros, o código-fonte no GitHub e o link discreto "Apoiar no Ko-fi"
/// (GR-020, decisão 4: tudo é grátis, e doar não libera nada).
/// </summary>
public sealed partial class AboutPageViewModel : ObservableObject
{
    /// <summary>O que vai junto no app (os pacotes só de teste não entram).</summary>
    public static readonly IReadOnlyList<ThirdParty> Licenses =
    [
        new(".NET, WPF, Windows Forms", "MIT"),
        new("Microsoft.Extensions (DependencyInjection, Logging, Options)", "MIT"),
        new("CommunityToolkit.Mvvm", "MIT"),
        new("BouncyCastle.Cryptography", "MIT"),
        new("MessagePack for C#", "MIT"),
        new("YamlDotNet", "MIT"),
        new("Serilog, Serilog.Sinks.File, Serilog.Extensions.Logging", "Apache 2.0"),
        new("Barlow, Barlow Condensed", "SIL Open Font License 1.1"),
        new("JetBrains Mono", "SIL Open Font License 1.1"),
    ];

    public const string NoticesFile = "THIRD-PARTY-NOTICES.txt";

    private readonly SettingsService _settings;
    private readonly UpdateService _updates;
    private readonly Func<bool> _installNow;
    private readonly ILogger _logger;
    private readonly Action<Uri> _open;
    private bool _loading;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HeaderStatus))] private string _updateStatus = "";
    [ObservableProperty] private string _updateDetail = "";
    [ObservableProperty] private bool _canDownload;
    [ObservableProperty] private bool _canInstall;
    [ObservableProperty] private bool _isDownloading;
    [ObservableProperty] private double _downloadPercent;
    [ObservableProperty] private bool _hasNotes;
    [ObservableProperty] private bool _isRejected;
    [ObservableProperty] private bool _autoUpdate;
    [ObservableProperty] private IReadOnlyList<ChangeEntry> _changelog = [];
    [ObservableProperty] private IReadOnlyList<CreditBlock> _credits = [];
    [ObservableProperty] private bool _showLicenses;

    /// <param name="installNow">Abre o instalador e fecha o app; falso se não deu (jogo aberto).</param>
    /// <param name="open">Abre um link; o padrão é o navegador (os testes passam outro).</param>
    public AboutPageViewModel(SettingsService settings, UpdateService updates, Func<bool> installNow, ILogger logger,
        Action<Uri>? open = null)
    {
        _settings = settings;
        _updates = updates;
        _installNow = installNow;
        _logger = logger;
        _open = open ?? OpenInBrowser;
        // Antes da 1.0 o app é beta (docs/03 §6: "0.1.0 beta"); uma pré-versão já diz no próprio número.
        Version = updates.Current.Major == 0 && !updates.Current.IsPrerelease ? updates.Current + " beta" : updates.Current.ToString();
        // O canal beta é de todos (GR-020, decisão 10).
        Channels = new ChoiceGroup<UpdateChannel>([(UpdateChannel.Stable, "About.Stable"), (UpdateChannel.Beta, "About.Beta")],
            () => settings.Settings.Updates.Channel,
            v => settings.Update(s => s with { Updates = s.Updates with { Channel = v } }),
            k => Loc.Instance[k]);
        Loc.Instance.PropertyChanged += (_, _) => Refresh();
        settings.Changed += (_, _) => LoadSettings();
        updates.Changed += (_, _) => ShowUpdate();
        Refresh();
    }

    public string Version { get; }

    /// <summary>Depois da versão, no topo: " · versão 0.2.0 disponível".</summary>
    public string HeaderStatus => UpdateStatus.Length > 0 ? " · " + UpdateStatus : "";
    public ChoiceGroup<UpdateChannel> Channels { get; }
    public IReadOnlyList<ThirdParty> ThirdParties => Licenses;

    /// <summary>O link "Apoiar no Ko-fi" aparece só com a página configurada.</summary>
    public bool HasKofi => AppLinks.Kofi is not null;

    partial void OnAutoUpdateChanged(bool value)
    {
        if (!_loading)
            _settings.Update(s => s with { Updates = s.Updates with { Auto = value } });
    }

    [RelayCommand]
    private Task CheckUpdates() => _updates.CheckAsync(manual: true);

    [RelayCommand]
    private Task DownloadUpdate() => _updates.DownloadAsync();

    [RelayCommand]
    private void InstallUpdate()
    {
        if (!_installNow())
            UpdateDetail = Loc.Instance["About.Update.InGame"];
    }

    /// <summary>A página da release, com as novidades da versão nova.</summary>
    [RelayCommand]
    private void OpenNotes()
    {
        if (_updates.NotesPage is { } page)
            Open(page);
    }

    private void ShowUpdate()
    {
        var loc = Loc.Instance;
        var version = _updates.NewVersion?.ToString() ?? "";
        UpdateStatus = _updates.State switch
        {
            UpdateState.NotConfigured => loc["About.Update.NotConfigured"],
            UpdateState.Checking => loc["About.Update.Checking"],
            UpdateState.UpToDate => loc["About.Update.UpToDate"],
            UpdateState.Available => loc.Format("About.Update.Available", version),
            UpdateState.Downloading => loc.Format("About.Update.Downloading", version, (int)(_updates.Progress * 100)),
            UpdateState.Ready => loc.Format("About.Update.Ready", version),
            UpdateState.CheckFailed => loc["About.Update.CheckFailed"],
            UpdateState.DownloadFailed => loc["About.Update.DownloadFailed"],
            UpdateState.Rejected => loc.Format("About.Update.Rejected", version),
            _ => "",
        };
        // Vale o automático de fato (UpdateService.AutoOn): fora da pasta de dados padrão, a opção não age.
        UpdateDetail = _updates.State == UpdateState.Ready && _updates.AutoOn ? loc["About.Update.ReadyAuto"]
            : _updates.State == UpdateState.Rejected ? loc["About.Update.RejectedDetail"]
            : "";
        // Recusada (sem .sig ou assinatura que não confere): o caminho é baixar pela página do projeto.
        IsRejected = _updates.State == UpdateState.Rejected;
        IsDownloading = _updates.State == UpdateState.Downloading;
        DownloadPercent = _updates.Progress * 100;
        CanInstall = _updates.State == UpdateState.Ready;
        // Com o automático ligado o download começa sozinho; o botão fica para quando ele está desligado ou falhou.
        CanDownload = _updates.State == UpdateState.DownloadFailed
                      || (_updates.State == UpdateState.Available && !_updates.AutoOn);
        HasNotes = _updates.NewVersion is not null && _updates.NotesPage is not null
                   && _updates.State is UpdateState.Available or UpdateState.Downloading or UpdateState.Ready;
    }

    /// <summary>"Apoiar no Ko-fi": a página do Ko-fi no navegador. Doar é opcional e não libera nada (GR-020).</summary>
    [RelayCommand]
    private void OpenKofi()
    {
        if (AppLinks.Kofi is { } url)
            Open(url);
    }

    /// <summary>"Código-fonte": o repositório público do app no GitHub (GR-020, GPL-3.0).</summary>
    [RelayCommand]
    private void OpenSource() => Open(AppLinks.Repository);

    [RelayCommand]
    private void ToggleLicenses() => ShowLicenses = !ShowLicenses;

    [RelayCommand]
    private void OpenSite() => OpenPage(SitePage.Project);

    /// <summary>
    /// Versão recusada: a página do projeto no site, com o "Baixar para Windows". Não é a página da release que veio na
    /// resposta das releases, porque é essa resposta que não passou na conferência.
    /// </summary>
    [RelayCommand]
    private void OpenDownloadPage() => OpenPage(SitePage.Project);

    [RelayCommand]
    private void OpenTerms() => OpenPage(SitePage.Terms);

    [RelayCommand]
    private void OpenPrivacy() => OpenPage(SitePage.Privacy);

    /// <summary>Página do site no idioma do app.</summary>
    private void OpenPage(SitePage page) => Open(AppLinks.SitePageFor(page, Loc.Instance.Culture.Name));

    private void Open(Uri url) => _open(url);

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

    /// <summary>O THIRD-PARTY-NOTICES.txt que vai junto do app, com o texto integral de cada licença.</summary>
    [RelayCommand]
    private void OpenNotices()
    {
        var path = Path.Combine(AppContext.BaseDirectory, NoticesFile);
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            _logger.LogWarning(ex, "Não abriu {Path}", path);
        }
    }

    private void LoadSettings()
    {
        _loading = true;
        AutoUpdate = _settings.Settings.Updates.Auto;
        Channels.Sync();
        _loading = false;
        ShowUpdate();
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        LoadSettings();
        Changelog = [new ChangeEntry(loc.Format("About.ChangeVersion", _updates.Current), loc["About.Change.010"])];
        Credits =
        [
            Block(loc, "About.Credits", 3),
            Block(loc, "About.Privacy", 4),
            Block(loc, "About.Donation", 2),
            Block(loc, "About.Brands", 3),
        ];
    }

    private static CreditBlock Block(Loc loc, string key, int lines) =>
        new(loc[key], Enumerable.Range(1, lines).Select(n => loc[$"{key}.{n}"]).ToList());
}
