using PitWall.Overlays.Hosting;
using PitWall.Overlays.Native;
using PitWall.Settings;
using Xunit.Abstractions;

namespace PitWall.Overlays.Tests;

public class PlacementMathTests(ITestOutputHelper output)
{
    // Principal 1920×1080 a 100% com barra de tarefas embaixo; segundo 2560×1440 a 150% à direita.
    private static readonly MonitorInfo Main = new(@"\\.\DISPLAY1", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1.0, true);
    private static readonly MonitorInfo Second = new(@"\\.\DISPLAY2", new(1920, 0, 2560, 1440), new(1920, 0, 2560, 1440), 1.5, false);
    private static readonly MonitorInfo[] Both = [Main, Second];

    [Fact]
    public void Round_trip_on_the_same_monitor()
    {
        var p = PlacementMath.FromPixels(2560, 144, Second);
        p.MonitorDevice.Should().Be(@"\\.\DISPLAY2");
        p.RelX.Should().BeApproximately(0.25, 1e-9);
        p.RelY.Should().BeApproximately(0.1, 1e-9);

        PlacementMath.ToPixels(p, PlacementMath.ResolveMonitor(p, Both), 400, 300).Should().Be((2560, 144));
    }

    [Fact]
    public void Missing_monitor_goes_to_the_primary_at_the_same_relative_position()
    {
        var p = PlacementMath.FromPixels(2560, 144, Second);
        var monitor = PlacementMath.ResolveMonitor(p, [Main]);
        monitor.Should().Be(Main);
        PlacementMath.ToPixels(p, monitor, 400, 300).Should().Be((480, 104));
    }

    [Fact]
    public void Renamed_monitor_is_found_by_its_rectangle()
    {
        var p = PlacementMath.FromPixels(2560, 144, Second) with { MonitorDevice = @"\\.\DISPLAY9" };
        PlacementMath.ResolveMonitor(p, Both).Should().Be(Second);
    }

    [Fact]
    public void Renumbered_monitors_keep_the_overlay_on_the_same_screen()
    {
        // Visto em 2026-10-10: o ultrawide salvo como DISPLAY1 voltou como DISPLAY2, e o DISPLAY1 passou a ser o
        // monitor de 1080p acima dele. Pelo nome, os overlays iriam para o monitor pequeno.
        var ultrawideBefore = new MonitorInfo(@"\\.\DISPLAY1", new(0, 0, 5120, 1440), new(0, 0, 5120, 1400), 1.0, true);
        var p = PlacementMath.FromPixels(1024, 288, ultrawideBefore);
        var ultrawideNow = ultrawideBefore with { Device = @"\\.\DISPLAY2" };
        var smallNow = new MonitorInfo(@"\\.\DISPLAY1", new(3187, -1080, 1920, 1080), new(3187, -1080, 1920, 1040), 1.0, false);

        PlacementMath.ResolveMonitor(p, [ultrawideNow, smallNow]).Should().Be(ultrawideNow);
    }

    [Fact]
    public void Renumbered_and_moved_monitor_is_found_by_its_id()
    {
        // 2026-10-15: o ultrawide mudou de nome (DISPLAY1 → DISPLAY2) e de posição ao mesmo tempo, e um terceiro
        // monitor entrou. Só o identificador (caminho do dispositivo) continua o mesmo.
        var ultrawideBefore = new MonitorInfo(@"\\.\DISPLAY1", new(0, 0, 5120, 1440), new(0, 0, 5120, 1392), 1.0, true, Id: @"\\?\DISPLAY#LGUW#5&1&0&UID4352");
        var p = PlacementMath.FromPixels(1024, 288, ultrawideBefore);
        p.MonitorId.Should().Be(ultrawideBefore.Id);
        var small = new MonitorInfo(@"\\.\DISPLAY1", new(3187, -1080, 1920, 1080), new(3187, -1080, 1920, 1032), 1.0, false, Id: @"\\?\DISPLAY#DELL#1");
        var main = new MonitorInfo(@"\\.\DISPLAY3", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true, Id: @"\\?\DISPLAY#AOC#2");
        var ultrawideNow = new MonitorInfo(@"\\.\DISPLAY2", new(-344, 1442, 5120, 1440), new(-344, 1442, 5120, 1392), 1.0, false, Id: ultrawideBefore.Id);

        PlacementMath.ResolveMonitor(p, [small, main, ultrawideNow]).Should().Be(ultrawideNow);
    }

    [Fact]
    public void Without_ids_a_unique_size_beats_a_reused_name()
    {
        // Perfil de antes dos identificadores, com o ultrawide renumerado e movido: pelo nome iria para o pequeno.
        var p = new OverlayPlacement(@"\\.\DISPLAY1", 0, 0, 5120, 1440, 0.2, 0.02);
        var small = new MonitorInfo(@"\\.\DISPLAY1", new(3187, -1080, 1920, 1080), new(3187, -1080, 1920, 1032), 1.0, false);
        var ultrawide = new MonitorInfo(@"\\.\DISPLAY2", new(-344, 1442, 5120, 1440), new(-344, 1442, 5120, 1392), 1.0, true);

        PlacementMath.ResolveMonitor(p, [small, ultrawide]).Should().Be(ultrawide);

        // Dois monitores do mesmo tamanho: o tamanho não decide, e vale o nome.
        var twin = ultrawide with { Device = @"\\.\DISPLAY3", Bounds = new(5000, 0, 5120, 1440), WorkArea = new(5000, 0, 5120, 1392), IsPrimary = false };
        PlacementMath.ResolveMonitor(p, [small, ultrawide, twin]).Should().Be(small);
    }

    [Fact]
    public void Same_monitor_with_a_new_resolution_is_found_by_its_name()
    {
        var p = PlacementMath.FromPixels(2560, 144, Second);
        var resized = Second with { Bounds = new(1920, 0, 3840, 2160), WorkArea = new(1920, 0, 3840, 2160) };
        PlacementMath.ResolveMonitor(p, [Main, resized]).Should().Be(resized);
    }

    [Fact]
    public void Stays_inside_the_work_area()
    {
        var p = new OverlayPlacement(Main.Device, 0, 0, 1920, 1080, 0.95, 0.99);
        PlacementMath.ToPixels(p, Main, 400, 300).Should().Be((1520, 740), "não pode passar da barra de tarefas");
    }

    [Fact]
    public void Saved_position_counts_the_size_on_the_scale_of_the_saved_screen()
    {
        // L.34: o Relative salvo a 32 da direita da 1080p do Guilherme a 100 % (x = 1445, y = 64, área 1920×1032), e a
        // tela passou para 150 % (área 1920×1008, barra de 72 pixels). Ao abrir, a janela ainda está na escala de onde
        // nasceu (100 %): 443×314. Lá ela fica com 664×471 (664,5 vai para o par), e a conta tem de usar esse tamanho:
        // x = 4480 − 664 = 3816.
        var full = new MonitorInfo(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080), new(2560, 360, 1920, 1032), 1.0, false);
        var saved = PlacementMath.FromPixels(2560 + 1445, 360 + 64, full);
        var full150 = full with { WorkArea = new(2560, 360, 1920, 1008), DpiScale = 1.5 };

        PlacementMath.SavedPosition(saved, [full150], 443, 314, windowDpiScale: 1.0).Should().Be((3816, 423));
        // Com o tamanho de 100 % na conta (como antes), o corpo de 664 começava em 4005 e passava 189 pixels da tela.
        PlacementMath.SavedPosition(saved, [full150], 443, 314).Should().Be((4005, 423));
        // Na escala da própria tela, nada muda: o mesmo lugar de sempre.
        PlacementMath.SavedPosition(saved, [full], 443, 314, windowDpiScale: 1.0).Should().Be((2560 + 1445, 360 + 64));
    }

    [Theory]
    [InlineData(443, 314, 1.0, 1.5, 664, 471)]   // o Relative da 2K a 100 % para a 1080p a 150 % (664,5, para o par)
    [InlineData(664, 471, 1.5, 1.0, 443, 314)]   // e de volta
    [InlineData(443, 314, 1.0, 1.25, 554, 392)]  // a 125 %: 553,75 → 554 e 392,5 → 392 (o Math.Round vai para o par)
    [InlineData(443, 314, 1.25, 1.25, 443, 314)]
    [InlineData(443, 314, 0.0, 1.5, 443, 314)]   // escala desconhecida: fica como está
    [InlineData(443, 314, 1.0, double.NaN, 443, 314)]
    public void Size_follows_the_windows_scale(int width, int height, double from, double to, int expectedWidth, int expectedHeight) =>
        PlacementMath.InScale(width, height, from, to).Should().Be((expectedWidth, expectedHeight));

    [Theory]
    [InlineData(0, 0, 1.0, 0)]
    [InlineData(47, 0, 1.0, 32)]
    [InlineData(49, 0, 1.0, 64)]
    [InlineData(1990, 1920, 1.5, 1968)]
    [InlineData(2000, 1920, 1.5, 2016)]
    public void Snaps_to_32_logical_pixels(int value, int origin, double scale, int expected) =>
        PlacementMath.Snap(value, origin, scale).Should().Be(expected);

    [Fact]
    public void Default_positions_are_inside_the_primary_monitor()
    {
        foreach (var id in OverlayIds.WithParts)
        {
            var (x, y) = PlacementMath.DefaultPosition(id, Main, 416, 420);
            x.Should().BeInRange(0, 1920 - 416, id);
            y.Should().BeInRange(0, 1040 - 420, id);
        }
        PlacementMath.DefaultPosition(OverlayIds.Standings, Main, 416, 420).Should().Be((32, 64));
    }

    /// <summary>
    /// Os tamanhos de referência, medidos na tela (tools/qa/edit-mode.ps1 -OnlyGrid, a cena de exemplo do modo edição com
    /// as opções padrão), em pixels lógicos a 100 %: Inputs, Delta e Setores em 2026-11-16, depois da L.17; o Radar, o
    /// círculo da L.16; os outros, os de 2026-11-15 (maiores que os de 2026-11-16, <see cref="MeasuredAfterL17"/>). As
    /// partes do Inputs separado são os fantasmas.
    /// </summary>
    private static readonly Dictionary<string, (double W, double H)> Measured = new()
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

    [Fact]
    public void Reference_sizes_are_the_measured_ones()
    {
        foreach (var (id, size) in Measured)
            PlacementMath.ReferenceSize(id).Should().Be(size, id);
        // A 115 % a medição deu estes vezes 1,15 (987×504, 509×361, 338×484…), com 1 px de diferença no arredondamento; o
        // Setores, 383×197 em 2026-11-16.
        PlacementMath.ReferencePixels(OverlayIds.Standings, 1.15, 1.0).Should().Be((987, 504));
        PlacementMath.ReferencePixels(OverlayIds.Relative, 1.15, 1.0).Should().Be((509, 361));
        PlacementMath.ReferencePixels(OverlayIds.Fuel, 1.15, 1.0).Should().Be((338, 484));
        PlacementMath.ReferencePixels(OverlayIds.Sectors, 1.15, 1.0).Should().Be((383, 197));
        PlacementMath.ReferenceSize("desconhecido").Should().Be((0.0, 0.0));
    }

    /// <summary>
    /// Os 9 com os padrões de fábrica medidos em 2026-11-16, depois da L.17 (edit-mode.ps1 -OnlyGrid na 2K a 100 %, sem
    /// -Pack), em pixels lógicos a 100 %.
    /// </summary>
    private static readonly Dictionary<string, (double W, double H)> MeasuredAfterL17 = new()
    {
        [OverlayIds.Standings] = (809, 405),
        [OverlayIds.Relative] = (439, 284),
        [OverlayIds.Inputs] = (355, 132),
        [OverlayIds.Fuel] = (294, 326),
        [OverlayIds.Session] = (286, 159),
        [OverlayIds.Delta] = (286, 91),
        [OverlayIds.Radar] = (160, 160),
        [OverlayIds.Map] = (307, 212),
        [OverlayIds.Sectors] = (333, 171),
    };

    [Fact]
    public void No_overlay_measured_bigger_than_its_reference()
    {
        // A conta usa o maior entre a referência e o real, e a referência reserva o lugar de quem ainda não apareceu: um
        // overlay medido maior que ela nasceria em cima do vizinho. Os que ficaram menores (Standings, Relative,
        // Combustível e Sessão) mantêm a referência de 2026-11-15, que cobre o que cresce na corrida.
        foreach (var (id, (w, h)) in MeasuredAfterL17)
        {
            var (refW, refH) = PlacementMath.ReferenceSize(id);
            w.Should().BeLessThanOrEqualTo(refW, id);
            h.Should().BeLessThanOrEqualTo(refH, id);
        }
    }

    [Fact]
    public void Ghosts_fit_in_the_reference_sizes()
    {
        // O fantasma (overlay desligado no modo edição) não conta como tamanho real: os vizinhos reservam o lugar dele
        // pela referência. Um fantasma maior que ela cobriria o vizinho.
        foreach (var id in OverlayIds.WithParts)
        {
            var (ghostWidth, ghostHeight) = PlacementMath.GhostSize(id);
            var (width, height) = PlacementMath.ReferenceSize(id);
            ghostWidth.Should().BeGreaterThan(0, id);
            ghostHeight.Should().BeGreaterThan(0, id);
            ghostWidth.Should().BeLessThanOrEqualTo(width, id);
            ghostHeight.Should().BeLessThanOrEqualTo(height, id);
        }
    }

    [Theory]
    [InlineData(1920, 1080, 1.0)]
    [InlineData(5120, 1440, 1.15)]
    public void Ghosts_do_not_overlap_the_neighbors(int width, int height, double scale)
    {
        // Revisão da L.14: com o Delta desligado (Mínimo, Essencial), o fantasma dele tinha 150 de altura e reservava 150,
        // mas o Setores via a referência (90) e nascia 44 px dentro dele em 1080p a 100 % (53 no ultrawide a 115 %).
        var monitor = Screen(width, height, 1.0);
        (int, int) Reference(string id) => Px(Measured[id].W, Measured[id].H, scale, 1.0);
        (int W, int H) Ghost(string id) => Px(PlacementMath.GhostSize(id).Width, PlacementMath.GhostSize(id).Height, scale, 1.0);

        var deltaGhost = Ghost(OverlayIds.Delta);
        var delta = PlacementMath.DefaultPosition(OverlayIds.Delta, monitor, deltaGhost.W, deltaGhost.H, Reference);
        var sectorsSize = Px(Measured[OverlayIds.Sectors].W, Measured[OverlayIds.Sectors].H, scale, 1.0);
        var sectors = PlacementMath.DefaultPosition(OverlayIds.Sectors, monitor, sectorsSize.W, sectorsSize.H, Reference);
        Overlap((delta.X, delta.Y, deltaGhost.W, deltaGhost.H), (sectors.X, sectors.Y, sectorsSize.W, sectorsSize.H))
            .Should().BeFalse("o fantasma do Delta não pode cobrir o Setores");

        // Todos como fantasma (o modo edição com tudo desligado), cada um com os vizinhos pela referência.
        var rects = OverlayIds.WithParts.ToDictionary(id => id, id =>
        {
            var (w, h) = Ghost(id);
            var (x, y) = PlacementMath.DefaultPosition(id, monitor, w, h, Reference);
            return (X: x, Y: y, W: w, H: h);
        });
        foreach (var (name, ids) in Packs)
            Crossings(rects, ids).Should().BeEmpty(name);
    }

    private static (int W, int H) Px(double w, double h, double scale, double dpi) =>
        ((int)Math.Round(w * scale * dpi), (int)Math.Round(h * scale * dpi));

    /// <summary>
    /// As posições padrão de todos (os 9 e as 3 partes do Inputs separado) num perfil novo, todos com a mesma escala, como
    /// o OverlayManager faz: cada um com o próprio tamanho e o dos vizinhos (<paramref name="sizeOf"/>, padrão: os
    /// medidos vezes a escala e a do Windows).
    /// </summary>
    private static Dictionary<string, (int X, int Y, int W, int H)> Layout(MonitorInfo monitor, double scale,
        Func<string, (int Width, int Height)>? sizeOf = null)
    {
        sizeOf ??= id => Px(Measured[id].W, Measured[id].H, scale, monitor.DpiScale);
        return OverlayIds.WithParts.ToDictionary(id => id, id =>
        {
            var (w, h) = sizeOf(id);
            var (x, y) = PlacementMath.DefaultPosition(id, monitor, w, h, sizeOf);
            return (X: x, Y: y, W: w, H: h);
        });
    }

    private static bool Overlap((int X, int Y, int W, int H) a, (int X, int Y, int W, int H) b) =>
        a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    /// <summary>Tela deitada com a barra de tarefas do Windows 11 (48 px lógicos) embaixo ou a do Windows 10 (62) à esquerda.</summary>
    private static MonitorInfo Screen(int width, int height, double dpi, bool taskbarLeft = false)
    {
        var work = taskbarLeft
            ? new PixelRect((int)(62 * dpi), 0, width - (int)(62 * dpi), height)
            : new PixelRect(0, 0, width, height - (int)(48 * dpi));
        return new MonitorInfo(@"\\.\DISPLAY1", new(0, 0, width, height), work, dpi, true);
    }

    /// <summary>Os pacotes da introdução; o Completo também com o Inputs separado (as 3 partes no lugar do Inputs).</summary>
    private static readonly (string Name, IReadOnlyList<string> Ids)[] Packs =
    [
        ("Mínimo", OverlayPacks.Ids(OverlayPack.Minimal)),
        ("Essencial", OverlayPacks.Ids(OverlayPack.Essential)),
        ("Completo", OverlayPacks.Ids(OverlayPack.Complete)),
        ("Completo com o Inputs separado",
            [.. OverlayPacks.Ids(OverlayPack.Complete).Where(id => id != OverlayIds.Inputs), .. OverlayIds.InputsParts]),
    ];

    private static List<string> Crossings(Dictionary<string, (int X, int Y, int W, int H)> rects, IReadOnlyList<string> ids) =>
        [.. from a in ids from b in ids where string.CompareOrdinal(b, a) > 0 && Overlap(rects[a], rects[b]) select $"{a} × {b}"];

    /// <summary>
    /// Telas em que os três pacotes nascem sem nada sobreposto (docs/04, "Posições padrão"). A escala dos overlays é a de
    /// um perfil novo (docs/05 §5.23, a regra de 2026-11-27: 85 % × altura lógica ÷ 1080, piso e teto), menos na linha de
    /// 1080p a 115 %, a do <c>edit-mode.ps1 -Scale 1.15</c> (a escala que um perfil novo tinha em tela alta até ali).
    /// </summary>
    public static TheoryData<string, int, int, double, bool, double?> Screens => new()
    {
        { "1920×1080 a 100%", 1920, 1080, 1.0, false, null },
        { "1920×1080 a 100%, overlays a 115%", 1920, 1080, 1.0, false, 1.15 },
        { "1920×1080 a 100%, barra à esquerda", 1920, 1080, 1.0, true, null },
        { "2560×1440 a 100%", 2560, 1440, 1.0, false, null },
        { "2560×1440 a 125%", 2560, 1440, 1.25, false, null },
        { "5120×1440 a 100%", 5120, 1440, 1.0, false, null },
        { "3840×2160 a 150%", 3840, 2160, 1.5, false, null },
    };

    [Theory]
    [MemberData(nameof(Screens))]
    public void New_profile_does_not_overlap(string screen, int width, int height, double dpi, bool taskbarLeft, double? overlayScale)
    {
        var monitor = Screen(width, height, dpi, taskbarLeft);
        var scale = overlayScale ?? Core.Calc.InitialOverlayScale.For(height, dpi);
        var rects = Layout(monitor, scale);

        foreach (var (name, ids) in Packs)
            Crossings(rects, ids).Should().BeEmpty($"em {screen} ({name}) nada nasce sobreposto");

        // Todos dentro da área útil, e com pelo menos 16 px lógicos entre um e outro.
        var work = monitor.WorkArea;
        foreach (var (id, r) in rects)
        {
            r.X.Should().BeGreaterThanOrEqualTo(work.X, id);
            (r.X + r.W).Should().BeLessThanOrEqualTo(work.Right, id);
            r.Y.Should().BeGreaterThanOrEqualTo(work.Y, id);
            (r.Y + r.H).Should().BeLessThanOrEqualTo(work.Bottom, id);
        }
        var gap = (int)(16 * dpi);
        foreach (var a in OverlayIds.All)
            foreach (var b in OverlayIds.All.Where(b => string.CompareOrdinal(b, a) > 0))
            {
                var (ra, rb) = (rects[a], rects[b]);
                Overlap((ra.X - gap + 1, ra.Y - gap + 1, ra.W + 2 * gap - 2, ra.H + 2 * gap - 2), rb)
                    .Should().BeFalse($"{a} e {b} ficam a menos de 16 px lógicos em {screen}");
            }
    }

    [Fact]
    public void Positions_on_1080p_at_100_percent()
    {
        // A primeira fila do Completo (32 + 858 + 16 + 333 + 16 + 294 + 32 + 443 + 32 = 2056) não cabe em 1920: o
        // Combustível desce para baixo do Relative, o Mapa vai para a esquerda dele e o Delta, o Setores e o Radar
        // ficam no centro, logo à direita do Standings (decisão de 2026-11-15).
        var rects = Layout(Screen(1920, 1080, 1.0), 1.0);
        (int, int) At(string id) => (rects[id].X, rects[id].Y);
        At(OverlayIds.Standings).Should().Be((32, 64));
        At(OverlayIds.Relative).Should().Be((1445, 64));
        At(OverlayIds.Fuel).Should().Be((1594, 394));
        At(OverlayIds.Session).Should().Be((32, 709));
        At(OverlayIds.Map).Should().Be((1271, 756));
        At(OverlayIds.Delta).Should().Be((906, 96));
        At(OverlayIds.Sectors).Should().Be((906, 203));
        At(OverlayIds.Inputs).Should().Be((782, 836));
        At(OverlayIds.Radar).Should().Be((906, 436));
        At(OverlayIds.InputsTrace).Should().Be((750, 858));
        At(OverlayIds.InputsPedals).Should().Be((990, 848));
        At(OverlayIds.InputsWheel).Should().Be((1080, 848));
    }

    [Fact]
    public void Positions_on_the_ultrawide_at_115_percent()
    {
        // 5120×1440 a 100 % do Windows, overlays a 115 %: a primeira fila cabe, e o Combustível fica ao lado do Relative.
        var rects = Layout(Screen(5120, 1440, 1.0), 1.15);
        (int, int) At(string id) => (rects[id].X, rects[id].Y);
        At(OverlayIds.Standings).Should().Be((32, 64));
        At(OverlayIds.Relative).Should().Be((4579, 64));
        At(OverlayIds.Fuel).Should().Be((4209, 64));
        At(OverlayIds.Session).Should().Be((32, 1030));
        At(OverlayIds.Map).Should().Be((4735, 1084));
        At(OverlayIds.Delta).Should().Be((2395, 96));
        At(OverlayIds.Sectors).Should().Be((2368, 217));
        At(OverlayIds.Inputs).Should().Be((2355, 1176));
        At(OverlayIds.Radar).Should().Be((2468, 604));
    }

    [Fact]
    public void Fuel_measured_empty_does_not_land_on_the_relative()
    {
        // Até a L.14, o OverlayManager media o Combustível antes do primeiro Refresh: 0×0, e a conta (borda direita − 416 −
        // largura) dava x = 1504, em cima do Relative (1477 a 1920, medido em 2026-11-15). Vazio vale o de referência.
        var monitor = Screen(1920, 1080, 1.0);
        var relative = PlacementMath.DefaultPosition(OverlayIds.Relative, monitor, 443, 314);
        var empty = PlacementMath.DefaultPosition(OverlayIds.Fuel, monitor, 0, 0);
        empty.Should().Be(PlacementMath.DefaultPosition(OverlayIds.Fuel, monitor, 294, 421));
        Overlap((empty.X, empty.Y, 294, 421), (relative.X, relative.Y, 443, 314)).Should().BeFalse();
        // O Relative ainda sem as linhas (338, o MinWidth dele) também nasce no lugar dele, encostado à direita.
        PlacementMath.DefaultPosition(OverlayIds.Relative, monitor, 338, 200).Should().Be((1920 - 32 - 338, 64));
    }

    [Fact]
    public void Fuel_goes_below_the_relative_only_when_the_first_row_does_not_fit()
    {
        // 1080p a 100 %: 16 abaixo do Relative, encostado na mesma borda direita.
        PlacementMath.DefaultPosition(OverlayIds.Fuel, Screen(1920, 1080, 1.0), 294, 421).Should().Be((1920 - 32 - 294, 64 + 314 + 16));
        // 2560×1440 a 125 % (2048 lógicos): 2056 lógicos não cabem por 8 px, e ele desce também.
        var qhd125 = Screen(2560, 1440, 1.25);
        PlacementMath.DefaultPosition(OverlayIds.Fuel, qhd125, 368, 526, id => Px(Measured[id].W, Measured[id].H, 1.0, 1.25))
            .Should().Be((2520 - 368, 80 + 392 + 20));
        // 2560×1440 a 100 % com os overlays a 115 %: a fila cabe (2345), e ele fica 32 à esquerda do Relative.
        var qhd = Screen(2560, 1440, 1.0);
        PlacementMath.DefaultPosition(OverlayIds.Fuel, qhd, 338, 484, id => Px(Measured[id].W, Measured[id].H, 1.15, 1.0))
            .Should().Be((2560 - 32 - 509 - 32 - 338, 64));
    }

    [Fact]
    public void Real_neighbor_sizes_move_the_neighbors()
    {
        var ultrawide = Screen(5120, 1440, 1.0);
        (int, int) Reference(string id) => Px(Measured[id].W, Measured[id].H, 1.0, 1.0);
        // Com os de referência a 100 %: 32 + 443 + 32 da borda direita; Setores 96 + 91 + 16 do topo.
        PlacementMath.DefaultPosition(OverlayIds.Fuel, ultrawide, 294, 421).Should().Be((5120 - 507 - 294, 64));
        PlacementMath.DefaultPosition(OverlayIds.Sectors, ultrawide, 333, 171).Should().Be(((5120 - 333) / 2, 203));
        // O Relative real mais largo (a 115 %, 509) e o Delta mais alto (150) empurram o Combustível e o Setores.
        (int, int) Bigger(string id) => id switch
        {
            OverlayIds.Relative => (509, 361),
            OverlayIds.Delta => (286, 150),
            _ => Reference(id),
        };
        PlacementMath.DefaultPosition(OverlayIds.Fuel, ultrawide, 294, 421, Bigger).Should().Be((5120 - 573 - 294, 64));
        PlacementMath.DefaultPosition(OverlayIds.Sectors, ultrawide, 333, 171, Bigger).Should().Be(((5120 - 333) / 2, 262));
    }

    [Fact]
    public void Supporter_fuel_with_the_strategy_still_fits_on_1080p()
    {
        // O Combustível do apoiador com a estratégia embaixo chega a 730 de altura: não cabe embaixo do Relative em 1032
        // úteis, e vai para o lugar livre mais perto (à esquerda do Relative); os do centro se acomodam.
        var monitor = Screen(1920, 1080, 1.0);
        (int, int) Size(string id) => id == OverlayIds.Fuel ? (294, 730) : Px(Measured[id].W, Measured[id].H, 1.0, 1.0);
        var rects = Layout(monitor, 1.0, Size);
        foreach (var (name, ids) in Packs)
            Crossings(rects, ids).Should().BeEmpty(name);
    }

    /// <summary>
    /// Tamanhos do Completo com o "tudo ligado" (L.16), medidos na tela em 2026-11-16 depois da L.17
    /// (<c>edit-mode.ps1 -OnlyGrid -Pack Complete</c> na 2K com os overlays a 115 %, divididos por 1,15), em pixels lógicos
    /// a 100 %. O Radar com o texto de aviso; as partes do Inputs separado, os fantasmas.
    /// </summary>
    private static readonly Dictionary<string, (double W, double H)> CompleteSizes = new(Measured)
    {
        [OverlayIds.Standings] = (964, 441),
        [OverlayIds.Relative] = (439, 316),
        [OverlayIds.Inputs] = (379, 150),
        [OverlayIds.Fuel] = (294, 439),
        [OverlayIds.Session] = (286, 321),
        [OverlayIds.Delta] = (286, 152),
        [OverlayIds.Radar] = (230, 192),
        [OverlayIds.Map] = (307, 212),
        [OverlayIds.Sectors] = (333, 171),
    };

    public static TheoryData<string, int, int, double, double, bool> CompleteScreens => new()
    {
        // A escala de um perfil novo pela regra de 2026-11-27 (docs/05 §5.23), menos nas linhas "overlays a …".
        { "1920×1080 a 100%", 1920, 1080, 1.0, 0.85, true },
        { "1920×1080 a 100%, overlays a 100%", 1920, 1080, 1.0, 1.0, true },
        // Com os overlays a 115 % em 1080p (não é padrão nenhum: um perfil só chega a isso pelo modo edição), o Inputs
        // cobre o Setores.
        { "1920×1080 a 100%, overlays a 115%", 1920, 1080, 1.0, 1.15, false },
        { "1920×1080 a 125%", 1920, 1080, 1.25, 0.70, true },
        { "1920×1080 a 150%", 1920, 1080, 1.5, 0.60, true },
        { "2560×1440 a 100%", 2560, 1440, 1.0, 1.0, true },
        { "2560×1440 a 125%", 2560, 1440, 1.25, 0.90, true },
        { "5120×1440 a 100%", 5120, 1440, 1.0, 1.0, true },
        { "3840×2160 a 150%", 3840, 2160, 1.5, 1.0, true },
    };

    [Theory]
    [MemberData(nameof(CompleteScreens))]
    public void Complete_with_everything_on_does_not_overlap(string screen, int width, int height, double dpi, double scale,
        bool fits)
    {
        var monitor = Screen(width, height, dpi);
        var rects = Layout(monitor, scale, id => Px(CompleteSizes[id].W, CompleteSizes[id].H, scale, dpi));
        foreach (var (name, ids) in Packs.Where(p => p.Name.StartsWith("Completo", StringComparison.Ordinal)))
        {
            var crossings = Crossings(rects, ids);
            output.WriteLine($"{screen}, {name}: {(crossings.Count == 0 ? "sem sobreposição" : string.Join(", ", crossings))}");
            if (fits)
                crossings.Should().BeEmpty($"{name} em {screen}");
            else
                crossings.Should().NotBeEmpty($"{name} em {screen} (se passou a caber, atualize o docs/04)");
        }
    }

    [Theory]
    [InlineData("1366×768 a 100%", 1366, 768, 1.0, new[] { "Mínimo", "Essencial" })]
    [InlineData("1920×1080 a 125%", 1920, 1080, 1.25, new[] { "Mínimo", "Essencial", "Completo", "Completo com o Inputs separado" })]
    [InlineData("1920×1080 a 150%", 1920, 1080, 1.5, new[] { "Mínimo", "Essencial", "Completo", "Completo com o Inputs separado" })]
    public void Narrow_screens_keep_the_small_packs(string screen, int width, int height, double dpi, string[] fit)
    {
        // Telas abaixo de 1920×1080 lógicos, com a escala de um perfil novo (a regra de 2026-11-27, docs/05 §5.23). Até
        // ali os overlays nasciam a 100 % nelas: em 1366×768 só o Mínimo cabia, e em 1080p a 150 % (1280×672 lógicos
        // úteis) nenhum. Agora, em 1366×768 (85 %, pelo piso) cabem o Mínimo e o Essencial; o Completo não (o Inputs cobre
        // o Mapa e o Setores). Em 1080p a 125 % (70 %) e a 150 % (60 %, pelo piso) cabem os quatro. O que cabe não pode se
        // cobrir, e o que não cabia e passa a caber pede o docs/04 em dia.
        var scale = Core.Calc.InitialOverlayScale.For(height, dpi);
        output.WriteLine($"{screen}: overlays a {scale * 100:0}%");
        var rects = Layout(Screen(width, height, dpi), scale);
        var wrong = new List<string>();
        foreach (var (name, ids) in Packs)
        {
            var crossings = Crossings(rects, ids);
            output.WriteLine($"{screen}, {name}: {(crossings.Count == 0 ? "sem sobreposição" : string.Join(", ", crossings))}");
            if (fit.Contains(name) != (crossings.Count == 0))
                wrong.Add(fit.Contains(name) ? $"{name} se cobre" : $"{name} passou a caber (atualize o docs/04)");
        }
        wrong.Should().BeEmpty($"em {screen} cabem só {string.Join(", ", fit)}");
    }

    [Fact]
    public void Saved_positions_do_not_follow_the_defaults()
    {
        // Um Radar salvo onde ele nascia antes da L.13 (o centro de 1080p) continua lá; só perfil novo e o "Padrão" do
        // modo edição usam a posição padrão nova.
        var saved = PlacementMath.FromPixels(845, 410, Main);
        PlacementMath.SavedPosition(saved, Both, 230, 220).Should().Be((845, 410));
        PlacementMath.DefaultPosition(OverlayIds.Radar, Main, 230, 220).Should().NotBe((845, 410));
        PlacementMath.SavedPosition(null, Both, 230, 220).Should().BeNull("sem posição salva vale a padrão");
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(1.15, 1.0)]
    [InlineData(1.15, 1.5)]
    public void Inputs_parts_side_by_side_do_not_overlap(double scale, double dpi)
    {
        // As partes do Inputs separado (fantasmas de 230, 80 e 90 de largura) a partir do mesmo x. Antes, a 115 %, o
        // gráfico cobria ~25 px dos pedais.
        (double W, double S)[] parts = [(230, scale), (80, scale), (90, scale)];
        var x0 = 1000;
        for (var i = 1; i < parts.Length; i++)
        {
            var previousX = PlacementMath.SideBySide(x0, parts.Take(i - 1), dpi);
            var x = PlacementMath.SideBySide(x0, parts.Take(i), dpi);
            var previousRight = previousX + (int)Math.Round(parts[i - 1].W * parts[i - 1].S * dpi);
            (x - previousRight).Should().BeInRange((int)(10 * dpi) - 1, (int)(10 * dpi) + 1, $"parte {i}");
        }
    }
}
