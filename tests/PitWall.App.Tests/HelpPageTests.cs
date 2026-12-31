using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Pages;
using PitWall.App.Services;
using PitWall.Online;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>Tela Ajuda (docs/03 §5): guias, perguntas por grupo, a busca sem acento e as issues no GitHub.</summary>
[Collection("Loc")]
public class HelpPageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-apptests-" + Guid.NewGuid().ToString("N"));
    private readonly List<Uri> _opened = [];

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private HelpPageViewModel Page()
    {
        Loc.Instance.SetCulture(new CultureInfo("pt-BR"));
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        // O navegador não abre nos testes: o endereço só fica anotado.
        return new HelpPageViewModel(settings, () => [], () => { }, NullLogger.Instance, _opened.Add);
    }

    [Fact]
    public void Has_four_guides_and_the_questions_of_docs03()
    {
        var page = Page();

        page.Guides.Should().HaveCount(4);
        page.FaqGroups.Select(g => g.Key).Should().Equal("general", "iracing");
        page.FaqGroups[0].Items.Should().HaveCount(9,
            "5 originais + aviso do Windows, 'Aguardando o jogo…', atualizações e dados; a da licença de apoiador saiu no GR-020");
        page.FaqGroups[1].Items.Should().HaveCount(5);
        var texts = page.Guides.SelectMany(g => new[] { g.Title, g.Description, g.Body })
            .Concat(page.FaqGroups.SelectMany(g => g.Items.SelectMany(q => new[] { q.Title, q.Body })));
        texts.Should().OnlyContain(t => t.Length > 0 && !t.Contains('‹'), "todo texto existe no idioma");
    }

    [Fact]
    public void Search_ignores_case_and_accents_and_opens_what_it_finds()
    {
        var page = Page();

        page.Search = "FPS";
        var general = page.FaqGroups[0];
        general.Items.Where(q => q.IsVisible).Should().ContainSingle().Which.Key.Should().Be("fps");
        general.Items.Single(q => q.Key == "fps").IsOpen.Should().BeTrue("buscando, a resposta encontrada abre");
        general.Count.Should().Be(Loc.Instance.Format("Help.Faq.CountOne", 1));
        page.FaqGroups[1].IsVisible.Should().BeFalse("nenhuma pergunta do iRacing fala de FPS");
        page.NoResults.Should().BeFalse();

        page.Search = "NAO APARECE"; // sem til e em maiúsculas
        general.Items.Where(q => q.IsVisible).Select(q => q.Key).Should().Contain("fullscreen");

        page.Search = "zzzzzz";
        page.NoResults.Should().BeTrue();

        page.Search = "";
        general.Items.Should().OnlyContain(q => q.IsVisible);
        page.NoResults.Should().BeFalse();
    }

    // GR-020.2: sem formulário nem servidor; o problema e a ideia viram uma issue no repositório público, no navegador.
    [Fact]
    public void Report_problem_and_suggest_open_a_new_issue_on_github()
    {
        var page = Page();

        page.ReportProblemCommand.Execute(null);
        page.SuggestCommand.Execute(null);

        _opened.Select(u => u.AbsoluteUri).Should().Equal(
            "https://github.com/Guidcruz/pitwall-hud/issues/new?template=bug.yml",
            "https://github.com/Guidcruz/pitwall-hud/issues/new?template=ideia.yml");
    }

    [Fact]
    public void The_help_screen_has_no_feedback_form_left()
    {
        var properties = typeof(HelpPageViewModel).GetProperties().Select(p => p.Name).ToList();
        properties.Should().NotContain(["FormOpen", "FormTitle", "FormBody", "FormEmail", "CanSend", "SendCommand"]);
        foreach (var language in new[] { "pt-BR", "en", "es" })
        {
            Loc.Instance.SetCulture(new CultureInfo(language));
            Loc.Instance["Help.MoreHelpDesc"].Should().Contain("GitHub", "a Ajuda diz para onde vai o problema ({0})", language);
        }
        Loc.Instance.SetCulture(new CultureInfo("pt-BR"));
    }
}
