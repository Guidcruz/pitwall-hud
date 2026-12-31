using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using PitWall.Online;
using PitWall.Settings;

namespace PitWall.App.Services;

public enum UpdateState
{
    Idle,
    NotConfigured,
    Checking,
    UpToDate,
    Available,
    Downloading,

    /// <summary>Instalador baixado e conferido, esperando a hora de instalar.</summary>
    Ready,
    CheckFailed,
    DownloadFailed,

    /// <summary>
    /// O instalador da versão nova não tem o <c>.sig</c> ou a assinatura não confere: nada é instalado, o que foi
    /// baixado é apagado e a tela mostra o link para baixar pela página (decisão de 2026-11-24).
    /// </summary>
    Rejected,
}

/// <summary>
/// Atualizações (docs/03 §6). Com "Atualizar automaticamente", procura a cada 12 h, baixa e confere a versão nova e
/// instala quando a pessoa fecha o app ou quando o Windows abre o app de novo; nunca com o jogo aberto. Sem a opção,
/// só procura quando a pessoa pede, e baixa e instala pelo botão da tela Sobre. Fora da pasta de dados padrão
/// (<c>PITWALL_DATA_DIR</c>, o ambiente de teste) a opção não age (<see cref="AutoUpdatePolicy"/>): só os botões.
/// </summary>
public sealed class UpdateService
{
    public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(12);

    private const string PendingFile = "pending.json";

    private readonly SettingsService _settings;
    private readonly UpdateClient _client;
    private readonly string _folder;
    private readonly Func<bool> _inGame;
    private readonly AutoUpdatePolicy _policy;
    private readonly ILogger _logger;

    /// <summary>O .exe deste app, para a camada Authenticode (<see cref="InstallerSignature"/>); os testes passam um sem assinatura.</summary>
    private readonly string _currentExe;

    /// <summary>Abre o instalador; os testes passam um que só registra o pedido, sem abrir processo nenhum.</summary>
    private readonly Func<ProcessStartInfo, bool> _startProcess;

    /// <summary>O SHA-256 do instalador baixado (<see cref="UpdateClient.HashOf"/>); os testes passam um que falha.</summary>
    private readonly Func<string, string> _hashOf;
    private readonly DispatcherTimer _timer;
    private DateTime _lastCheckUtc = DateTime.MinValue;
    private bool _busy;
    private Pending? _pending;

    /// <summary>A versão recusada nesta sessão: não é baixada de novo a cada procura (só depois de abrir o app).</summary>
    private AppVersion? _rejected;

    public UpdateService(SettingsService settings, UpdateClient client, string folder, Func<bool> inGame,
        AutoUpdatePolicy policy, ILogger logger, string? currentExe = null, Func<ProcessStartInfo, bool>? startProcess = null,
        Func<string, string>? hashOf = null)
    {
        _hashOf = hashOf ?? UpdateClient.HashOf;
        _settings = settings;
        _client = client;
        _folder = folder;
        _inGame = inGame;
        _policy = policy;
        _logger = logger;
        _currentExe = currentExe ?? Environment.ProcessPath ?? "";
        _startProcess = startProcess ?? StartProcess;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Tick();
        State = client.IsConfigured ? UpdateState.Idle : UpdateState.NotConfigured;
        if (policy.DisabledReason is { } reason)
            _logger.LogInformation("Atualização automática desligada: {Reason}", reason);
        LoadPending();
    }

    /// <summary>
    /// "Atualizar automaticamente" vale agora: a opção do Sobre e a pasta de dados padrão. Decide a procura pelo relógio,
    /// o download sozinho e a instalação ao fechar ou ao abrir com o Windows.
    /// </summary>
    public bool AutoOn => _policy.IsOn(_settings.Settings.Updates);

    public AppVersion Current => _client.Current;
    public UpdateState State { get; private set; }

    /// <summary>A versão nova encontrada (ou já baixada).</summary>
    public AppVersion? NewVersion { get; private set; }

    public Uri? NotesPage { get; private set; }

    /// <summary>0 a 1, durante o download.</summary>
    public double Progress { get; private set; }

    public bool IsReady => State == UpdateState.Ready;

    public event EventHandler? Changed;

    /// <summary>Uma versão nova acabou de ficar pronta para instalar (para o aviso da bandeja).</summary>
    public event EventHandler? BecameReady;

    /// <summary>Procura na hora (botão "Verificar atualizações") ou pelo relógio (automático).</summary>
    public async Task CheckAsync(bool manual)
    {
        if (_busy || !_client.IsConfigured)
            return;
        _busy = true;
        try
        {
            if (State != UpdateState.Ready)
                SetState(UpdateState.Checking);
            _lastCheckUtc = DateTime.UtcNow;
            var settings = _settings.Settings;
            // Canal beta = acesso antecipado, aberto a todos (GR-020).
            var beta = settings.Updates.Channel == UpdateChannel.Beta;
            var (result, update) = await _client.CheckAsync(beta);
            _logger.LogInformation("Atualizações: {Result} ({Version})", result, update?.Version.ToString() ?? "-");
            switch (result)
            {
                case UpdateCheck.Available when update is not null:
                    NewVersion = update.Version;
                    NotesPage = update.Page;
                    if (_pending is not null && _pending.Version == update.Version.ToString() && File.Exists(PendingPath(_pending)))
                    {
                        SetState(UpdateState.Ready);
                        return;
                    }
                    if (update.Version == _rejected)
                    {
                        SetState(UpdateState.Rejected);
                        return;
                    }
                    SetState(UpdateState.Available);
                    if (AutoOn && !_inGame())
                        await DownloadCoreAsync(update);
                    break;
                case UpdateCheck.UpToDate:
                    if (State != UpdateState.Ready)
                        SetState(UpdateState.UpToDate);
                    break;
                case UpdateCheck.NotConfigured:
                    SetState(UpdateState.NotConfigured);
                    break;
                default:
                    if (State != UpdateState.Ready)
                        SetState(manual ? UpdateState.CheckFailed : UpdateState.Idle);
                    break;
            }
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>"Baixar e instalar" com o automático desligado: procura de novo e baixa o que encontrar.</summary>
    public async Task DownloadAsync()
    {
        if (_busy || !_client.IsConfigured)
            return;
        _busy = true;
        try
        {
            var settings = _settings.Settings;
            var beta = settings.Updates.Channel == UpdateChannel.Beta;
            var (result, update) = await _client.CheckAsync(beta);
            if (result == UpdateCheck.Available && update is not null && update.Version == _rejected)
                SetState(UpdateState.Rejected);
            else if (result == UpdateCheck.Available && update is not null)
                await DownloadCoreAsync(update);
            else
                SetState(result == UpdateCheck.UpToDate ? UpdateState.UpToDate : UpdateState.DownloadFailed);
        }
        finally
        {
            _busy = false;
        }
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    /// <summary>
    /// Abre o instalador conferido. Sem janelas (<paramref name="silent"/>) ao fechar o app ou ao iniciar com o Windows;
    /// com a barra de progresso do instalador pelo botão "Instalar agora". Depois disso o app precisa fechar.
    /// </summary>
    public bool Launch(bool silent, bool relaunch, bool autostart)
    {
        if (_pending is null || State != UpdateState.Ready || _inGame())
            return false;
        var path = PendingPath(_pending);
        // Confere de novo: o arquivo ficou no disco desde o download. Uma leitura só: o SHA-256 calculado agora vale para
        // o pending.json e para a assinatura Ed25519 do .sig guardado ao lado. O arquivo fica aberto (só leitura
        // compartilhada) da conferência até o instalador abrir, para ninguém trocá-lo no meio.
        var hold = AppVersion.TryParse(_pending.Version, out var version)
            ? _client.OpenVerifiedInstaller(path, version, _pending.Sha256)
            : null;
        if (hold is null || !InstallerSignature.IsAcceptable(path, _currentExe))
        {
            hold?.Dispose();
            _logger.LogWarning("Instalador baixado não confere mais; apagado");
            Discard();
            return false;
        }
        var args = (silent ? "/VERYSILENT" : "/SILENT") + " /SUPPRESSMSGBOXES /NORESTART /UPDATE=1"
                   + (relaunch ? " /RELAUNCH=1" : "") + (autostart ? " /AUTOSTART=1" : "");
        using (hold)
        {
            try
            {
                if (!_startProcess(new ProcessStartInfo(path, args) { UseShellExecute = true }))
                {
                    _logger.LogWarning("O instalador não abriu");
                    return false;
                }
                _logger.LogInformation("Instalando a versão {Version} ({Args})", _pending.Version, args);
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                _logger.LogWarning(ex, "O instalador não abriu");
                return false;
            }
        }
    }

    /// <summary>O jeito padrão de abrir o instalador (os testes trocam por um que não abre nada).</summary>
    private static bool StartProcess(ProcessStartInfo info)
    {
        using var process = Process.Start(info);
        return true;
    }

    private void Tick()
    {
        // Primeira procura um minuto depois de abrir; depois a cada 12 h, sempre fora do jogo.
        _timer.Interval = TimeSpan.FromMinutes(30);
        if (AutoOn && !_inGame() && DateTime.UtcNow - _lastCheckUtc >= CheckEvery)
            _ = CheckAsync(manual: false);
    }

    private async Task DownloadCoreAsync(UpdateInfo update)
    {
        Progress = 0;
        SetState(UpdateState.Downloading);
        var path = Path.Combine(_folder, update.FileName);
        var progress = new Progress<double>(p =>
        {
            // Na thread da interface (o Progress foi criado nela); avisa a cada 1%.
            if (p - Progress >= 0.01 || p >= 1)
            {
                Progress = p;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        });
        var result = await _client.DownloadAsync(update, path, progress);
        if (result is DownloadResult.Unsigned or DownloadResult.BadSignature)
        {
            // Sem cair no SHA-256 sozinho: a assinatura é a única prova de que o instalador saiu do publish.ps1.
            _logger.LogWarning("Instalador da versão {Version} recusado: {Result} (sem .sig ou assinatura que não confere); nada instalado e o download apagado",
                update.Version, result);
            _rejected = update.Version;
            TryDelete(path);
            TryDelete(path + InstallerEd25519.Extension);
            SetState(UpdateState.Rejected);
            return;
        }
        if (result != DownloadResult.Ok)
        {
            _logger.LogWarning("Download da versão {Version}: {Result}", update.Version, result);
            SetState(UpdateState.DownloadFailed);
            return;
        }
        if (!await Task.Run(() => InstallerSignature.IsAcceptable(path, _currentExe)))
        {
            _logger.LogWarning("Instalador da versão {Version} sem a assinatura do app; apagado", update.Version);
            TryDelete(path);
            TryDelete(path + InstallerEd25519.Extension);
            SetState(UpdateState.DownloadFailed);
            return;
        }

        try
        {
            var hash = await Task.Run(() => _hashOf(path));
            DeleteOthers(update.FileName);
            var pending = new Pending(update.Version.ToString(), update.FileName, hash, update.Page.AbsoluteUri);
            File.WriteAllText(Path.Combine(_folder, PendingFile), JsonSerializer.Serialize(pending));
            _pending = pending;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Erro de disco depois do download (auditoria de 27/11, C5): sem isso o estado ficava preso em "Baixando".
            _logger.LogWarning(ex, "Não deu para guardar a versão {Version} baixada; o instalador foi apagado", update.Version);
            // Uma versão pronta de antes também sai: o DeleteOthers pode já ter apagado o instalador dela.
            _pending = null;
            TryDelete(path);
            TryDelete(path + InstallerEd25519.Extension);
            TryDelete(Path.Combine(_folder, PendingFile));
            SetState(UpdateState.DownloadFailed);
            return;
        }
        _logger.LogInformation("Versão {Version} baixada e conferida", update.Version);
        SetState(UpdateState.Ready);
        BecameReady?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Um download de uma sessão anterior continua valendo se for de uma versão acima da atual.</summary>
    private void LoadPending()
    {
        try
        {
            var file = Path.Combine(_folder, PendingFile);
            if (!File.Exists(file))
                return;
            var pending = JsonSerializer.Deserialize<Pending>(File.ReadAllText(file));
            if (pending is null || !AppVersion.TryParse(pending.Version, out var version) || version <= _client.Current
                || !File.Exists(PendingPath(pending)) || !File.Exists(PendingPath(pending) + InstallerEd25519.Extension))
            {
                Discard();
                return;
            }
            _pending = pending;
            NewVersion = version;
            NotesPage = Uri.TryCreate(pending.Page, UriKind.Absolute, out var page) ? page : null;
            State = UpdateState.Ready;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning(ex, "Não deu para ler a atualização baixada");
        }
    }

    /// <summary>Apaga o instalador baixado (já instalado, velho ou que não confere).</summary>
    private void Discard()
    {
        _pending = null;
        DeleteOthers(keep: null);
        if (State == UpdateState.Ready)
            SetState(UpdateState.Idle);
    }

    private void DeleteOthers(string? keep)
    {
        try
        {
            if (!Directory.Exists(_folder))
                return;
            foreach (var file in Directory.EnumerateFiles(_folder))
            {
                var name = Path.GetFileName(file);
                // O instalador fica com a assinatura dele ao lado (o .sig, conferido de novo antes de instalar).
                if (!name.Equals(keep, StringComparison.OrdinalIgnoreCase)
                    && !(keep is not null && name.Equals(keep + InstallerEd25519.Extension, StringComparison.OrdinalIgnoreCase)))
                    TryDelete(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Não deu para limpar a pasta de atualizações");
        }
    }

    private string PendingPath(Pending pending) => Path.Combine(_folder, Path.GetFileName(pending.File));

    private void SetState(UpdateState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private sealed record Pending(string Version, string File, string Sha256, string Page);
}
