using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;
using PitWall.Settings;

namespace PitWall.Overlays.Tests;

/// <summary>
/// A "Tela dos overlays" (L.20, decisões do Guilherme de 2026-11-16; docs/05 §5.23 e docs/11 §Monitores): a tela do
/// jogo pela janela dele, a tela que vale agora, a pergunta ao abrir o jogo, o "Trazer todos para esta tela" com a
/// mesma distância da borda mais perto (os do meio, com o mesmo centro relativo) e a lista numerada com a miniatura. As telas são as do PC do Guilherme em 2026-11-15 (CLAUDE.md),
/// com barra de tarefas de 48 px na 2K, no ultrawide e na 1080p.
/// </summary>
public class OverlayScreenTests
{
    private static readonly MonitorInfo Qhd = new(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
    private static readonly MonitorInfo Ultrawide = new(@"\\.\DISPLAY2", new(-343, 1440, 5120, 1440), new(-343, 1440, 5120, 1392), 1.0, false,
        Id: @"\\?\DISPLAY#LGUW#5&1&0&UID4352");
    private static readonly MonitorInfo Full = new(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
    private static readonly MonitorInfo[] Three = [Ultrawide, Full, Qhd];

    private static readonly OverlayScreenSettings OnGame = new();

    // --- A tela do jogo ---

    [Fact]
    public void Game_window_filling_the_ultrawide_is_on_the_ultrawide() =>
        PlacementMath.MonitorOfWindow(new ScreenRect(-343, 1440, 5120, 1440), Three).Should().Be(Ultrawide);

    [Fact]
    public void Window_across_two_screens_is_on_the_one_with_more_of_it()
    {
        // 1000×800 em (2200, 400): 360×800 na 2K e 640×800 na 1080p.
        PlacementMath.MonitorOfWindow(new ScreenRect(2200, 400, 1000, 800), Three).Should().Be(Full);
    }

    [Fact]
    public void Overlay_over_the_border_belongs_to_the_screen_with_most_of_it()
    {
        // L.34, 1º teste na tela a 150 % (2026-11-27): o Standings arrastado até 20 pixels para dentro da 2K, com o corpo
        // de 1227×612 em (2540,500), tem 20 colunas na 2K e 1207 na 1080p a 150 %. A tela dele é a 1080p (o Windows
        // manteve a janela a 150 %). Com a regra antiga, o canto de cima à esquerda (e o ponto 8 pixels para dentro dele)
        // caía na 2K, e a etiqueta, as setas, o "Padrão" e a posição salva mediam na 2K.
        var full150 = Full with { DpiScale = 1.5 };
        IReadOnlyList<MonitorInfo> screens = [Qhd, Ultrawide, full150];
        var body = new PixelRect(2540, 500, 1227, 612);

        PlacementMath.MonitorOfBody(body, screens).Should().Be(full150);
        PlacementMath.MonitorOfBody(new PixelRect(2548, 508, 1, 1), screens).Should().Be(Qhd, "o ponto da regra antiga é da 2K");
        // Com a maior parte na 2K, é a 2K.
        PlacementMath.MonitorOfBody(new PixelRect(2560 - 700, 500, 1227, 612), screens).Should().Be(Qhd);
        PlacementMath.MonitorOfBody(new PixelRect(-32000, -32000, 100, 100), screens).Should().BeNull();
    }

    // --- A escala no fim do arrasto (L.40, decisão 5 da auditoria de 2026-11-27) ---
    // A 1080p a 150 % à esquerda da 2K (como o Guilherme a põe para o teste) ou acima dela, com o ultrawide embaixo. O
    // Standings do teste a 150 % da L.34: corpo de 1227×612 a 150 %, 818×408 a 100 %; a janela tem a margem do modo
    // edição (14 lógicos dos lados e embaixo, 34 em cima): 846×456 a 100 %, 1269×684 a 150 %.

    private static readonly MonitorInfo Left150 = new(@"\\.\DISPLAY3", new(-1920, 360, 1920, 1080), new(-1920, 360, 1920, 1032), 1.5, false);
    private static readonly MonitorInfo Above150 = new(@"\\.\DISPLAY3", new(320, -1080, 1920, 1080), new(320, -1080, 1920, 1032), 1.5, false);
    private static readonly MonitorInfo[] ScaledLeft = [Ultrawide, Left150, Qhd];
    private static readonly MonitorInfo[] ScaledAbove = [Ultrawide, Above150, Qhd];

    /// <summary>A janela de um corpo com a margem do modo edição numa escala.</summary>
    private static ScreenRect WindowOf(int bodyX, int bodyY, int bodyW, int bodyH, double dpi) =>
        new(bodyX - (int)Math.Round(14 * dpi), bodyY - (int)Math.Round(34 * dpi), bodyW + (int)Math.Round(28 * dpi),
            bodyH + (int)Math.Round(48 * dpi));

    private static PixelRect Pixels(ScreenRect r) => new(r.X, r.Y, r.Width, r.Height);

    private static ScreenRect Screen(PixelRect r) => new(r.X, r.Y, r.Width, r.Height);

    [Fact]
    public void Dragged_onto_the_scaled_screen_on_the_left_the_scale_does_not_bounce_back()
    {
        // Da 2K para a esquerda: o corpo a 100 % com 430 px na 1080p e 388 na 2K, a janela com 444 e 402. O risco da
        // auditoria: crescendo a partir do canto de cima à esquerda (o MoveBodyTo até a L.40), a janela de 1269 px fica com
        // 451 na 1080p e 818 na 2K, e o Windows a põe de volta a 100 % no movimento seguinte.
        var body = new PixelRect(-430, 500, 818, 408);
        var window = WindowOf(body.X, body.Y, body.Width, body.Height, 1.0);
        PlacementMath.MonitorOfBody(body, ScaledLeft).Should().Be(Left150);
        PlacementMath.MonitorOfWindow(window, ScaledLeft).Should().Be(Left150);
        PlacementMath.MonitorOfWindow(WindowOf(body.X, body.Y, 1227, 612, 1.5), ScaledLeft).Should().Be(Qhd,
            "crescendo a partir do canto, a maior parte volta para a 2K: era a piscada");

        // Solto com o mouse 40×40 para dentro do corpo: cresce em volta do mouse e fica dentro da área útil da 1080p, com a
        // borda direita na divisa; a janela tem 21 px na 2K e o resto na 1080p, e o Windows a mantém a 150 %.
        var (newBody, newWindow) = PlacementMath.AfterScaleChange(body, Pixels(window), -390, 540, 1.5, Left150, ScaledLeft);

        newBody.Should().Be(new PixelRect(-1227, 480, 1227, 612));
        newWindow.Should().Be(new PixelRect(-1248, 429, 1269, 684));
        PlacementMath.MonitorOfWindow(Screen(newWindow), ScaledLeft).Should().Be(Left150);
    }

    [Fact]
    public void Dragged_from_the_scaled_screen_on_the_left_to_the_main_one_the_scale_does_not_bounce_back()
    {
        // Da 1080p a 150 % para a 2K: o corpo de 1227 px com 600 na 1080p e 627 na 2K. Encolhendo a partir do canto, a
        // janela de 846 px ficaria com 614 na 1080p e 232 na 2K, e o Windows a poria de volta a 150 %.
        var body = new PixelRect(-600, 500, 1227, 612);
        var window = WindowOf(body.X, body.Y, body.Width, body.Height, 1.5);
        PlacementMath.MonitorOfBody(body, ScaledLeft).Should().Be(Qhd);
        PlacementMath.MonitorOfWindow(WindowOf(body.X, body.Y, 818, 408, 1.0), ScaledLeft).Should().Be(Left150,
            "encolhendo a partir do canto, a maior parte volta para a 1080p");

        var (newBody, newWindow) = PlacementMath.AfterScaleChange(body, Pixels(window), -540, 560, 1 / 1.5, Qhd, ScaledLeft);

        newBody.Should().Be(new PixelRect(0, 520, 818, 408));
        newWindow.Should().Be(new PixelRect(-14, 486, 846, 456));
        PlacementMath.MonitorOfWindow(Screen(newWindow), ScaledLeft).Should().Be(Qhd);
    }

    [Fact]
    public void Dragged_onto_the_scaled_screen_above_the_scale_does_not_bounce_back()
    {
        // A 1080p a 150 % acima da 2K: o corpo a 100 % com 250 px acima da divisa e 158 abaixo. Crescendo a partir do canto,
        // a janela de 684 px fica com 301 acima e 383 abaixo, e o Windows a poria de volta a 100 %.
        var body = new PixelRect(400, -250, 818, 408);
        var window = WindowOf(body.X, body.Y, body.Width, body.Height, 1.0);
        PlacementMath.MonitorOfBody(body, ScaledAbove).Should().Be(Above150);
        PlacementMath.MonitorOfWindow(WindowOf(body.X, body.Y, 1227, 612, 1.5), ScaledAbove).Should().Be(Qhd);

        var (newBody, newWindow) = PlacementMath.AfterScaleChange(body, Pixels(window), 440, -210, 1.5, Above150, ScaledAbove);

        newBody.Should().Be(new PixelRect(380, -660, 1227, 612));
        PlacementMath.MonitorOfWindow(Screen(newWindow), ScaledAbove).Should().Be(Above150);
    }

    [Fact]
    public void Dropped_in_the_middle_of_a_screen_the_point_under_the_mouse_stays_under_it()
    {
        // O -Cross do edit-mode.ps1: o Standings pego 60×60 px para dentro (40×40 lógicos a 150 %) e solto no meio da área
        // útil da 2K. A 100 %, o mesmo ponto do corpo (40×40) continua sob o mouse.
        var body = new PixelRect(1220, 636, 1227, 612);
        var window = WindowOf(body.X, body.Y, body.Width, body.Height, 1.5);

        var (newBody, _) = PlacementMath.AfterScaleChange(body, Pixels(window), 1280, 696, 1 / 1.5, Qhd, ScaledLeft);

        newBody.Should().Be(new PixelRect(1240, 656, 818, 408));
    }

    [Fact]
    public void Narrow_overlay_with_a_wide_label_goes_into_the_screen_until_the_window_is_there()
    {
        // O Delta (286×91 a 100 %) com a etiqueta do modo edição de 620 lógicos, mais larga que ele: a janela tem 648 de
        // largura e passa da direita do corpo. Encostado na divisa, por dentro da 1080p a 150 %, o corpo é dela, mas a
        // janela teria 450 px nela e 522 na 2K: o Windows a poria a 100 %. O corpo anda para o meio da área útil, só na
        // horizontal (na vertical a janela já está dentro da tela), até a maior parte da janela ficar na 1080p (um passo
        // de 8: 93 px).
        var body = new PixelRect(-200, 500, 286, 91);
        var window = new PixelRect(-214, 466, 648, 139);

        var (newBody, newWindow) = PlacementMath.AfterScaleChange(body, window, -160, 540, 1.5, Left150, ScaledLeft);

        PlacementMath.MonitorOfWindow(new ScreenRect(-450, 429, 972, 208), ScaledLeft).Should().Be(Qhd,
            "só dentro da área útil, a janela ficaria na 2K");
        newBody.Should().Be(new PixelRect(-522, 480, 429, 136));
        newWindow.Should().Be(new PixelRect(-543, 429, 972, 208));
        PlacementMath.MonitorOfWindow(Screen(newWindow), ScaledLeft).Should().Be(Left150);
        PlacementMath.MonitorOfBody(newBody, ScaledLeft).Should().Be(Left150);
    }

    [Fact]
    public void Body_larger_than_the_work_area_is_centered_on_it()
    {
        // Um corpo de 1500 px a 100 % vira 2250 a 150 %, mais largo que a área útil de 1920 da 1080p: sobra 165 de cada
        // lado (antes da 2ª rodada, encostava na esquerda e sobrava 330 só à direita).
        var body = new PixelRect(-1700, 500, 1500, 300);
        var window = WindowOf(body.X, body.Y, body.Width, body.Height, 1.0);

        var (newBody, _) = PlacementMath.AfterScaleChange(body, Pixels(window), -1000, 600, 1.5, Left150, ScaledLeft);

        newBody.X.Should().Be(-1920 - 165);
        newBody.Width.Should().Be(2250);
    }

    // --- A decisão de aplicar a escala ao soltar (2ª rodada da revisão da L.40, B1) ---
    // A 1080p a 150 % à direita da 2K, como de costume: o Delta (286×91 a 100 %, etiqueta de 620 lógicos) encaixado na borda
    // direita da 2K tem o corpo inteiro na 2K e a maior parte da janela na 1080p.

    private static readonly MonitorInfo Right150 = Full with { DpiScale = 1.5 };
    private static readonly MonitorInfo[] ScaledRight = [Ultrawide, Right150, Qhd];

    [Fact]
    public void Narrow_overlay_on_the_edge_of_the_main_screen_has_the_window_on_the_scaled_one()
    {
        var body = new PixelRect(2560 - 286, 500, 286, 91);
        var window = new ScreenRect(2560 - 286 - 14, 466, 648, 139);

        PlacementMath.MonitorOfBody(body, ScaledRight).Should().Be(Qhd);
        PlacementMath.MonitorOfWindow(window, ScaledRight).Should().Be(Right150, "300 px da janela na 2K e 348 na 1080p");
    }

    [Fact]
    public void Click_on_an_overlay_where_windows_and_wpf_agree_does_not_list_the_screens()
    {
        var asked = 0;
        PlacementMath.ScaleAfterDrag(false, 96, 1.0, () => { asked++; return 1.5; }).Should().BeNull();
        asked.Should().Be(0);
    }

    [Fact]
    public void Delta_left_on_the_edge_keeps_its_scale_while_its_body_is_on_the_main_screen()
    {
        // Encaixado na borda: o Windows trocou para 150 % no meio do arrasto, mas o corpo ficou na 2K. Nada muda, e o clique
        // seguinte (sem arrasto, o Windows ainda a 150 %) também não muda nada.
        PlacementMath.ScaleAfterDrag(true, 144, 1.0, () => 1.0).Should().BeNull();
        PlacementMath.ScaleAfterDrag(false, 144, 1.0, () => 1.0).Should().BeNull();
    }

    [Fact]
    public void Delta_then_dragged_into_the_scaled_screen_takes_its_scale()
    {
        // O B1: levado da borda para dentro da 1080p, o Windows não manda aviso (ele já via a janela a 150 %), e o arrasto
        // não marca troca pendente. A discordância entre o Windows (144) e o WPF (100 %) faz o soltar aplicar a 150 %.
        PlacementMath.ScaleAfterDrag(false, 144, 1.0, () => 1.5).Should().Be(1.5);
    }

    [Fact]
    public void Drag_across_the_border_takes_the_scale_of_the_screen_with_most_of_the_body()
    {
        PlacementMath.ScaleAfterDrag(true, 144, 1.0, () => 1.5).Should().Be(1.5);
        PlacementMath.ScaleAfterDrag(true, 96, 1.5, () => 1.0).Should().Be(1.0);
        // Atravessou e voltou: a escala continua a de onde saiu.
        PlacementMath.ScaleAfterDrag(true, 96, 1.0, () => 1.0).Should().BeNull();
        // Fora de todas as telas, nada.
        PlacementMath.ScaleAfterDrag(true, 144, 1.0, () => null).Should().BeNull();
    }

    [Fact]
    public void Window_outside_every_screen_has_no_screen() =>
        PlacementMath.MonitorOfWindow(new ScreenRect(-32000, -32000, 160, 28), Three).Should().BeNull();

    // --- A tela que vale agora ---

    [Fact]
    public void On_the_game_screen_follows_the_game() =>
        PlacementMath.TargetMonitor(OnGame, Three, new ScreenRect(-343, 1440, 5120, 1440)).Should().Be(Ultrawide);

    [Fact]
    public void Game_closed_means_the_main_screen() =>
        PlacementMath.TargetMonitor(OnGame, Three, null).Should().Be(Qhd);

    [Fact]
    public void Chosen_screen_wins_over_the_game_and_survives_a_renumbering()
    {
        // Escolhida como DISPLAY7; o Windows renumerou para DISPLAY3, o retângulo é o mesmo.
        var choice = new OverlayScreenSettings
        {
            Mode = OverlayScreenMode.Monitor,
            Monitor = new MonitorRef(@"\\.\DISPLAY7", 2560, 360, 1920, 1080),
        };
        PlacementMath.TargetMonitor(choice, Three, new ScreenRect(-343, 1440, 5120, 1440)).Should().Be(Full);
    }

    [Fact]
    public void Chosen_screen_that_moved_is_found_by_its_id()
    {
        var choice = new OverlayScreenSettings
        {
            Mode = OverlayScreenMode.Monitor,
            Monitor = PlacementMath.RefOf(Ultrawide with { Device = @"\\.\DISPLAY9", Bounds = new(0, 1440, 5120, 1440) }),
        };
        PlacementMath.TargetMonitor(choice, Three, null).Should().Be(Ultrawide);
    }

    [Fact]
    public void Unplugged_chosen_screen_falls_back_to_the_main_one()
    {
        var choice = new OverlayScreenSettings
        {
            Mode = OverlayScreenMode.Monitor,
            Monitor = new MonitorRef(@"\\.\DISPLAY4", 4480, 0, 3840, 2160),
        };
        PlacementMath.TargetMonitor(choice, Three, null).Should().Be(Qhd);
        PlacementMath.FindMonitor(choice.Monitor!, Three).Should().BeNull("desconectada: só aí vale a principal");
    }

    [Fact]
    public void Same_screen_at_another_resolution_is_still_the_chosen_one()
    {
        // O ultrawide escolhido a 5120×1440 passou para 3840×1080: o identificador continua achando ele.
        var lower = Ultrawide with { Bounds = new(-343, 1440, 3840, 1080), WorkArea = new(-343, 1440, 3840, 1032) };
        MonitorInfo[] now = [lower, Full, Qhd];
        var byId = new OverlayScreenSettings { Mode = OverlayScreenMode.Monitor, Monitor = PlacementMath.RefOf(Ultrawide) };
        PlacementMath.FindMonitor(byId.Monitor!, now).Should().Be(lower);
        PlacementMath.TargetMonitor(byId, now, null).Should().Be(lower);

        // Sem identificador, o nome do dispositivo acha a 1080p que virou 1600×900.
        var smaller = Full with { Bounds = new(2560, 360, 1600, 900) };
        var byName = new OverlayScreenSettings { Mode = OverlayScreenMode.Monitor, Monitor = PlacementMath.RefOf(Full) };
        PlacementMath.FindMonitor(byName.Monitor!, [Ultrawide, smaller, Qhd]).Should().Be(smaller);
    }

    // --- A pergunta ao abrir o jogo ---

    [Theory]
    [InlineData(OverlayScreenMode.Game, false, "ultrawide", "qhd", true)]
    [InlineData(OverlayScreenMode.Game, false, "ultrawide", "ultrawide", false)]
    [InlineData(OverlayScreenMode.Game, true, "ultrawide", "qhd", false)]
    [InlineData(OverlayScreenMode.Monitor, false, "ultrawide", "qhd", false)]
    [InlineData(OverlayScreenMode.Game, false, "ultrawide", null, false)]
    [InlineData(OverlayScreenMode.Game, false, null, "qhd", false)]
    public void Asks_once_only_when_the_game_is_on_another_screen(OverlayScreenMode mode, bool done, string? game,
        string? overlays, bool asks)
    {
        static MonitorInfo? Screen(string? name) => name switch { "ultrawide" => Ultrawide, "qhd" => Qhd, _ => null };
        var choice = new OverlayScreenSettings { Mode = mode, GamePromptDone = done };
        PlacementMath.ShouldAskToMove(choice, Screen(game), Screen(overlays)).Should().Be(asks);
    }

    // --- "Trazer todos para esta tela": a mesma distância da borda (docs/05 §5.23) ---

    [Fact]
    public void Standings_keeps_its_distance_from_the_top_left_corner()
    {
        // O Standings das posições padrão de 1080p, 858×438 em (32, 64) da área útil: mais perto da esquerda (32) que do
        // centro (|32 + 429 − 960| = 499) e do alto (64) que do centro (|64 + 219 − 516| = 233).
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 32, 360 + 64, 858, 438), Full, Ultrawide)
            .Should().Be((-343 + 32, 1440 + 64));
    }

    [Fact]
    public void Relative_on_the_right_stays_32_px_from_the_right()
    {
        // O Relative de 1080p, 443×314 em (1445, 64): 32 da direita (1920 − 1445 − 443). No ultrawide, 5120 − 32 − 443 =
        // 4645 e 64 do alto. Com a fração da área livre (a regra até a proposta de 16/11) o vão virava 101.
        var (x, y) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 1445, 360 + 64, 443, 314), Full, Ultrawide);
        (x, y).Should().Be((-343 + 4645, 1440 + 64));
        (Ultrawide.WorkArea.Right - (x + 443)).Should().Be(32);
    }

    [Fact]
    public void Centered_overlay_stays_centered()
    {
        // O Delta no centro da 1080p (817 = (1920 − 286) ÷ 2): no centro do ultrawide, 2417 da borda. Na altura ele está
        // a 96 do alto e a 374,5 do centro: fica a 96.
        var (x, y) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 817, 360 + 96, 286, 91), Full, Ultrawide);
        x.Should().Be(-343 + 2417);
        (x + 286 / 2).Should().Be(Ultrawide.WorkArea.X + Ultrawide.WorkArea.Width / 2);
        y.Should().Be(1440 + 96);
    }

    [Fact]
    public void Overlay_in_the_middle_keeps_its_relative_center()
    {
        // O Radar de 1080p, 160×160 em (906, 436): centro em (986, 516), a 26 e a 0 do centro da área útil, mais perto
        // dele que das bordas. No ultrawide: 986 ÷ 1920 × 5120 − 80 = 2549,3 e 516 ÷ 1032 × 1392 − 80 = 616.
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 906, 360 + 436, 160, 160), Full, Ultrawide)
            .Should().Be((-343 + 2549, 1440 + 616));
    }

    [Fact]
    public void Wide_overlay_near_the_edge_stays_at_the_edge()
    {
        // 1300 de largura a 32 da esquerda da 1080p: o centro (682) cai no terço do meio, mas o overlay está a 32 da
        // borda e a 278 do centro. Fica a 32, não vai para o meio do ultrawide.
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 32, 360 + 64, 1300, 300), Full, Ultrawide).X.Should().Be(-343 + 32);
    }

    [Fact]
    public void Neighbors_on_the_same_edge_keep_their_gap()
    {
        // O Mapa e o Combustível de 1080p, lado a lado com 16 de vão: o Mapa (307 em 1271) está a 342 da direita e a 464,5
        // do centro; o Combustível (294 em 1594), a 32 da direita. Os dois presos à direita mantêm os 16 de vão.
        var (mapX, _) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 1271, 360 + 756, 307, 212), Full, Ultrawide);
        var (fuelX, _) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 1594, 360 + 394, 294, 421), Full, Ultrawide);
        mapX.Should().Be(-343 + 4471, "5120 − 342 − 307");
        fuelX.Should().Be(-343 + 4794, "5120 − 32 − 294");
        (fuelX - (mapX + 307)).Should().Be(16);
    }

    [Fact]
    public void Overlay_sticking_out_of_the_work_area_stays_at_the_edge()
    {
        // O rodapé por cima da barra de tarefas da 1080p: 286×259 em (32, 800) passa 27 px da área útil (800 + 259 − 1032).
        // O vão de baixo conta como 0 (é o menor), e no ultrawide ele fica encostado embaixo: 1392 − 259 = 1133.
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 32, 360 + 800, 286, 259), Full, Ultrawide)
            .Should().Be((-343 + 32, 1440 + 1133));
    }

    [Fact]
    public void Portrait_screen_keeps_32_px_on_the_right_and_may_overlap()
    {
        // Da 1080p para uma tela em pé, 1080×1920 (área 1080×1872): o Relative continua a 32 da direita, em
        // x = 1080 − 32 − 443 = 605, e o Standings a 32 da esquerda, de 32 a 890. Os dois a 64 do alto se cobrem, como
        // já acontecia com a regra antiga (7 e 623): numa tela mais estreita, os presos a bordas opostas se aproximam.
        var portrait = new MonitorInfo(@"\\.\DISPLAY4", new(0, 0, 1080, 1920), new(0, 0, 1080, 1872), 1.0, false);
        var (rx, ry) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 1445, 360 + 64, 443, 314), Full, portrait);
        var (sx, sy) = PlacementMath.MoveToMonitor(new PixelRect(2560 + 32, 360 + 64, 858, 438), Full, portrait);
        (rx, ry).Should().Be((605, 64));
        (sx, sy).Should().Be((32, 64));
        var cross = sx < rx + 443 && rx < sx + 858 && sy < ry + 314 && ry < sy + 438;
        cross.Should().BeTrue("o Standings vai até 890 e o Relative começa em 605");
    }

    [Fact]
    public void Tie_goes_to_the_edge()
    {
        // 600 de largura a 330 da esquerda da 1080p: 330 da borda e |330 + 300 − 960| = 330 do centro. Empate: a borda.
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 330, 360 + 64, 600, 100), Full, Ultrawide).X.Should().Be(-343 + 330);
    }

    [Fact]
    public void Distance_from_the_edge_follows_the_windows_scale()
    {
        // O Relative da 1080p a 100 % para a 2K a 125 %: 443 de largura vira 554 (553,75) e o vão de 32 vira 40: x = 2560 − 40 − 554 = 1966 e y = 64 × 1,25 = 80.
        var qhd125 = Qhd with { WorkArea = new(0, 0, 2560, 1380), DpiScale = 1.25 };
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 1445, 360 + 64, 443, 314), Full, qhd125).Should().Be((1966, 80));
    }

    [Fact]
    public void Overlay_touching_the_edge_keeps_touching_it()
    {
        PlacementMath.MoveToMonitor(new PixelRect(2560, 360, 858, 438), Full, Ultrawide).Should().Be((-343, 1440));
        PlacementMath.MoveToMonitor(new PixelRect(2560 + 1920 - 307, 360 + 1032 - 212, 307, 212), Full, Ultrawide)
            .Should().Be((-343 + 5120 - 307, 1440 + 1392 - 212), "o canto de baixo à direita continua o canto");
    }

    [Theory]
    // L.34, o teste na tela: da 2K a 100 % para a 1080p da direita a 125 % (barra de 60 pixels, área 1920×1020) e a 150 %
    // (barra de 72, área 1920×1008). O vão vezes a escala: 32 vira 40 e 48, 64 vira 80 e 96. O Relative, 443 de
    // largura na 2K em x = 2560 − 32 − 443 = 2085: 554 a 125 % (553,75), em 4480 − 40 − 554 = 3886; 664 a 150 % (664,5,
    // para o par), em 4480 − 48 − 664 = 3768. O Standings, a 32 da esquerda: 2560 + 40 e 2560 + 48.
    [InlineData(1.25, 1020, 3886, 440, 2600, 440)]
    [InlineData(1.5, 1008, 3768, 456, 2608, 456)]
    public void From_the_2K_to_the_scaled_1080p_the_gap_follows_the_scale(double dpi, int workHeight, int relativeX, int relativeY,
        int standingsX, int standingsY)
    {
        var scaled = Full with { WorkArea = new(2560, 360, 1920, workHeight), DpiScale = dpi };
        PlacementMath.MoveToMonitor(new PixelRect(2085, 64, 443, 314), Qhd, scaled).Should().Be((relativeX, relativeY));
        PlacementMath.MoveToMonitor(new PixelRect(32, 64, 858, 438), Qhd, scaled).Should().Be((standingsX, standingsY));
    }

    [Fact]
    public void Edge_gap_uses_the_size_the_overlay_has_on_the_new_screen()
    {
        // L.34, 1ª rodada do teste na tela a 125 % (2026-11-27): o Relative, 439×284 na 2K a 100 %, a 73 da direita (x =
        // 2560 − 73 − 439 = 2048) e a 70 do alto. Na 1080p a 125 % (área 1920×1020) o vão vira 91 (91,25); a conta dava 549
        // de largura (548,75), mas lá o conteúdo mediu 442 lógicos, 553 pixels, e posto em 4480 − 91 − 549 = 3840 ele
        // ficava a 87 da borda (o roteiro viu 88). Com o tamanho real, 4480 − 91 − 553 = 3836: o vão fica 91.
        var full125 = Full with { WorkArea = new(2560, 360, 1920, 1020), DpiScale = 1.25 };
        var relative = new PixelRect(2048, 70, 439, 284);

        PlacementMath.MoveToMonitor(relative, Qhd, full125).Should().Be((3840, 448));
        var (x, y) = PlacementMath.MoveToMonitor(relative, Qhd, full125, (553, 355));
        (x, y).Should().Be((3836, 448));
        (4480 - (x + 553)).Should().Be(91, "73 × 1,25, como o docs/05 §5.23");

        // Preso à esquerda, o tamanho real não muda o canto (o Standings: 51 → 64 e 70 → 88).
        PlacementMath.MoveToMonitor(new PixelRect(51, 70, 778, 270), Qhd, full125, (979, 333)).Should().Be((2560 + 64, 360 + 88));
    }

    [Fact]
    public void Size_follows_the_windows_scale_of_the_new_screen()
    {
        // 2K a 125 % (área útil 2560×1380) para a 1080p a 100 %: 500×300 vira 400×240. A 32 da direita e a 40 do alto,
        // que viram 25,6 → 26 e 32: x = 1920 − 26 − 400 = 1494.
        var qhd125 = Qhd with { WorkArea = new(0, 0, 2560, 1380), DpiScale = 1.25 };
        PlacementMath.MoveToMonitor(new PixelRect(2028, 40, 500, 300), qhd125, Full).Should().Be((2560 + 1494, 360 + 32));
    }

    [Fact]
    public void Overlay_bigger_than_the_new_screen_starts_at_its_corner() =>
        PlacementMath.MoveToMonitor(new PixelRect(-243, 1490, 2000, 1200), Ultrawide, Full).Should().Be((2560, 360));

    [Fact]
    public void Complete_pack_from_1080p_does_not_cross_on_the_ultrawide()
    {
        // As posições padrão do Completo em 1080p (docs/05 §5.23, sem sobreposição) levadas para o ultrawide. Os presos à
        // mesma borda mantêm os vãos entre si, e os do meio se afastam deles. Numa tela menor ou mais estreita, os presos
        // a bordas opostas se aproximam entre si, os do meio se aproximam deles, e podem se cobrir (aí a pessoa arruma no
        // modo edição; teste Portrait_screen_keeps_32_px_on_the_right_and_may_overlap).
        PixelRect[] onFull =
        [
            new(32, 64, 858, 438), new(1445, 64, 443, 314), new(1594, 394, 294, 421), new(32, 709, 286, 259),
            new(1271, 756, 307, 212), new(906, 96, 286, 91), new(906, 203, 333, 171), new(782, 836, 355, 132),
            new(906, 436, 160, 160),
        ];
        var moved = onFull.Select(r =>
        {
            var body = r with { X = r.X + 2560, Y = r.Y + 360 };
            var (x, y) = PlacementMath.MoveToMonitor(body, Full, Ultrawide);
            return new PixelRect(x, y, r.Width, r.Height);
        }).ToList();

        // Standings, Relative, Combustível, Session, Mapa, Delta, Setores, Inputs e Radar (docs/05 §5.23).
        (int X, int Y)[] expected =
        [
            (32, 64), (4645, 64), (4794, 605), (32, 1069), (4471, 1116), (2654, 96), (2694, 203), (2381, 1196), (2549, 616),
        ];
        moved.Select(r => (r.X + 343, r.Y - 1440)).Should().Equal(expected);

        for (var i = 0; i < moved.Count; i++)
        {
            for (var j = i + 1; j < moved.Count; j++)
            {
                var (a, b) = (moved[i], moved[j]);
                var cross = a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
                cross.Should().BeFalse($"{a} e {b} não se cruzavam em 1080p");
            }
        }
    }

    // --- A lista e a miniatura ---

    [Fact]
    public void Screens_are_numbered_main_first_then_left_to_right()
    {
        var ordered = ScreenList.Ordered(Three);
        ordered.Should().Equal(Qhd, Ultrawide, Full);
        ScreenList.NumberOf(Ultrawide, ordered).Should().Be(2);
        ScreenList.NumberOf(Full with { Device = @"\\.\DISPLAY8" }, ordered).Should().Be(0, "uma tela que não está na lista");
    }

    [Fact]
    public void Thumbnail_keeps_the_layout_inside_the_box()
    {
        // A disposição tem 5120×2880 (de −343 a 4777 e de 0 a 2880); numa caixa de 240×110 a escala é 110 ÷ 2880, e a
        // sobra de largura fica dividida dos dois lados (22,2).
        var thumbs = ScreenList.Thumbnails(ScreenList.Ordered(Three), 240, 110);
        var s = 110 / 2880.0;
        thumbs[0].X.Should().BeApproximately(22.222 + 343 * s, 0.01);
        thumbs[0].Y.Should().BeApproximately(0, 0.01);
        thumbs[0].Width.Should().BeApproximately(2560 * s, 0.01);
        thumbs[1].X.Should().BeApproximately(22.222, 0.01);
        thumbs[1].Y.Should().BeApproximately(55, 0.01);
        thumbs[1].Width.Should().BeApproximately(195.556, 0.01);
        thumbs[2].X.Should().BeApproximately(133.101, 0.01);
        thumbs[2].Y.Should().BeApproximately(13.75, 0.01);
        thumbs.Max(t => t.X + t.Width).Should().BeLessThanOrEqualTo(240.001);
        thumbs.Max(t => t.Y + t.Height).Should().BeLessThanOrEqualTo(110.001);
    }
}
