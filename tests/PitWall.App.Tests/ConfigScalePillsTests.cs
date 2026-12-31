using System.Globalization;
using System.IO;
using PitWall.App.Pages.Config;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// A Escala da Aparência e o "Restaurar este overlay" da tela de configurar com a escala da tela (D2 e D3 da L.34,
/// decisões do Guilherme de 2026-11-27, "Recomendado"): a primeira pílula é "Tela · N%", a escala de um perfil novo na
/// tela do overlay, e depois 85, 100 e 115 % sem repetir a da tela; o "Restaurar" leva a escala para a da tela (até ali,
/// 100 %). A escala da tela é fixa no teste (<see cref="OverlayConfigViewModel.ScreenScale"/>).
/// </summary>
[Collection("Loc")]
public class ConfigScalePillsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-pills-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            return 0;
        });
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private sealed record Pills(List<string> Labels, List<int> Values, List<bool> Selected);

    private static Pills Read(OverlayConfigViewModel vm) => new(
        vm.Scale.Options.Select(o => o.Label).ToList(),
        vm.Scale.Options.Select(o => (int)o.Value).ToList(),
        vm.Scale.Options.Select(o => o.IsSelected).ToList());

    [Theory]
    [InlineData("pt-BR", 0.70, 0.70, new[] { "Tela · 70%", "85%", "100%", "115%" }, 0)]
    [InlineData("en", 0.60, 1.0, new[] { "Screen · 60%", "85%", "100%", "115%" }, 2)]
    [InlineData("es", 0.70, 0.90, new[] { "Pantalla · 70%", "85%", "100%", "115%" }, -1)]
    // Com a tela a 85 ou a 100, a pílula dela cobre o valor: sem repetir, e só uma marcada.
    [InlineData("pt-BR", 0.85, 0.85, new[] { "Tela · 85%", "100%", "115%" }, 0)]
    [InlineData("pt-BR", 1.0, 1.0, new[] { "Tela · 100%", "85%", "115%" }, 0)]
    [InlineData("pt-BR", 1.0, 1.15, new[] { "Tela · 100%", "85%", "115%" }, 2)]
    public void Scale_pills_start_with_the_screen_one(string culture, double screen, double overlayScale, string[] labels,
        int selected)
    {
        var pills = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root));
            screens.Settings.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with { Scale = overlayScale }));
            var vm = screens.Create(OverlayIds.Relative);
            vm.ScreenScale = () => screen;
            vm.SetActive(true);
            try { return Read(vm); }
            finally { vm.SetActive(false); }
        });
        pills.Labels.Should().Equal(labels);
        pills.Values.Should().OnlyHaveUniqueItems();
        pills.Selected.Count(s => s).Should().Be(selected < 0 ? 0 : 1, "no máximo uma marcada");
        if (selected >= 0)
            pills.Selected[selected].Should().BeTrue();
    }

    [Fact]
    public void Pills_follow_the_screen_when_it_changes_and_choosing_the_screen_one_saves_its_scale()
    {
        var (before, after, saved) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root));
            var vm = screens.Create(OverlayIds.Relative);
            var screen = 1.0;
            vm.ScreenScale = () => screen;
            vm.SetActive(true);
            try
            {
                var first = Read(vm);
                // O overlay foi para a 1080p a 125 % (a posição salva mudou): a tela vale 70 %, e as pílulas são refeitas.
                screen = 0.70;
                var moved = new OverlayPlacement(@"\\.\DISPLAY3", 2560, 360, 1920, 1080, 0.1, 0.1);
                screens.Settings.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with { Placement = moved }));
                var second = Read(vm);
                vm.Scale.Options[0].IsSelected = true;
                return (first, second, screens.Settings.Profile.Overlay(OverlayIds.Relative).Scale);
            }
            finally { vm.SetActive(false); }
        });
        before.Labels.Should().Equal("Tela · 100%", "85%", "115%");
        after.Labels.Should().Equal("Tela · 70%", "85%", "100%", "115%");
        saved.Should().Be(0.70);
    }

    [Fact]
    public void Clicking_options_does_not_look_for_the_overlays_screen_again()
    {
        // Revisão da L.34: sem posição salva, a escala da tela vem da tela dos overlays, que em "Na tela do jogo" procura a
        // janela do jogo (percorre os processos). Ela é lida ao abrir a tela e quando o lugar do overlay muda, não a cada
        // clique numa opção nem a cada troca de idioma (docs/11 §Monitores).
        var (afterOpen, afterClicks) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var calls = 0;
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root), targetMonitor: monitors =>
            {
                calls++;
                return PitWall.Overlays.Hosting.PlacementMath.Primary(monitors);
            });
            var vm = screens.Create(OverlayIds.Relative);
            vm.SetActive(true);
            try
            {
                var opened = calls;
                foreach (var option in vm.OwnOpacity.Options)
                    option.IsSelected = true;
                foreach (var option in vm.Scale.Options)
                    option.IsSelected = true;
                vm.AskResetCommand.Execute(null);
                vm.ConfirmResetCommand.Execute(null);
                Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("en"));
                Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
                return (opened, calls);
            }
            finally { vm.SetActive(false); }
        });
        afterOpen.Should().BeLessThanOrEqualTo(1, "ao abrir, uma vez (nenhuma num PC sem tela)");
        afterClicks.Should().Be(afterOpen, "os cliques, o \"Restaurar\" e a troca de idioma não procuram de novo");
    }

    [Fact]
    public void The_overlays_screen_is_kept_for_5_seconds_by_the_injected_clock()
    {
        // Auditoria de 27/11, C4: o relógio da tela guardada vem do construtor do OverlayManager. Abrir a tela de configurar
        // de novo até 5 s depois usa a guardada; passados os 5 s, procura de novo (docs/11 §Monitores, o quarto momento).
        if (PitWall.Overlays.Native.Monitors.All().Count == 0)
            return; // sem tela nenhuma (um runner sem monitor), a tela dos overlays nem é procurada
        var (first, within, after) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var calls = 0;
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root), targetMonitor: monitors =>
            {
                calls++;
                return PitWall.Overlays.Hosting.PlacementMath.Primary(monitors);
            });
            var vm = screens.Create(OverlayIds.Relative);
            vm.SetActive(true);
            vm.SetActive(false);
            var opened = calls;
            screens.ClockMs = 5000;
            vm.SetActive(true);
            vm.SetActive(false);
            var reopened = calls;
            screens.ClockMs = 5001;
            vm.SetActive(true);
            vm.SetActive(false);
            return (opened, reopened, calls);
        });
        first.Should().Be(1, "ao abrir, uma vez");
        within.Should().Be(first, "até 5 s, a guardada");
        after.Should().Be(first + 1, "depois dos 5 s, procura de novo");
    }

    [Fact]
    public void Changing_the_overlays_screen_drops_the_kept_one()
    {
        // Revisão da L.34: a tela dos overlays fica guardada por 5 s para a pílula "Tela" e o "Restaurar"; trocar a escolha
        // (o OverlayScreenService chama o PlaceUnsaved) descarta a guardada, também dentro dos 5 s.
        if (PitWall.Overlays.Native.Monitors.All().Count == 0)
            return; // sem tela nenhuma (um runner sem monitor), a escala da tela é sempre 100 %
        var full125 = new PitWall.Overlays.Native.MonitorInfo(@"\\.\DISPLAY3", new(2560, 360, 1920, 1080),
            new(2560, 360, 1920, 1020), 1.25, false);
        var qhd = new PitWall.Overlays.Native.MonitorInfo(@"\\.\DISPLAY1", new(0, 0, 2560, 1440), new(0, 0, 2560, 1392), 1.0, true);
        var (before, after, restored) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var target = full125;
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root), targetMonitor: _ => target);
            var vm = screens.Create(OverlayIds.Relative);
            vm.SetActive(true);
            var first = vm.Scale.Options[0].Label;
            vm.SetActive(false);
            // A pessoa escolhe a 2K em Configurações › Tela dos overlays e abre de novo a tela do Relative logo depois.
            target = qhd;
            screens.Overlays.PlaceUnsaved();
            vm.SetActive(true);
            try
            {
                var second = vm.Scale.Options[0].Label;
                vm.AskResetCommand.Execute(null);
                vm.ConfirmResetCommand.Execute(null);
                return (first, second, screens.Settings.Profile.Overlay(OverlayIds.Relative).Scale);
            }
            finally { vm.SetActive(false); }
        });
        before.Should().Be("Tela · 70%", "a 1080p a 125 %");
        after.Should().Be("Tela · 100%", "a tela nova, e não a guardada");
        restored.Should().Be(1.0, "o \"Restaurar\" também usa a tela nova");
    }

    [Theory]
    [InlineData(0.70)]
    [InlineData(0.60)]
    [InlineData(1.0)]
    public void Restore_this_overlay_takes_the_screen_scale(double screen)
    {
        var scale = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
            var screens = new ConfigScreens(ConfigScreens.NewDir(_root));
            screens.Settings.UpdateProfile(p => p.With(OverlayIds.Relative, p.Overlay(OverlayIds.Relative) with { Scale = 1.15 }));
            var vm = screens.Create(OverlayIds.Relative);
            vm.ScreenScale = () => screen;
            vm.SetActive(true);
            try
            {
                vm.AskResetCommand.Execute(null);
                vm.ConfirmResetCommand.Execute(null);
                return screens.Settings.Profile.Overlay(OverlayIds.Relative).Scale;
            }
            finally { vm.SetActive(false); }
        });
        scale.Should().Be(screen, "a escala da tela do overlay, como o \"Padrão\" do modo edição (até 2026-11-27, 100 %)");
    }

    [Theory]
    [InlineData("pt-BR", "O tamanho volta ao padrão da tela")]
    [InlineData("en", "The size goes back to the screen default")]
    [InlineData("es", "El tamaño vuelve al predeterminado de la pantalla")]
    public void Restore_text_says_the_size_goes_back_to_the_screen_default(string culture, string text)
    {
        var (pack, factory) = WpfHost.Run(() =>
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
            return (OverlayConfigViewModel.RestoreAllFor(OverlayPack.Essential), OverlayConfigViewModel.RestoreAllFor(null));
        });
        pack.Should().Contain(text).And.NotContain("100 %");
        factory.Should().Contain(text).And.NotContain("100 %");
    }
}
