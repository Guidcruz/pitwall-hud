using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using PitWall.Core.Rules;
using PitWall.Overlays.Native;
using PitWall.Settings;

namespace PitWall.Overlays.Hosting;

/// <summary>Um overlay disponível. <paramref name="CreateContent"/> nulo = ainda não feito ("Em breve").</summary>
/// <param name="GhostSize">Tamanho do fantasma no modo edição, em pixels lógicos a 100%.</param>
/// <param name="RequiresDriving">Só com você ao volante (Inputs e Radar, docs/11).</param>
/// <param name="ParentId">
/// Parte de outro overlay (o Inputs separado): liga, desliga e segue o "Mostrar em" e a opacidade dele; posição e
/// escala são próprias.
/// </param>
/// <param name="Present">Se a janela existe agora (ex.: só com o Inputs separado); nulo = sempre.</param>
public sealed record OverlayDefinition(string Id, Size GhostSize, Func<FrameworkElement>? CreateContent,
    bool RequiresDriving = false, string? ParentId = null, Func<bool>? Present = null);

/// <summary>
/// Cria e controla as janelas de overlay: quem aparece (regras automáticas + "Mostrar em", docs/01), modo edição,
/// posições salvas no perfil e "sempre por cima". Roda na thread da interface.
/// </summary>
public sealed class OverlayManager : IDisposable
{
    private const int TopmostEveryTicks = 20; // 2 s

    private readonly Core.Abstractions.ITelemetrySource _telemetry;
    private readonly Func<Profile> _profile;
    private readonly Action<Profile> _saveProfile;
    private readonly Func<AppSettings> _settings;
    private readonly Func<IReadOnlyList<MonitorInfo>, MonitorInfo> _targetMonitor;
    private readonly Func<long> _clockMs;
    private readonly ILogger _logger;
    private readonly List<Entry> _entries = new();
    private readonly List<EditModeWindow> _editWindows = new();
    private readonly List<UndoEntry> _undo = new();
    private readonly DispatcherTimer _timer;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private int _tick;
    private bool _movedInEditMode;

    /// <param name="targetMonitor">
    /// A tela dos overlays (L.20, <see cref="PlacementMath.TargetMonitor"/>): onde nasce quem não tem posição salva.
    /// Nulo = a principal. Chamada uma vez por leva de overlays que aparecem (pode procurar a janela do jogo).
    /// </param>
    /// <param name="clockMs">
    /// Relógio em milissegundos da tela dos overlays guardada por 5 s (<see cref="ScreenTarget"/>). Nulo =
    /// <see cref="Environment.TickCount64"/>; os testes passam um que só anda quando eles mandam.
    /// </param>
    public OverlayManager(Core.Abstractions.ITelemetrySource telemetry, Func<Profile> profile,
        Action<Profile> saveProfile, Func<AppSettings> settings, ILogger logger,
        Func<IReadOnlyList<MonitorInfo>, MonitorInfo>? targetMonitor = null, Func<long>? clockMs = null)
    {
        _telemetry = telemetry;
        _profile = profile;
        _saveProfile = saveProfile;
        _settings = settings;
        _targetMonitor = targetMonitor ?? PlacementMath.Primary;
        _clockMs = clockMs ?? (() => Environment.TickCount64);
        _logger = logger;
        OverlayGuard.Logger = logger;
        // 10 Hz: o Radar precisa aparecer logo que um carro encosta.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => Tick();
    }

    public bool IsEditMode { get; private set; }

    public bool HideAll { get; private set; }

    public event Action<bool>? EditModeChanged;

    /// <summary>Ctrl+Shift+H ou o menu da bandeja esconderam/mostraram todos.</summary>
    public event Action<bool>? HideAllChanged;

    /// <summary>
    /// Saiu do modo edição depois de mexer em alguma posição (arrastar, setas, "Padrão", Ctrl+Z): a pergunta "Trazer os
    /// overlays para a tela do jogo?" não aparece mais (L.20).
    /// </summary>
    public event Action? PositionsEdited;

    public void Register(OverlayDefinition definition) => _entries.Add(new Entry(definition));

    /// <summary>Overlays que já têm conteúdo (os outros só aparecem como fantasma no modo edição).</summary>
    public IEnumerable<string> Implemented =>
        _entries.Where(e => e.Definition.CreateContent is not null).Select(e => e.Definition.Id);

    public void Start()
    {
        foreach (var entry in _entries)
        {
            entry.Window = new OverlayWindow(entry.Definition.Id, entry.Definition.GhostSize);
            entry.Window.SelectRequested += Select;
            entry.Window.EnableRequested += w => SetEnabled(w.OverlayId, true);
            entry.Window.SnapProvider = SnapFor;
            entry.Window.PlacementChanging += RememberForUndo;
            entry.Window.PlacementChanged += OnPlacementChanged;
            entry.Window.DefaultRequested += ResetToDefault;
            entry.Window.NudgeRequested += NudgeSelected;
            entry.Window.UndoRequested += Undo;
            entry.Window.ExitRequested += () => SetEditMode(false);
        }
        ApplyProfile();
        _timer.Start();
        Tick();
    }

    /// <summary>Reaplica perfil e configurações gerais (opacidade, escala, ligado) nas janelas.</summary>
    public void ApplyProfile()
    {
        var profile = _profile();
        var settings = _settings();
        foreach (var entry in _entries)
        {
            var config = profile.Overlay(entry.Definition.Id);
            var rules = RulesOf(entry, profile);
            var window = entry.Window!;
            if (rules.Enabled && entry.Definition.CreateContent is { } create && !window.HasOverlayContent)
                window.SetContent(create());
            window.SetScale(config.Scale);
            // Sem fundo, no modo edição fica um véu leve: dá para ver os limites e clicar (pixel 100% transparente
            // deixa o clique passar para a janela de baixo).
            var background = settings.BackgroundFor(profile, entry.Definition.ParentId ?? entry.Definition.Id);
            window.BackgroundOpacity = IsEditMode ? Math.Max(background, 0.2) : background;
            window.SetMode(IsEditMode, rules.Enabled, entry.Definition.CreateContent is not null);
        }
    }

    /// <summary>
    /// Outro perfil ficou ativo: reaplica e põe cada janela na posição do perfil novo. Quem troca de perfil sai do
    /// modo edição antes (<see cref="SetEditMode"/> grava as posições no perfil que estava ativo).
    /// </summary>
    public void ReloadProfile()
    {
        ApplyProfile();
        List<Entry> visible = new();
        foreach (var entry in _entries)
        {
            entry.Placed = false;
            entry.NearbyHold.Reset();
            entry.ApproachHold.Reset();
            if (entry.Window!.IsVisible)
                visible.Add(entry);
        }
        PlaceAll(visible);
        Tick();
    }

    public void ToggleEditMode() => SetEditMode(!IsEditMode);

    public void SetEditMode(bool on)
    {
        if (on == IsEditMode)
            return;
        IsEditMode = on;
        var moved = false;
        if (!on)
        {
            SavePlacements();
            foreach (var window in _editWindows)
                window.Close();
            _editWindows.Clear();
            _undo.Clear();
            moved = _movedInEditMode;
        }
        _movedInEditMode = false;

        var profile = _profile();
        foreach (var entry in _entries)
        {
            var rules = RulesOf(entry, profile);
            entry.Window!.SetMode(on, rules.Enabled, entry.Definition.CreateContent is not null);
        }
        Tick();
        if (on)
        {
            // Fundo, grade e guias só nos monitores com algum overlay: cada fundo é uma janela do tamanho do monitor
            // (no ultrawide, ~30 MB), e com três monitores o modo edição chegava a 190 MB. A faixa vai para o monitor
            // com mais overlays, que também recebe o teclado (Esc, setas, Ctrl+Z).
            var counts = new Dictionary<string, int>();
            foreach (var entry in _entries.Where(e => e.Window!.IsVisible))
            {
                var device = entry.Window!.CurrentMonitor().Device;
                counts[device] = counts.GetValueOrDefault(device) + 1;
            }
            var monitors = Monitors.All();
            var withOverlays = monitors.Where(m => counts.ContainsKey(m.Device)).ToList();
            if (withOverlays.Count == 0)
                withOverlays.Add(monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0]);
            var banner = withOverlays.OrderByDescending(m => counts.GetValueOrDefault(m.Device)).ThenByDescending(m => m.IsPrimary).First();
            foreach (var monitor in withOverlays)
                EnsureBackdrop(monitor, showBanner: ReferenceEquals(monitor, banner));
            BackdropFor(banner)?.Activate();
            RaiseOverlays();
        }
        _logger.LogInformation(on ? "Modo edição ligado" : "Modo edição desligado");
        EditModeChanged?.Invoke(on);
        if (moved)
            PositionsEdited?.Invoke();
    }

    /// <summary>O fundo do modo edição de um monitor; nulo se ele não tem.</summary>
    private EditModeWindow? BackdropFor(MonitorInfo monitor) =>
        _editWindows.FirstOrDefault(w => w.Monitor.Device == monitor.Device);

    private EditModeWindow EnsureBackdrop(MonitorInfo monitor, bool showBanner)
    {
        if (BackdropFor(monitor) is { } existing)
            return existing;
        var window = new EditModeWindow(monitor, showBanner);
        window.ExitRequested += () => SetEditMode(false);
        window.BackgroundClicked += () =>
        {
            Select(null);
            RaiseOverlays();
        };
        // Clicar no fundo o ativa, e o Windows o põe na frente das outras janelas "sempre por cima": os overlays
        // ficavam atrás dele e não dava mais para selecioná-los. Eles voltam para a frente.
        window.Activated += (_, _) => RaiseOverlays();
        window.NudgeRequested += NudgeSelected;
        window.UndoRequested += Undo;
        window.Show();
        _editWindows.Add(window);
        return window;
    }

    /// <summary>Encaixe do overlay arrastado: nos outros overlays e na área útil do monitor onde ele está (guias no fundo).</summary>
    private SnapResult SnapFor(OverlayWindow moving, PixelRect rect)
    {
        if (!IsEditMode)
            return new SnapResult(rect.X, rect.Y, []);
        var monitor = OverlayWindow.MonitorOf(rect);
        var others = _entries
            .Where(e => e.Window is { IsVisible: true } w && !ReferenceEquals(w, moving))
            .Select(e => e.Window!.BodyRect)
            .ToList();
        var result = SnapMath.Snap(rect, others, monitor.WorkArea, monitor.DpiScale);
        foreach (var backdrop in _editWindows)
        {
            if (backdrop.Monitor.Device == monitor.Device)
                backdrop.ShowGuides(result.Guides);
            else
                backdrop.ClearGuides();
        }
        return result;
    }

    private void OnPlacementChanged(OverlayWindow window)
    {
        if (!IsEditMode)
            return;
        // Um clique só para selecionar também passa por aqui (apertar e soltar o botão): conta como mexer só se a
        // posição ou a escala saiu da que ficou guardada para o Ctrl+Z ao apertar.
        var (bx, by) = window.BodyOrigin;
        if (_undo.Count == 0 || !ReferenceEquals(_undo[^1].Window, window)
            || _undo[^1].X != bx || _undo[^1].Y != by || _undo[^1].Scale != window.OverlayScale)
            _movedInEditMode = true;
        foreach (var backdrop in _editWindows)
            backdrop.ClearGuides();
        // Levado para um monitor que ainda não tinha fundo: ele ganha grade e guias (depois do arrasto, para a
        // janela nova não atrapalhar o mouse).
        var monitor = window.CurrentMonitor();
        if (BackdropFor(monitor) is null)
        {
            EnsureBackdrop(monitor, showBanner: false);
            RaiseOverlays();
        }
    }

    /// <summary>Setas no fundo do modo edição: desloca o overlay selecionado (pixels lógicos → físicos do monitor dele).</summary>
    private void NudgeSelected(int dxDip, int dyDip)
    {
        var window = _entries.Select(e => e.Window!).FirstOrDefault(w => w.IsSelected && w.IsVisible);
        if (window is null)
            return;
        _movedInEditMode = true;
        var dpi = window.CurrentMonitor().DpiScale;
        // Várias setas seguidas desfazem de uma vez.
        if (_undo.Count == 0 || !_undo[^1].Nudge || !ReferenceEquals(_undo[^1].Window, window))
            Push(window, nudge: true);
        window.Nudge((int)Math.Round(dxDip * dpi), (int)Math.Round(dyDip * dpi));
    }

    private void RememberForUndo(OverlayWindow window) => Push(window, nudge: false);

    private void Push(OverlayWindow window, bool nudge)
    {
        var (x, y) = window.BodyOrigin;
        _undo.Add(new UndoEntry(window, x, y, window.OverlayScale, nudge));
        if (_undo.Count > 50)
            _undo.RemoveAt(0);
    }

    /// <summary>Ctrl+Z: volta a última mudança de posição ou escala (até sair do modo edição).</summary>
    private void Undo()
    {
        if (_undo.Count == 0)
            return;
        var last = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _movedInEditMode = true;
        last.Window.SetScale(last.Scale);
        last.Window.UpdateLayout();
        last.Window.MoveBodyTo(last.X, last.Y);
        Select(last.Window);
    }

    /// <summary>
    /// A escala da tela do overlay (a de um perfil novo nela, <see cref="Core.Calc.InitialOverlayScale"/>): a do "Padrão"
    /// do modo edição, a do "Restaurar padrão" da tela de configurar e a da pílula "Tela · N%" (D2 e D3 da L.34). A tela é
    /// a da maior parte do overlay, se ele está na tela; senão a da posição salva; senão a tela dos overlays. Sem tela
    /// nenhuma (ou com erro ao lê-las), 100 %.
    /// </summary>
    public double ScreenScaleFor(string id)
    {
        try
        {
            var monitors = Monitors.All();
            if (monitors.Count == 0)
                return Core.Calc.InitialOverlayScale.Normal;
            var entry = _entries.FirstOrDefault(e => e.Definition.Id == id);
            var monitor = entry is { Placed: true, Window: { IsVisible: true } window }
                ? window.CurrentMonitor()
                : _profile().Overlay(id).Placement is { } saved
                    ? PlacementMath.ResolveMonitor(saved, monitors)
                    : ScreenTarget(monitors);
            return Core.Calc.InitialOverlayScale.For(monitor.Bounds.Height, monitor.DpiScale);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Não deu para ler a tela do overlay {Overlay}; a escala da tela fica em 100%", id);
            return Core.Calc.InitialOverlayScale.Normal;
        }
    }

    private MonitorInfo? _screenTarget;
    private long _screenTargetAt;

    /// <summary>
    /// A tela dos overlays para o <see cref="ScreenScaleFor"/>, guardada por 5 s: em "Na tela do jogo" ela procura a janela
    /// do jogo (<c>FindGameWindow</c>, que percorre os processos), e o docs/11 §Monitores só faz essa procura ao conectar,
    /// quando um overlay sem posição salva aparece, quando a pessoa abre a escolha e ao abrir a tela de configurar, não a
    /// cada clique nela (revisão da L.34). O mesmo jeito do <c>Monitors.Ids</c>; o relógio vem do construtor.
    /// </summary>
    private MonitorInfo ScreenTarget(IReadOnlyList<MonitorInfo> monitors)
    {
        var now = _clockMs();
        if (_screenTarget is null || now - _screenTargetAt > 5000)
        {
            _screenTarget = TargetOrPrimary(monitors);
            _screenTargetAt = now;
        }
        return _screenTarget;
    }

    /// <summary>
    /// "Padrão" na etiqueta: a posição inicial no monitor onde o overlay está, com a escala que um perfil novo teria nele
    /// (<see cref="Core.Calc.InitialOverlayScale"/>; decisão do Guilherme de 2026-11-27; até ali, 100 %).
    /// </summary>
    private void ResetToDefault(OverlayWindow window)
    {
        Push(window, nudge: false);
        _movedInEditMode = true;
        var monitor = window.CurrentMonitor();
        window.SetScale(Core.Calc.InitialOverlayScale.For(monitor.Bounds.Height, monitor.DpiScale));
        window.UpdateLayout();
        var (w, h) = window.BodySize;
        var entry = _entries.First(e => ReferenceEquals(e.Window, window));
        var (nx, ny) = DefaultPositionFor(entry, monitor, w, h);
        window.MoveBodyTo(nx, ny);
    }

    private sealed record UndoEntry(OverlayWindow Window, int X, int Y, double Scale, bool Nudge);

    public void ToggleHideAll() => SetHideAll(!HideAll);

    public void SetHideAll(bool hide)
    {
        if (hide == HideAll)
            return;
        HideAll = hide;
        Tick();
        HideAllChanged?.Invoke(hide);
    }

    /// <summary>Ctrl+Shift+1…8: liga/desliga um overlay.</summary>
    public void ToggleOverlay(string id) => SetEnabled(id, !_profile().Overlay(id).Enabled);

    public void SetEnabled(string id, bool enabled)
    {
        var entry = _entries.FirstOrDefault(e => e.Definition.Id == id);
        if (entry?.Definition.CreateContent is null)
            return;
        var profile = _profile();
        _saveProfile(profile.With(id, profile.Overlay(id) with { Enabled = enabled }));
        ApplyProfile();
        Tick();
    }

    public void Dispose()
    {
        _timer.Stop();
        if (IsEditMode)
            SetEditMode(false);
        foreach (var entry in _entries)
        {
            entry.Window?.SetContentActive(false);
            entry.Window?.Close();
        }
    }

    private void Select(OverlayWindow? selected)
    {
        foreach (var entry in _entries)
            entry.Window!.SetSelected(ReferenceEquals(entry.Window, selected));
        selected?.BringToTop();
    }

    /// <summary>Modo edição: os overlays acima do fundo escurecido, o selecionado por último (fica por cima de todos).</summary>
    private void RaiseOverlays()
    {
        OverlayWindow? selected = null;
        foreach (var entry in _entries)
        {
            if (entry.Window is not { IsVisible: true } window)
                continue;
            window.BringToTop();
            if (window.IsSelected)
                selected = window;
        }
        selected?.BringToTop();
    }

    private void Tick()
    {
        var profile = _profile();
        var settings = _settings();
        var connector = _telemetry.Current;
        var snapshot = connector.Latest;
        var reassertTopmost = ++_tick % TopmostEveryTicks == 0;
        List<Entry>? toPlace = null;

        foreach (var entry in _entries)
        {
            var rules = RulesOf(entry, profile);
            var implemented = entry.Definition.CreateContent is not null;
            // O "Aparecer" é só do Radar (L.19: à parte das sessões do "Mostrar em"); "com carro chegando" usa a distância
            // escolhida, com a folga enquanto já há carro dentro.
            var appear = entry.Definition.Id == OverlayIds.Radar ? profile.Radar.Appear : RadarAppear.Always;
            var approach = appear == RadarAppear.CarsApproaching
                ? entry.ApproachHold.Threshold(Core.Calc.Radar.ApproachMeters(profile.Radar.ApproachCarsOrDefault))
                : 0;
            var rule = VisibilityRules.ShouldShow(rules.ShowIn, profile.Rules, connector.State, snapshot,
                entry.Definition.RequiresDriving, appear, approach);
            if (appear == RadarAppear.CarsNearby)
                rule = entry.NearbyHold.Apply(rule, _clock.Elapsed.TotalSeconds);
            else if (appear == RadarAppear.CarsApproaching)
                rule = entry.ApproachHold.Apply(rule, _clock.Elapsed.TotalSeconds);
            var present = entry.Definition.Present?.Invoke() ?? true;
            var show = present && (IsEditMode || (!HideAll && rules.Enabled && implemented && rule));
            var window = entry.Window!;

            if (show && !window.IsVisible)
            {
                window.Show();
                if (entry.Placed)
                    window.BringToTop();
                else
                    (toPlace ??= new()).Add(entry);
            }
            else if (!show && window.IsVisible)
            {
                window.Hide();
            }
            window.SetContentActive(show && rules.Enabled && implemented);
            if (show && reassertTopmost && !IsEditMode)
                window.BringToTop();
        }

        // Só depois de ligar o conteúdo: antes do primeiro Refresh o Combustível tem 0×0 e nascia em cima do Relative.
        if (toPlace is not null)
            PlaceAll(toPlace);
    }

    /// <summary>
    /// Posiciona os overlays que acabaram de aparecer (ou todos, ao trocar de perfil), já com o conteúdo ligado: um
    /// passo de layout para todos e depois as posições, cada uma já sabendo o tamanho real dos vizinhos que estão na
    /// tela (o modo edição mostra todos de uma vez). A ordem da regra fica no <see cref="PlacementMath.DefaultLayout"/>.
    /// </summary>
    private void PlaceAll(List<Entry> entries)
    {
        foreach (var entry in entries)
            entry.Window!.UpdateLayout();
        var profile = _profile();
        var monitors = Monitors.All();
        // A tela dos overlays uma vez por leva: em "Na tela do jogo" ela procura a janela do jogo.
        MonitorInfo? target = null;
        MonitorInfo Target() => target ??= TargetOrPrimary(monitors);
        foreach (var entry in entries)
        {
            Place(entry, profile.Overlay(entry.Definition.Id), monitors, Target);
            entry.Placed = true;
            entry.Window!.BringToTop();
        }
    }

    /// <summary>A tela dos overlays; a principal se a conta falhar (a janela do jogo sumindo no meio, por exemplo).</summary>
    private MonitorInfo TargetOrPrimary(IReadOnlyList<MonitorInfo> monitors)
    {
        try
        {
            return _targetMonitor(monitors);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Não deu para achar a tela dos overlays; vale a principal");
            return PlacementMath.Primary(monitors);
        }
    }

    private void Place(Entry entry, OverlayConfig config, IReadOnlyList<MonitorInfo> monitors, Func<MonitorInfo> target)
    {
        var window = entry.Window!;
        var (w, h) = window.BodySize;
        if (PlacementMath.SavedPosition(config.Placement, monitors, w, h, window.DpiScale) is { } saved)
        {
            // Posição salva: as posições padrão não mexem nela. O tamanho na conta é o da escala da tela salva, e depois
            // de ir para lá o corpo fica dentro da área útil (L.34: a escala da tela pode ter mudado desde que a
            // posição foi salva, e pela conta o overlay preso à direita passaria da tela).
            window.MoveBodyTo(saved.X, saved.Y);
            window.KeepInsideWorkArea();
        }
        else if (entry.Definition.ParentId is { } parentId && _profile().Overlay(parentId).Placement is { } parentPlacement)
        {
            // Parte nova do Inputs separado: começa onde o Inputs estava, uma ao lado da outra.
            // O tamanho na escala da tela salva do Inputs, como na posição salva (L.34).
            var monitor = PlacementMath.ResolveMonitor(parentPlacement, monitors);
            var (px, py) = PlacementMath.SavedPosition(parentPlacement, monitors, w, h, window.DpiScale)!.Value;
            var (x, y) = SideBySide(entry, parentId, px, py, monitor);
            window.MoveBodyTo(x, y);
            window.KeepInsideWorkArea();
        }
        else
        {
            // Sem posição salva: a posição padrão na tela dos overlays (L.20; antes, sempre a principal).
            var (x, y) = DefaultPositionFor(entry, target(), w, h);
            window.MoveBodyTo(x, y);
            window.KeepInsideWorkArea();
        }
    }

    /// <summary>
    /// A tela dos overlays mudou (Configurações ou introdução): quem está na tela sem posição salva vai para a posição
    /// padrão na tela nova. Quem tem posição salva fica (para esses, o "Trazer todos para esta tela"). No modo edição
    /// nada muda: as posições ainda não gravadas são da pessoa.
    /// </summary>
    public void PlaceUnsaved()
    {
        // A tela dos overlays mudou: a guardada para a escala da pílula "Tela" e do "Restaurar" é a antiga (revisão da L.34).
        _screenTarget = null;
        if (IsEditMode)
            return;
        var profile = _profile();
        var unsaved = _entries
            .Where(e => e.Placed && e.Window!.IsVisible && profile.Overlay(e.Definition.Id).Placement is null)
            .ToList();
        foreach (var entry in unsaved)
            entry.Placed = false;
        if (unsaved.Count > 0)
            PlaceAll(unsaved);
    }

    /// <summary>
    /// A tela com mais overlays agora: os ligados que estão na tela e, dos outros ligados, a posição salva. Nula sem
    /// nenhum overlay com lugar (um perfil novo que ainda não mostrou nada: os overlays vão nascer na tela dos overlays).
    /// </summary>
    public MonitorInfo? OverlaysMonitor()
    {
        var monitors = Monitors.All();
        var profile = _profile();
        var counts = new Dictionary<string, (MonitorInfo Monitor, int Count)>();
        void Count(MonitorInfo m) => counts[m.Device] = (m, counts.GetValueOrDefault(m.Device).Count + 1);
        foreach (var entry in _entries)
        {
            if (!RulesOf(entry, profile).Enabled || !(entry.Definition.Present?.Invoke() ?? true))
                continue;
            var window = entry.Window!;
            if (entry.Placed && window.IsVisible)
            {
                Count(window.CurrentMonitor());
            }
            else if (profile.Overlay(entry.Definition.Id).Placement is { } saved)
            {
                Count(PlacementMath.ResolveMonitor(saved, monitors));
            }
        }
        return counts.Count == 0 ? null : counts.Values.OrderByDescending(c => c.Count).First().Monitor;
    }

    /// <summary>
    /// "Trazer todos para esta tela" (L.20): cada overlay com lugar (na tela agora ou com posição salva, ligado ou não)
    /// vai para a tela de destino com a mesma distância da borda mais perto, ou o mesmo centro relativo se está no meio
    /// (<see cref="PlacementMath.MoveToMonitor"/>), e a posição nova fica salva no perfil; a escala e o resto não
    /// mudam. Quem nunca teve lugar nasce na posição padrão da tela dos overlays. Sai do modo edição antes (grava o que
    /// estava sendo arrumado). O backup é de quem chama.
    /// </summary>
    public void MoveAllTo(MonitorInfo target)
    {
        SetEditMode(false);
        var monitors = Monitors.All();
        var profile = _profile();
        var moved = 0;
        List<(Entry Entry, PixelRect Body, MonitorInfo From)> shown = new();
        foreach (var entry in _entries)
        {
            var id = entry.Definition.Id;
            var config = profile.Overlay(id);
            var window = entry.Window!;
            PixelRect body;
            MonitorInfo from;
            if (entry.Placed && window.IsVisible)
            {
                var (x, y) = window.BodyOrigin;
                var (w, h) = window.BodySize;
                body = new PixelRect(x, y, w, h);
                from = OverlayWindow.MonitorOf(body);
                shown.Add((entry, body, from));
            }
            else if (config.Placement is { } saved)
            {
                from = PlacementMath.ResolveMonitor(saved, monitors);
                var (w, h) = SizeOf(id, from);
                var (x, y) = PlacementMath.ToPixels(saved, from, w, h);
                body = new PixelRect(x, y, w, h);
            }
            else
            {
                continue;
            }
            var (nx, ny) = PlacementMath.MoveToMonitor(body, from, target);
            profile = profile.With(id, config with { Placement = PlacementMath.FromPixels(nx, ny, target) });
            moved++;
        }
        _saveProfile(profile);
        _logger.LogInformation("Overlays trazidos para {Monitor} ({Width}x{Height}): {Count} posições salvas no perfil {Profile}",
            target.Device, target.Bounds.Width, target.Bounds.Height, moved, profile.Name);
        ReloadProfile();
        AnchorWithTheRealSize(shown, target);
    }

    /// <summary>
    /// Segunda passada do "Trazer todos" (L.34), uma vez, para os que estavam na tela: já na tela nova, com o conteúdo
    /// medido na escala dela, o overlay vai para o lugar da mesma regra com o tamanho que tem de fato
    /// (<see cref="PlacementMath.MoveToMonitor(PixelRect, MonitorInfo, MonitorInfo, (int, int)?)"/>). Na 1ª rodada do teste
    /// a 125 %, o Relative preso à direita ficou a 88 da borda em vez de 91: a largura da conta (439 × 1,25) não era a que
    /// ele teve lá (442 lógicos). A posição nova fica salva no perfil.
    /// </summary>
    private void AnchorWithTheRealSize(List<(Entry Entry, PixelRect Body, MonitorInfo From)> shown, MonitorInfo target)
    {
        var profile = _profile();
        var fixedCount = 0;
        foreach (var (entry, body, from) in shown)
        {
            var window = entry.Window!;
            if (!entry.Placed || !window.IsVisible || Math.Abs(window.DpiScale - target.DpiScale) > 0.001)
                continue;
            window.UpdateLayout();
            var (x, y) = window.BodyOrigin;
            var (nx, ny) = PlacementMath.MoveToMonitor(body, from, target, window.BodySize);
            if (nx == x && ny == y)
                continue;
            window.MoveBodyTo(nx, ny);
            window.KeepInsideWorkArea();
            var (fx, fy) = window.BodyOrigin;
            var id = entry.Definition.Id;
            profile = profile.With(id, profile.Overlay(id) with { Placement = PlacementMath.FromPixels(fx, fy, target) });
            fixedCount++;
        }
        if (fixedCount == 0)
            return;
        _saveProfile(profile);
        _logger.LogInformation("Overlays trazidos: {Count} posições refeitas com o tamanho na tela nova", fixedCount);
    }

    /// <summary>Regras de quem aparece (ligado, "Mostrar em"): as do próprio overlay ou, numa parte, as do overlay dela.</summary>
    private static OverlayConfig RulesOf(Entry entry, Profile profile) =>
        profile.Overlay(entry.Definition.ParentId ?? entry.Definition.Id);

    /// <summary>
    /// Posição inicial pela regra das posições padrão (as partes do Inputs separado lado a lado no lugar do Inputs), com
    /// o tamanho real dos vizinhos que estão na tela e o de referência dos outros.
    /// </summary>
    private (int X, int Y) DefaultPositionFor(Entry entry, MonitorInfo monitor, int w, int h)
    {
        // O próprio overlay na mesma conta dos vizinhos: pixels da escala do Windows do monitor de destino.
        var (width, height) = InMonitorPixels(entry.Window!, monitor, w, h);
        return PlacementMath.DefaultPosition(entry.Definition.Id, monitor, width, height, id => SizeOf(id, monitor));
    }

    /// <summary>Medida da janela (pixels da escala do Windows em que ela está) em pixels da escala do monitor.</summary>
    private static (int Width, int Height) InMonitorPixels(OverlayWindow window, MonitorInfo monitor, int w, int h) =>
        PlacementMath.InScale(w, h, window.DpiScale, monitor.DpiScale);

    /// <summary>
    /// Tamanho de um overlay para as posições padrão, em pixels físicos do monitor: o maior entre o de referência (vezes
    /// a escala dele) e o real, se ele está na tela com conteúdo (um fantasma não conta). Nunca menor que a referência:
    /// fora do modo edição o conteúdo pode crescer depois (as linhas chegam, a estratégia aparece).
    /// </summary>
    private (int Width, int Height) SizeOf(string id, MonitorInfo monitor)
    {
        var reference = PlacementMath.ReferencePixels(id, ScaleOf(id), monitor.DpiScale);
        var window = _entries.FirstOrDefault(e => e.Definition.Id == id)?.Window;
        if (window is not { IsVisible: true, ShowsContent: true })
            return reference;
        var (bodyWidth, bodyHeight) = window.BodySize;
        var (w, h) = InMonitorPixels(window, monitor, bodyWidth, bodyHeight);
        return (Math.Max(reference.Width, w), Math.Max(reference.Height, h));
    }

    /// <summary>
    /// A parte depois das anteriores do mesmo overlay, na ordem em que foram registradas, com 10 px entre elas; a
    /// largura de cada uma segue a escala dela (num perfil novo, a da altura da tela, docs/05 §5.23).
    /// </summary>
    private (int X, int Y) SideBySide(Entry entry, string parentId, int x, int y, MonitorInfo monitor)
    {
        var before = _entries.Where(e => e.Definition.ParentId == parentId)
            .TakeWhile(e => !ReferenceEquals(e, entry))
            .Select(e => (e.Definition.GhostSize.Width, ScaleOf(e.Definition.Id)));
        return (PlacementMath.SideBySide(x, before, monitor.DpiScale), y);
    }

    /// <summary>A escala atual do overlay (a da janela, que no modo edição já tem o que ainda não foi gravado).</summary>
    private double ScaleOf(string id) =>
        _entries.FirstOrDefault(e => e.Definition.Id == id)?.Window?.OverlayScale ?? _profile().Overlay(id).Scale;

    /// <summary>Ao sair do modo edição: posição e escala de cada overlay vão para o perfil (docs/01 §Modo edição).</summary>
    private void SavePlacements()
    {
        var profile = _profile();
        foreach (var entry in _entries.Where(e => e.Placed && e.Window!.IsVisible))
        {
            var window = entry.Window!;
            var (x, y) = window.BodyOrigin;
            // A tela com a maior parte do corpo (L.34): com o canto de cima à esquerda, um overlay com 20 pixels na tela
            // vizinha era salvo nela.
            var monitor = window.CurrentMonitor();
            var config = profile.Overlay(entry.Definition.Id);
            profile = profile.With(entry.Definition.Id, config with
            {
                Placement = PlacementMath.FromPixels(x, y, monitor),
                Scale = window.OverlayScale,
            });
        }
        _saveProfile(profile);
        _logger.LogInformation("Posições dos overlays salvas no perfil {Profile}", profile.Name);
    }

    private sealed class Entry(OverlayDefinition definition)
    {
        public OverlayDefinition Definition { get; } = definition;
        public OverlayWindow? Window { get; set; }
        public bool Placed { get; set; }
        public HideDelay NearbyHold { get; } = new(VisibilityRules.NearbyHideDelaySec);
        public ApproachHold ApproachHold { get; } = new();
    }
}
