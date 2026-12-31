using PitWall.Core.Abstractions;
using PitWall.Overlays.Native;
using PitWall.Settings;

namespace PitWall.Overlays.Hosting;

/// <summary>
/// Conversões entre a posição salva (relativa ao monitor) e pixels físicos, grade de 32 px e posições padrão.
/// Sem WPF, para testar.
/// </summary>
public static class PlacementMath
{
    /// <summary>Grade do modo edição, em pixels lógicos (docs/02: 32 px).</summary>
    public const double GridDip = 32;

    /// <summary>
    /// Monitor da posição salva: o de mesmo identificador; senão mesmo nome e retângulo; senão mesmo retângulo; senão o
    /// único com o mesmo tamanho; senão mesmo nome; senão o principal (docs/11: se o monitor sumir, vai para o
    /// principal na mesma posição relativa). O nome fica por último porque o Windows renumera os monitores (DISPLAY1
    /// vira DISPLAY2 depois de reiniciar ou atualizar o driver), e o retângulo muda quando a posição deles muda: em
    /// 2026-10-15 os dois mudaram juntos e só o tamanho ainda dizia qual era o ultrawide.
    /// </summary>
    public static MonitorInfo ResolveMonitor(OverlayPlacement p, IReadOnlyList<MonitorInfo> monitors) =>
        Resolve(p.MonitorId, p.MonitorDevice, new PixelRect(p.MonitorX, p.MonitorY, p.MonitorWidth, p.MonitorHeight), monitors);

    /// <summary>
    /// A tela guardada (a escolhida na "Tela dos overlays"), achada como a de uma posição salva, sem cair na principal:
    /// nula quando nenhuma das buscas acha a tela (ela está desconectada). Mudar a resolução não a desconecta: o
    /// identificador e o nome continuam achando a mesma tela.
    /// </summary>
    public static MonitorInfo? FindMonitor(MonitorRef r, IReadOnlyList<MonitorInfo> monitors) =>
        Find(r.Id, r.Device, new PixelRect(r.X, r.Y, r.Width, r.Height), monitors);

    private static MonitorInfo Resolve(string? savedId, string device, PixelRect rect, IReadOnlyList<MonitorInfo> monitors) =>
        Find(savedId, device, rect, monitors) ?? Primary(monitors);

    private static MonitorInfo? Find(string? savedId, string device, PixelRect rect, IReadOnlyList<MonitorInfo> monitors)
    {
        bool SameRect(MonitorInfo m) => m.Bounds == rect;
        bool SameSize(MonitorInfo m) => m.Bounds.Width == rect.Width && m.Bounds.Height == rect.Height;
        var sameSize = monitors.Where(SameSize).Take(2).ToList();
        return (savedId is { Length: > 0 } id ? monitors.FirstOrDefault(m => m.Id == id) : null)
               ?? monitors.FirstOrDefault(m => m.Device == device && SameRect(m))
               ?? monitors.FirstOrDefault(SameRect)
               ?? (sameSize.Count == 1 ? sameSize[0] : null)
               ?? monitors.FirstOrDefault(m => m.Device == device);
    }

    /// <summary>O monitor principal (o primeiro, se o Windows não marcou nenhum).</summary>
    public static MonitorInfo Primary(IReadOnlyList<MonitorInfo> monitors) => monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];

    /// <summary>Como guardar um monitor na "Tela dos overlays" (nome, retângulo e identificador).</summary>
    public static MonitorRef RefOf(MonitorInfo m) => new(m.Device, m.Bounds.X, m.Bounds.Y, m.Bounds.Width, m.Bounds.Height, m.Id);

    /// <summary>
    /// O monitor de uma janela (a do jogo): o que tem a maior parte dela, como o Windows faz; no empate, o primeiro da
    /// lista. Nulo se a janela não cai em nenhum (fora da área de trabalho).
    /// </summary>
    public static MonitorInfo? MonitorOfWindow(ScreenRect window, IReadOnlyList<MonitorInfo> monitors)
    {
        MonitorInfo? best = null;
        long bestArea = 0;
        foreach (var m in monitors)
        {
            long w = Math.Min(window.Right, m.Bounds.Right) - Math.Max(window.X, m.Bounds.X);
            long h = Math.Min(window.Bottom, m.Bounds.Bottom) - Math.Max(window.Y, m.Bounds.Y);
            if (w <= 0 || h <= 0 || w * h <= bestArea)
                continue;
            best = m;
            bestArea = w * h;
        }
        return best;
    }

    /// <summary>
    /// A tela de um overlay (docs/11): a que tem a maior parte do <b>corpo</b> (o overlay, sem a margem do modo edição nem
    /// a etiqueta). A etiqueta, as setas, o "Padrão", o encaixe, a posição salva e o "Trazer todos" medem nela. Nula se o
    /// corpo não cai em tela nenhuma. É a conta do Windows (a maior parte), mas não o mesmo retângulo: o Windows dá a escala
    /// pela janela inteira, com a margem (34 lógicos em cima, 14 embaixo) e a etiqueta, que pode ser mais larga que um
    /// overlay estreito. Perto da divisa os dois podem discordar; o fim do arrasto (<see cref="AfterScaleChange"/>) cuida
    /// para a escala que o app aplica não ser trocada de volta pelo Windows. Até a L.34 cada lugar olhava um ponto (o canto
    /// de cima à esquerda, ou 8 pixels para dentro dele): no teste a 150 % (2026-11-27), o Standings com 20 dos 1227
    /// pixels na 2K e o resto na 1080p a 150 % foi contado na 2K, com a etiqueta em "x 2540", o "Padrão" na principal e a
    /// posição salva na tela errada, enquanto o Windows mantinha a janela a 150 %.
    /// </summary>
    public static MonitorInfo? MonitorOfBody(PixelRect body, IReadOnlyList<MonitorInfo> monitors) =>
        MonitorOfWindow(new ScreenRect(body.X, body.Y, Math.Max(body.Width, 1), Math.Max(body.Height, 1)), monitors);

    /// <summary>Passos do caminho até o meio da área útil em <see cref="AfterScaleChange"/>.</summary>
    private const int StableSteps = 8;

    /// <summary>
    /// O corpo e a janela quando a troca de escala que ficou para o fim do arrasto é aplicada (L.40; decisão 5 da
    /// auditoria de 2026-11-27). No arrasto do modo edição a janela fica na escala da tela de onde saiu: trocar no meio
    /// piscava com a tela escalada à esquerda ou acima de uma a 100 %. O overlay crescia a partir do canto de cima à
    /// esquerda, em direção à divisa, a maior parte da janela voltava para a outra tela, e o Windows trocava a escala de
    /// novo a cada movimento. Ao soltar:
    /// <list type="number">
    /// <item>o corpo muda de tamanho em volta do ponto parado (o que estava sob o cursor continua sob ele);</item>
    /// <item>fica dentro da área útil da tela dele, como quando o conteúdo cresce (<c>KeepInsideWorkArea</c>); maior que
    /// ela, centrado;</item>
    /// <item>se a maior parte da janela inteira (a conta do Windows, com a margem e a etiqueta) ainda cair numa tela com
    /// outra escala, vai em direção ao meio da área útil (só no eixo em que a janela passa da tela) até não cair mais.
    /// Senão o Windows trocaria a escala de volta.</item>
    /// </list>
    /// Sem WPF, para testar; só no soltar, nunca por quadro.
    /// </summary>
    /// <param name="body">O corpo ao soltar, em pixels físicos, na escala em que a janela ficou no arrasto.</param>
    /// <param name="window">A janela inteira ao soltar (corpo, margem e etiqueta), na mesma escala.</param>
    /// <param name="anchorX">O ponto parado (o cursor; nas alças, o canto oposto), preso ao corpo.</param>
    /// <param name="anchorY">O mesmo, na vertical.</param>
    /// <param name="factor">A escala nova ÷ a escala em que a janela estava.</param>
    /// <param name="target">A tela do corpo (<see cref="MonitorOfBody"/>), de onde vem a escala nova.</param>
    /// <param name="monitors">As telas conectadas.</param>
    public static (PixelRect Body, PixelRect Window) AfterScaleChange(PixelRect body, PixelRect window, int anchorX, int anchorY,
        double factor, MonitorInfo target, IReadOnlyList<MonitorInfo> monitors)
    {
        int Scaled(int value) => (int)Math.Round(value * factor);
        var ax = Clamp(anchorX, body.X, body.Right);
        var ay = Clamp(anchorY, body.Y, body.Bottom);
        var w = Scaled(body.Width);
        var h = Scaled(body.Height);
        var work = target.WorkArea;
        var x = Inside(ax - Scaled(ax - body.X), work.X, work.Width, w);
        var y = Inside(ay - Scaled(ay - body.Y), work.Y, work.Height, h);

        // A janela em volta do corpo, na escala nova: a margem e a etiqueta são lógicas e crescem junto.
        var left = Scaled(body.X - window.X);
        var top = Scaled(body.Y - window.Y);
        var ww = Scaled(window.Width);
        var wh = Scaled(window.Height);
        // Só anda no eixo em que a janela passa da tela: um overlay estreito encostado na divisa da esquerda anda para o
        // lado, não para baixo.
        var screen = target.Bounds;
        var middleX = x - left < screen.X || x - left + ww > screen.Right ? work.X + (work.Width - w) / 2 : x;
        var middleY = y - top < screen.Y || y - top + wh > screen.Bottom ? work.Y + (work.Height - h) / 2 : y;
        var (bx, by) = (x, y);
        for (var step = 0; step <= StableSteps; step++)
        {
            bx = x + (int)Math.Round((middleX - x) * (double)step / StableSteps);
            by = y + (int)Math.Round((middleY - y) * (double)step / StableSteps);
            var windows = MonitorOfWindow(new ScreenRect(bx - left, by - top, ww, wh), monitors);
            if (windows is not null && Math.Abs(windows.DpiScale - target.DpiScale) < 0.001)
                break;
        }
        return (new PixelRect(bx, by, w, h), new PixelRect(bx - left, by - top, ww, wh));
    }

    /// <summary>
    /// Um eixo do <see cref="AfterScaleChange"/>: dentro da área útil; o corpo maior que ela fica centrado (sobra o mesmo
    /// dos dois lados), e não encostado na esquerda ou em cima.
    /// </summary>
    private static int Inside(int value, int start, int length, int size) =>
        size > length ? start + (length - size) / 2 : Math.Clamp(value, start, start + length - size);

    /// <summary>
    /// A escala que o fim de um arrasto aplica (L.40), ou nula se nenhuma. Aplica quando o Windows trocou a escala no meio
    /// do arrasto, ou quando ele vê a janela noutra escala que a do WPF (2ª rodada da revisão da L.40, B1): o Delta, de
    /// corpo estreito e etiqueta larga, encaixado na borda da 2K com a 1080p a 150 % ao lado, tem o corpo na 2K e a maior
    /// parte da janela na 1080p. O Windows já a vê a 150 % e, levado depois para dentro da 1080p, não manda aviso nenhum:
    /// sem esta segunda condição o overlay ficava a 100 % numa tela a 150 %. Mesmo assim, a escala é a da tela com a
    /// maior parte do corpo: com ela igual à da janela, nada muda (um clique só para selecionar não mexe na escala).
    /// </summary>
    /// <param name="deferred">O Windows trocou a escala no meio do arrasto.</param>
    /// <param name="windowsDpi">O dpi que o Windows dá à janela agora (GetDpiForWindow).</param>
    /// <param name="windowScale">A escala em que a janela desenha (a do WPF).</param>
    /// <param name="bodyScreenScale">A escala da tela com a maior parte do corpo; nula fora de todas. Só é pedida quando
    /// pode haver troca: um clique comum não lista as telas.</param>
    public static double? ScaleAfterDrag(bool deferred, uint windowsDpi, double windowScale, Func<double?> bodyScreenScale)
    {
        if (!deferred && windowsDpi == (uint)Math.Round(windowScale * 96))
            return null;
        if (bodyScreenScale() is not { } target || windowScale <= 0 || Math.Abs(target - windowScale) < 0.001)
            return null;
        return target;
    }

    /// <summary>
    /// A tela dos overlays agora (L.20): a escolhida (a principal, se ela não estiver conectada) ou, em "Na tela do
    /// jogo", a do jogo, e a principal com o jogo fechado. É onde nasce um perfil novo, para onde vão o "Restaurar
    /// padrões" e os pacotes da introdução e onde é medida a escala inicial (docs/05 §5.23).
    /// </summary>
    /// <param name="gameWindow">A janela do jogo (<c>ITelemetryConnector.FindGameWindow</c>); nula com o jogo fechado.</param>
    public static MonitorInfo TargetMonitor(OverlayScreenSettings choice, IReadOnlyList<MonitorInfo> monitors, ScreenRect? gameWindow)
    {
        if (choice.Mode == OverlayScreenMode.Monitor && choice.Monitor is { } chosen)
            return FindMonitor(chosen, monitors) ?? Primary(monitors);
        return (gameWindow is { } window ? MonitorOfWindow(window, monitors) : null) ?? Primary(monitors);
    }

    /// <summary>
    /// A pergunta ao abrir o jogo (decisão do Guilherme de 2026-11-16): só em "Na tela do jogo", uma vez (nem depois de
    /// um "não", nem se a pessoa já mexeu nas posições), e só quando o jogo está numa tela e os overlays em outra. Sem
    /// overlay posicionado não pergunta: os que aparecerem nascem na tela do jogo.
    /// </summary>
    public static bool ShouldAskToMove(OverlayScreenSettings choice, MonitorInfo? game, MonitorInfo? overlays) =>
        choice.Mode == OverlayScreenMode.Game && !choice.GamePromptDone && game is not null && overlays is not null
        && game.Device != overlays.Device;

    /// <summary>
    /// "Trazer todos para esta tela" (L.20; decisão do Guilherme de 2026-11-16, a mesma distância da borda): o canto de
    /// cima à esquerda do overlay na tela nova. Em cada eixo o overlay se prende à âncora mais perto dele: a borda de
    /// início (esquerda ou cima), a de fim (direita ou baixo) ou o centro. A distância até uma borda é o vão entre o
    /// overlay e ela; até o centro, a distância entre o centro do overlay e o da área útil. Preso a uma borda, o vão até
    /// ela continua o mesmo (vezes a escala do Windows nova ÷ antiga): 32 px na 1080p continuam 32 no ultrawide. No
    /// meio (mais perto do centro que das duas bordas), o centro do overlay fica na mesma fração da área útil. No empate,
    /// vale a borda, e entre as duas a de início. O tamanho acompanha a escala do Windows da tela nova; se não cabe,
    /// fica dentro da área útil, a partir do canto de cima à esquerda.
    /// </summary>
    /// <param name="body">O corpo do overlay na tela de origem, em pixels físicos dela.</param>
    public static (int X, int Y) MoveToMonitor(PixelRect body, MonitorInfo from, MonitorInfo to) =>
        MoveToMonitor(body, from, to, null);

    /// <summary>
    /// O mesmo, com o tamanho que o overlay tem de fato na tela nova (pixels físicos dela). Na tela com outra escala o
    /// conteúdo é medido de novo e não fica exatamente o de antes vezes a escala (L.34, 1ª rodada do teste a 125 %: o
    /// Relative de 439×284 lógicos ficou com 442×284), e o preso à direita, posto com a largura da conta, ficava 3 pixels
    /// mais perto da borda (88 em vez de 91). Com o tamanho real, o vão até a borda presa sai exato.
    /// </summary>
    public static (int X, int Y) MoveToMonitor(PixelRect body, MonitorInfo from, MonitorInfo to, (int Width, int Height)? sizeThere)
    {
        var factor = from.DpiScale > 0 ? to.DpiScale / from.DpiScale : 1.0;
        var w = sizeThere is { } real ? real.Width : (int)Math.Round(body.Width * factor);
        var h = sizeThere is { } realSize ? realSize.Height : (int)Math.Round(body.Height * factor);
        var src = from.WorkArea;
        var dst = to.WorkArea;
        var x = MoveOnAxis(body.X - src.X, body.Width, src.Width, dst.X, dst.Width, w, factor);
        var y = MoveOnAxis(body.Y - src.Y, body.Height, src.Height, dst.Y, dst.Height, h, factor);
        return (Clamp(x, dst.X, dst.Right - w), Clamp(y, dst.Y, dst.Bottom - h));
    }

    /// <summary>Um eixo do <see cref="MoveToMonitor"/>: <paramref name="offset"/> é a posição a partir do início da área útil.</summary>
    private static int MoveOnAxis(int offset, int size, int length, int newOrigin, int newLength, int newSize, double factor)
    {
        if (length <= 0)
            return newOrigin;
        var start = Math.Max(0, offset);
        var end = Math.Max(0, length - (offset + size));
        var center = offset + size / 2.0;
        if (Math.Abs(center - length / 2.0) < Math.Min(start, end))
            return newOrigin + (int)Math.Round(center / length * newLength - newSize / 2.0);
        return start <= end
            ? newOrigin + (int)Math.Round(start * factor)
            : newOrigin + newLength - (int)Math.Round(end * factor) - newSize;
    }

    /// <summary>Canto superior esquerdo do overlay em pixels, sempre dentro da área útil do monitor.</summary>
    public static (int X, int Y) ToPixels(OverlayPlacement p, MonitorInfo m, int width, int height)
    {
        var work = m.WorkArea;
        var x = work.X + (int)Math.Round(p.RelX * work.Width);
        var y = work.Y + (int)Math.Round(p.RelY * work.Height);
        return (Clamp(x, work.X, work.Right - width), Clamp(y, work.Y, work.Bottom - height));
    }

    public static OverlayPlacement FromPixels(int x, int y, MonitorInfo m)
    {
        var work = m.WorkArea;
        return new OverlayPlacement(m.Device, m.Bounds.X, m.Bounds.Y, m.Bounds.Width, m.Bounds.Height,
            (x - work.X) / (double)work.Width, (y - work.Y) / (double)work.Height, m.Id);
    }

    /// <summary>Encosta na grade (32 px lógicos por padrão) do monitor, a partir do canto da área útil.</summary>
    public static int Snap(int value, int origin, double dpiScale, double gridDip = GridDip)
    {
        var grid = gridDip * dpiScale;
        return origin + (int)Math.Round(Math.Round((value - origin) / grid) * grid);
    }

    /// <summary>
    /// Posição de um overlay que já tem lugar salvo no perfil: no monitor salvo (ou no que fica no lugar dele), dentro da
    /// área útil. Nulo sem posição salva, e aí vale a padrão (<see cref="DefaultPosition"/>). As posições padrão só valem
    /// para quem não tem posição salva (perfil novo, overlay que nunca passou pelo modo edição) e para o botão "Padrão"
    /// do modo edição: mudar a regra delas não mexe no que já foi salvo.
    /// </summary>
    /// <param name="width">Largura do corpo agora, em pixels físicos da escala <paramref name="windowDpiScale"/>.</param>
    /// <param name="height">Altura do corpo, na mesma escala.</param>
    /// <param name="windowDpiScale">
    /// A escala do Windows em que a janela foi medida (a da tela em que ela está agora); 0 = a da tela salva. A janela
    /// ainda não foi para a tela salva, e lá o corpo fica do tamanho dela (L.34): medido a 100 % e levado para uma tela a
    /// 150 %, o Relative de 443 px fica com 664, e a conta para não passar da área útil tem de usar os 664.
    /// </param>
    public static (int X, int Y)? SavedPosition(OverlayPlacement? saved, IReadOnlyList<MonitorInfo> monitors, int width, int height,
        double windowDpiScale = 0)
    {
        if (saved is null)
            return null;
        var monitor = ResolveMonitor(saved, monitors);
        var (w, h) = InScale(width, height, windowDpiScale, monitor.DpiScale);
        return ToPixels(saved, monitor, w, h);
    }

    /// <summary>
    /// Uma medida em pixels físicos de uma escala do Windows levada para outra (o WPF guarda o tamanho lógico ao trocar a
    /// janela de tela, PerMonitorV2). Escala zerada ou inválida dos dois lados: a medida fica como está.
    /// </summary>
    public static (int Width, int Height) InScale(int width, int height, double fromDpiScale, double toDpiScale)
    {
        if (!(fromDpiScale > 0) || !(toDpiScale > 0) || !double.IsFinite(fromDpiScale) || !double.IsFinite(toDpiScale))
            return (width, height);
        var factor = toDpiScale / fromDpiScale;
        return ((int)Math.Round(width * factor), (int)Math.Round(height * factor));
    }

    // Tamanhos de referência: o corpo de cada overlay com a cena de exemplo do modo edição, as opções padrão e a versão
    // gratuita, em pixels lógicos a 100 % (medidos com tools/qa/edit-mode.ps1 -OnlyGrid; a 115 % deram estes vezes 1,15).
    // Inputs, Delta e Setores são de 2026-11-16, depois da L.17, e o Radar é o círculo da L.16 (160×160). Standings,
    // Relative, Combustível e Sessão ficam com os de 2026-11-15, maiores que os de 2026-11-16 (809×405, 439×284, 294×326
    // e 286×159): a conta usa o maior entre a referência e o real, e a folga cobre o que cresce depois (a faixa de
    // classe mais rápida, a conta da parada, o aviso de entrar no box, mais itens no Sessão). As partes do Inputs
    // separado usam o tamanho do fantasma.
    private static readonly Dictionary<string, (double Width, double Height)> Reference = new()
    {
        [OverlayIds.Standings] = (858, 438),
        [OverlayIds.Relative] = (443, 314),
        [OverlayIds.Inputs] = (355, 132),
        [OverlayIds.Fuel] = (294, 421),
        [OverlayIds.Session] = (286, 259),
        [OverlayIds.Delta] = (286, 91),
        [OverlayIds.Radar] = (160, 160),
        [OverlayIds.Map] = (307, 212),
        [OverlayIds.Sectors] = (333, 171),
        [OverlayIds.InputsTrace] = (230, 110),
        [OverlayIds.InputsPedals] = (80, 120),
        [OverlayIds.InputsWheel] = (90, 120),
    };

    /// <summary>Tamanho de referência do overlay, em pixels lógicos a 100 % (0×0 se não for um overlay conhecido).</summary>
    public static (double Width, double Height) ReferenceSize(string id) => Reference.TryGetValue(id, out var size) ? size : (0, 0);

    /// <summary>Tamanho de referência vezes a escala do overlay e a do Windows, arredondado como a janela faz.</summary>
    public static (int Width, int Height) ReferencePixels(string id, double scale, double dpiScale)
    {
        var (w, h) = ReferenceSize(id);
        return ((int)Math.Round(w * scale * dpiScale), (int)Math.Round(h * scale * dpiScale));
    }

    // Tamanho do fantasma no modo edição (overlay desligado, ou ainda sem conteúdo), em pixels lógicos a 100 %. Nunca
    // maior que a referência: um fantasma não conta como tamanho real, e os vizinhos reservam o lugar dele pela
    // referência. Um fantasma maior cobria o vizinho (o do Delta tinha 150 de altura, e o Setores nascia 16 abaixo dos 90
    // da referência; teste Ghosts_fit_in_the_reference_sizes).
    private static readonly Dictionary<string, (double Width, double Height)> Ghosts = new()
    {
        [OverlayIds.Standings] = (560, 260),
        [OverlayIds.Relative] = (352, 224),
        [OverlayIds.Inputs] = (353, 125),
        [OverlayIds.Fuel] = (290, 330),
        [OverlayIds.Session] = (286, 200),
        [OverlayIds.Delta] = (286, 90),
        [OverlayIds.Radar] = (160, 160),
        [OverlayIds.Map] = (307, 212),
        [OverlayIds.Sectors] = (330, 160),
        [OverlayIds.InputsTrace] = (230, 110),
        [OverlayIds.InputsPedals] = (80, 120),
        [OverlayIds.InputsWheel] = (90, 120),
    };

    /// <summary>Tamanho do fantasma do overlay no modo edição, em pixels lógicos a 100 % (0×0 se não for conhecido).</summary>
    public static (double Width, double Height) GhostSize(string id) => Ghosts.TryGetValue(id, out var size) ? size : (0, 0);

    private enum Align { Start, Center, End }

    /// <summary>
    /// Posição padrão no primeiro uso, dentro do monitor dado (a tela dos overlays, <see cref="TargetMonitor"/>, desde a
    /// L.20; antes, o principal), pela regra do docs/04 ("Posições padrão") e do docs/05 §5.23. Todos os overlays entram
    /// na conta, ligados ou não, para a posição de um não depender de quais estão ligados.
    /// </summary>
    /// <param name="width">Largura do corpo agora, em pixels físicos (0 = ainda vazio: vale a de referência).</param>
    /// <param name="sizeOf">
    /// Tamanho de cada overlay em pixels físicos: o real dos que estão na tela com conteúdo, a referência vezes a escala
    /// dos outros. Nulo = a referência a 100 %. O lugar reservado é o maior entre o tamanho do próprio overlay e o que
    /// <paramref name="sizeOf"/> diz dele; o overlay fica encostado no canto do lugar (ou no centro, os do centro).
    /// </param>
    public static (int X, int Y) DefaultPosition(string id, MonitorInfo m, int width, int height,
        Func<string, (int Width, int Height)>? sizeOf = null)
    {
        var work = m.WorkArea;
        (int Width, int Height) SizeOf(string other) => sizeOf?.Invoke(other) ?? ReferencePixels(other, 1.0, m.DpiScale);
        var reserved = SizeOf(id);
        var slotSize = (Math.Max(width, reserved.Width), Math.Max(height, reserved.Height));
        var slots = DefaultLayout(m, other => other == id ? slotSize : SizeOf(other));
        if (!slots.TryGetValue(id, out var slot))
        {
            var (fx, fy) = (work.X + (int)(64 * m.DpiScale), work.Y + (int)(64 * m.DpiScale));
            return (Clamp(fx, work.X, work.Right - width), Clamp(fy, work.Y, work.Bottom - height));
        }

        var w = width > 1 ? width : slot.Width;
        var h = height > 1 ? height : slot.Height;
        var (alignX, alignY) = AlignOf(id);
        var x = alignX switch
        {
            Align.End => slot.Right - w,
            Align.Center => slot.X + (slot.Width - w) / 2,
            _ => slot.X,
        };
        var y = alignY == Align.End ? slot.Bottom - h : slot.Y;
        return (Clamp(x, work.X, work.Right - w), Clamp(y, work.Y, work.Bottom - h));
    }

    /// <summary>Canto em que o overlay encosta dentro do lugar dele (o lugar pode ser maior que ele).</summary>
    private static (Align X, Align Y) AlignOf(string id) => id switch
    {
        OverlayIds.Relative or OverlayIds.Fuel => (Align.End, Align.Start),
        OverlayIds.Session => (Align.Start, Align.End),
        OverlayIds.Map => (Align.End, Align.End),
        OverlayIds.Delta or OverlayIds.Sectors or OverlayIds.Radar => (Align.Center, Align.Start),
        OverlayIds.Inputs => (Align.Center, Align.End),
        OverlayIds.InputsTrace or OverlayIds.InputsPedals or OverlayIds.InputsWheel => (Align.Start, Align.End),
        _ => (Align.Start, Align.Start),
    };

    /// <summary>
    /// O lugar de cada overlay (pixels físicos), calculado nesta ordem: Standings, Relative, Combustível, Session, Mapa,
    /// Delta, Setores, Inputs (com as partes do Inputs separado lado a lado no lugar dele) e Radar. Cada um tem um ponto
    /// preferido (docs/04): o Standings no canto de cima à esquerda, o Relative no de cima à direita, o Combustível ao lado
    /// do Relative (ou embaixo dele, quando a primeira fila não cabe), o Session e o Mapa nos cantos de baixo, o Delta no
    /// alto do centro, o Setores embaixo dele, o Inputs embaixo no centro e o Radar no centro, nunca acima do Setores. Se
    /// o ponto preferido cobre algum dos de antes (com 16 de vão), o overlay vai para o lugar livre mais perto dele, entre
    /// o preferido e os encostados (com o vão) nas bordas dos de antes; se não há lugar livre, fica no preferido.
    /// </summary>
    public static IReadOnlyDictionary<string, PixelRect> DefaultLayout(MonitorInfo m, Func<string, (int Width, int Height)> sizeOf)
    {
        var work = m.WorkArea;
        int Px(double dip) => (int)(dip * m.DpiScale);
        var gap = Px(16);
        var placed = new List<PixelRect>();
        var slots = new Dictionary<string, PixelRect>();
        int CenterX(int w) => work.X + (work.Width - w) / 2;
        int CenterY(int h) => work.Y + (work.Height - h) / 2;

        PixelRect Put(string id, (int Width, int Height) size, int px, int py)
        {
            var rect = Free(work, placed, gap, size.Width, size.Height, px, py);
            placed.Add(rect);
            slots[id] = rect;
            return rect;
        }

        var standingsSize = sizeOf(OverlayIds.Standings);
        var relativeSize = sizeOf(OverlayIds.Relative);
        var fuelSize = sizeOf(OverlayIds.Fuel);
        var deltaSize = sizeOf(OverlayIds.Delta);
        var sectorsSize = sizeOf(OverlayIds.Sectors);

        Put(OverlayIds.Standings, standingsSize, work.X + Px(32), work.Y + Px(64));
        var relative = Put(OverlayIds.Relative, relativeSize, work.Right - Px(32) - relativeSize.Width, work.Y + Px(64));

        // A primeira fila do Completo: Standings, o centro (Delta e Setores), Combustível e Relative, com os vãos. Se não
        // cabe na largura, o Combustível desce para baixo do Relative (decisão de 2026-11-15).
        var row = Px(32) + standingsSize.Width + gap + Math.Max(deltaSize.Width, sectorsSize.Width) + gap
                  + fuelSize.Width + Px(32) + relativeSize.Width + Px(32);
        if (row <= work.Width)
            Put(OverlayIds.Fuel, fuelSize, relative.X - Px(32) - fuelSize.Width, relative.Y);
        else
            Put(OverlayIds.Fuel, fuelSize, relative.Right - fuelSize.Width, relative.Bottom + gap);

        var sessionSize = sizeOf(OverlayIds.Session);
        Put(OverlayIds.Session, sessionSize, work.X + Px(32), work.Bottom - Px(64) - sessionSize.Height);
        var mapSize = sizeOf(OverlayIds.Map);
        Put(OverlayIds.Map, mapSize, work.Right - Px(32) - mapSize.Width, work.Bottom - Px(64) - mapSize.Height);

        var delta = Put(OverlayIds.Delta, deltaSize, CenterX(deltaSize.Width), work.Y + Px(96));
        var sectors = Put(OverlayIds.Sectors, sectorsSize, CenterX(sectorsSize.Width), delta.Bottom + gap);

        // O lugar do Inputs cabe o inteiro e as três partes do Inputs separado lado a lado (10 de vão entre elas).
        string[] parts = [OverlayIds.InputsTrace, OverlayIds.InputsPedals, OverlayIds.InputsWheel];
        var partSizes = parts.Select(sizeOf).ToArray();
        var partsWidth = partSizes.Sum(p => p.Width) + Px(10) * (parts.Length - 1);
        var inputsSize = sizeOf(OverlayIds.Inputs);
        var inputsSlot = (Width: Math.Max(inputsSize.Width, partsWidth), Height: Math.Max(inputsSize.Height, partSizes.Max(p => p.Height)));
        var inputs = Put(OverlayIds.Inputs, inputsSlot, CenterX(inputsSlot.Width), work.Bottom - Px(64) - inputsSlot.Height);

        var radarSize = sizeOf(OverlayIds.Radar);
        Put(OverlayIds.Radar, radarSize, CenterX(radarSize.Width), Math.Max(CenterY(radarSize.Height), sectors.Bottom + gap));

        // As partes: lado a lado, centradas no lugar do Inputs e encostadas embaixo dele (o lugar já foi reservado).
        var x = inputs.X + (inputs.Width - partsWidth) / 2;
        for (var i = 0; i < parts.Length; i++)
        {
            slots[parts[i]] = new PixelRect(x, inputs.Bottom - partSizes[i].Height, partSizes[i].Width, partSizes[i].Height);
            x += partSizes[i].Width + Px(10);
        }
        return slots;
    }

    /// <summary>
    /// O lugar livre (a pelo menos <paramref name="gap"/> de cada um dos já postos, dentro da área útil) mais perto do
    /// ponto preferido (distância em linha reta): o próprio ponto ou um encostado, com o vão, numa borda de um dos já
    /// postos. Os candidatos combinam cada y (o preferido e, para cada já posto, na ordem em que foi posto, logo abaixo e
    /// logo acima dele) com cada x (o preferido e, na mesma ordem, logo à direita e logo à esquerda de cada um), todos
    /// presos à área útil; o laço de fora é o dos y. No empate fica o primeiro candidato nessa ordem. Sem lugar livre, o
    /// ponto preferido.
    /// </summary>
    private static PixelRect Free(PixelRect work, List<PixelRect> placed, int gap, int w, int h, int px, int py)
    {
        int InX(int x) => Clamp(x, work.X, work.Right - w);
        int InY(int y) => Clamp(y, work.Y, work.Bottom - h);
        px = InX(px);
        py = InY(py);
        var xs = new List<int> { px };
        var ys = new List<int> { py };
        foreach (var r in placed)
        {
            xs.Add(InX(r.Right + gap));
            xs.Add(InX(r.X - gap - w));
            ys.Add(InY(r.Bottom + gap));
            ys.Add(InY(r.Y - gap - h));
        }

        PixelRect? best = null;
        var bestDistance = long.MaxValue;
        foreach (var y in ys)
        {
            foreach (var x in xs)
            {
                var rect = new PixelRect(x, y, w, h);
                if (placed.Any(r => Near(rect, r, gap)))
                    continue;
                long dx = x - px, dy = y - py;
                var distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    best = rect;
                    bestDistance = distance;
                }
            }
        }
        return best ?? new PixelRect(px, py, w, h);
    }

    /// <summary>Se cobrem ou ficam a menos de <paramref name="gap"/> um do outro nos dois eixos.</summary>
    private static bool Near(PixelRect a, PixelRect b, int gap) =>
        a.X < b.Right + gap && b.X < a.Right + gap && a.Y < b.Bottom + gap && b.Y < a.Bottom + gap;

    /// <summary>
    /// X de uma parte do Inputs separado, ao lado das que vêm antes dela: a largura de cada uma (em pixels lógicos a
    /// 100 %) vezes a escala dela, mais 10 entre elas, convertido para pixels pela escala do Windows.
    /// </summary>
    public static int SideBySide(int x, IEnumerable<(double WidthDip, double Scale)> before, double dpiScale)
    {
        foreach (var (width, scale) in before)
            x += (int)Math.Round((width * scale + 10) * dpiScale);
        return x;
    }

    private static int Clamp(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);
}
