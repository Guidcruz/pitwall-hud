using System.Globalization;
using System.IO;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Core.Rules;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>Os atalhos sem registrar nada no Windows: a tela Overlays só lê quais falharam e suspende ao regravar.</summary>
internal sealed class FakeHotkeys : IHotkeyRecorder
{
    public IReadOnlySet<string> Failed { get; } = new HashSet<string>();

    public event EventHandler? Changed;

    public int Suspended { get; private set; }

    public int Resumed { get; private set; }

    /// <summary>
    /// O que o HotkeyBinder faz no Resume: registra os atalhos lendo o perfil. O teste guarda o que ele leria, para ver se
    /// o atalho novo já estava gravado.
    /// </summary>
    public Action? OnResume { get; set; }

    public void Suspend() => Suspended++;

    public void Resume()
    {
        Resumed++;
        OnResume?.Invoke();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Tela Overlays do redesenho (docs/03 §1): o "Mostrar em" em frase nos três idiomas (no Radar, também o modo), a linha
/// do perfil e o resumo dos atalhos. Os selos de apoiador saíram no GR-020.
/// </summary>
[Collection("Loc")]
public class OverlaysPageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-overlays-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("pt-BR"));
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private (OverlaysPageViewModel Page, SettingsService Settings) Open(string culture = "pt-BR")
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        return (new OverlaysPageViewModel(settings, (_, _) => { }, () => { }, new FakeHotkeys()), settings);
    }

    private static OverlayCard Card(OverlaysPageViewModel page, string id) => page.Cards.Single(c => c.Id == id);

    [Theory]
    [InlineData("pt-BR", "Treino, quali e corrida", "com carro chegando", "Quali e corrida", "com carro ao lado",
        "Treino, quali e corrida", "com carro chegando")]
    [InlineData("en", "Practice, qualifying and race", "car approaching", "Qualifying and race", "car alongside",
        "Practice, qualifying and race", "with a car approaching")]
    [InlineData("es", "Práctica, qualy y carrera", "coche acercándose", "Qualy y carrera", "coche al lado",
        "Práctica, clasificación y carrera", "con un coche acercándose")]
    public void Show_in_is_a_short_phrase_and_the_radar_adds_the_mode(string culture, string all, string approaching,
        string qualifyRace, string nearby, string allLong, string approachingLong)
    {
        // Decisão do Guilherme de 2026-11-18: no cartão a frase curta (o espanhol com "qualy", o modo sem o artigo), para
        // caber numa linha nos três idiomas; na dica, a frase longa.
        var (page, settings) = Open(culture);
        // Perfil novo: as três sessões nos 9 (L.19) e o Radar "com carro chegando" (L.16).
        page.Cards.Where(c => c.Id != OverlayIds.Radar).Should().OnlyContain(c => c.ShowIn == all && c.ShowInTip == allLong);
        Card(page, OverlayIds.Radar).ShowIn.Should().Be(all + " · " + approaching);
        Card(page, OverlayIds.Radar).ShowInTip.Should().Be(allLong + " · " + approachingLong);

        settings.UpdateProfile(p => p.With(OverlayIds.Delta, p.Overlay(OverlayIds.Delta) with { ShowIn = ShowIn.Qualify | ShowIn.Race }));
        Card(page, OverlayIds.Delta).ShowIn.Should().Be(qualifyRace);

        settings.UpdateProfile(p => p with { Radar = p.Radar with { Appear = RadarAppear.CarsNearby } });
        Card(page, OverlayIds.Radar).ShowIn.Should().Be(all + " · " + nearby);

        // No "Sempre", o Radar diz só as sessões.
        settings.UpdateProfile(p => p with { Radar = p.Radar with { Appear = RadarAppear.Always } });
        Card(page, OverlayIds.Radar).ShowIn.Should().Be(all);
        Card(page, OverlayIds.Radar).ShowInTip.Should().Be(allLong);
    }

    [Fact]
    public void Every_combination_has_a_short_card_phrase()
    {
        // As 8 combinações têm a frase curta nos três idiomas (as chaves ShowIn.Card.* e Rad.CardShort.*).
        foreach (var culture in new[] { "pt-BR", "en", "es" })
        {
            Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
            for (var v = 0; v < 8; v++)
                foreach (var mode in new RadarAppear?[] { null, RadarAppear.CarsNearby, RadarAppear.CarsApproaching })
                    Pages.Config.ShowInMarks.CardSummary((ShowIn)v, mode).Should().NotContain("‹", "a chave existe em {0}", culture);
        }
    }

    [Fact]
    public void Changing_the_language_rewrites_the_cards()
    {
        var (page, _) = Open("pt-BR");
        Card(page, OverlayIds.Standings).ShowIn.Should().Be("Treino, quali e corrida");
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo("en"));
        Card(page, OverlayIds.Standings).ShowIn.Should().Be("Practice, qualifying and race");
        Card(page, OverlayIds.Standings).Description.Should().Be("Overall or class standings");
    }

    [Theory]
    [InlineData("pt-BR", "5 de 9 ligados no perfil GT3 Sprint · pacote Essencial", "3 de 9 ligados no perfil Antigo")]
    [InlineData("en", "5 of 9 on in the GT3 Sprint profile · Essential pack", "3 of 9 on in the Antigo profile")]
    [InlineData("es", "5 de 9 activados en el perfil GT3 Sprint · paquete Esencial", "3 de 9 activados en el perfil Antigo")]
    public void Header_line_names_the_profile_and_the_pack(string culture, string withPack, string withoutPack)
    {
        Loc.Instance.SetCulture(CultureInfo.GetCultureInfo(culture));
        OverlaysPageViewModel.Subtitle(new Profile { Name = "GT3 Sprint", Pack = OverlayPack.Essential }, 5, 9).Should().Be(withPack);
        // Perfil salvo antes da L.16: sem pacote.
        OverlaysPageViewModel.Subtitle(new Profile { Name = "Antigo" }, 3, 9).Should().Be(withoutPack);
    }

    [Fact]
    public void Header_line_counts_the_enabled_overlays()
    {
        var (page, settings) = Open();
        var on = settings.Profile.EnabledCount;
        page.ActiveCount.Should().StartWith($"{on} de 9 ligados no perfil {settings.Profile.Name}");
        settings.UpdateProfile(p => p.With(OverlayIds.Sectors, p.Overlay(OverlayIds.Sectors) with { Enabled = !p.Overlay(OverlayIds.Sectors).Enabled }));
        page.ActiveCount.Should().StartWith($"{settings.Profile.EnabledCount} de 9");
    }

    [Fact]
    public void Hotkeys_summary_counts_the_changed_ones()
    {
        var (page, settings) = Open();
        var count = HotkeyActions.All.Count;
        page.HotkeysSummary.Should().Be($"{count} atalhos · todos no padrão");
        settings.UpdateProfile(p => p with { Hotkeys = p.Hotkeys.With(HotkeyActions.HideAll, Hotkey.None) });
        page.HotkeysSummary.Should().Be($"{count} atalhos · 1 fora do padrão");
    }
}
