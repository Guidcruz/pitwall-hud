using PitWall.Online;

namespace PitWall.Online.Tests;

/// <summary>Páginas do site no idioma do app (endereços combinados com o site, com a barra no fim) e o GitHub.</summary>
public class AppLinksTests
{
    [Theory]
    [InlineData(SitePage.Project, "pt-BR", "https://guiracing.app/pitwall-hud/")]
    [InlineData(SitePage.Terms, "pt-BR", "https://guiracing.app/termos/")]
    [InlineData(SitePage.Privacy, "pt-BR", "https://guiracing.app/privacidade/")]
    [InlineData(SitePage.Project, "en", "https://guiracing.app/en/pitwall-hud/")]
    [InlineData(SitePage.Terms, "en", "https://guiracing.app/en/terms/")]
    [InlineData(SitePage.Privacy, "en", "https://guiracing.app/en/privacy/")]
    [InlineData(SitePage.Project, "es", "https://guiracing.app/es/pitwall-hud/")]
    [InlineData(SitePage.Terms, "es-AR", "https://guiracing.app/es/terminos/")]
    [InlineData(SitePage.Privacy, "es", "https://guiracing.app/es/privacidad/")]
    [InlineData(SitePage.Terms, "de-DE", "https://guiracing.app/en/terms/")]
    [InlineData(SitePage.Privacy, "", "https://guiracing.app/en/privacy/")]
    public void Opens_the_page_in_the_app_language(SitePage page, string language, string expected) =>
        AppLinks.SitePageFor(page, language).AbsoluteUri.Should().Be(expected);

    // GR-020: sem servidor próprio, o código, os problemas e as ideias ficam no repositório público.
    [Fact]
    public void The_source_code_is_the_public_repository() =>
        AppLinks.Repository.AbsoluteUri.Should().Be("https://github.com/Guidcruz/pitwall-hud");

    [Theory]
    [InlineData(IssueKind.Bug, "https://github.com/Guidcruz/pitwall-hud/issues/new?template=bug.yml")]
    [InlineData(IssueKind.Idea, "https://github.com/Guidcruz/pitwall-hud/issues/new?template=ideia.yml")]
    public void A_new_issue_opens_in_the_template_of_its_kind(IssueKind kind, string expected) =>
        AppLinks.NewIssue(kind).AbsoluteUri.Should().Be(expected);

    // Os testes usam UpdatesFor, e não Updates: esse lê o PITWALL_UPDATE_URL, que o ambiente de teste define.
    // Decisão do Guilherme de 28/11: a variável que existe e é recusada por qualquer motivo leva à porta morta, nos dois
    // builds; um valor que nem é endereço é recusado também no Debug.
    [Theory]
    [InlineData("não é endereço")]
    [InlineData("127.0.0.1:1")]
    [InlineData("   ")]
    public void A_value_that_is_not_an_address_goes_to_the_dead_port_in_both_builds(string overrideUrl)
    {
        foreach (var secureOnly in new[] { false, true })
        {
            AppLinks.IsIgnored(overrideUrl, secureOnly).Should().BeTrue("secureOnly {0}", secureOnly);
            AppLinks.UpdatesFor(overrideUrl, secureOnly).AbsoluteUri.Should().Be("http://127.0.0.1:1/releases");
        }
        // E o padrão deste build, seja qual for.
        AppLinks.UpdatesFor(overrideUrl).AbsoluteUri.Should().Be("http://127.0.0.1:1/releases");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Updates_come_from_the_public_repository(string? overrideUrl) =>
        AppLinks.UpdatesFor(overrideUrl).AbsoluteUri.Should().StartWith("https://api.github.com/repos/Guidcruz/pitwall-hud/releases");

    [Fact]
    public void Updates_can_point_to_a_local_server() =>
        AppLinks.UpdatesFor("http://127.0.0.1:54329/releases").AbsoluteUri.Should().Be("http://127.0.0.1:54329/releases");

    [Fact]
    public void Updates_reads_the_variable()
    {
        AppLinks.Updates.Should().Be(AppLinks.UpdatesFor(Environment.GetEnvironmentVariable("PITWALL_UPDATE_URL")));
        AppLinks.IgnoredVariables.Should().BeEquivalentTo(
            new[] { "PITWALL_UPDATE_URL" }.Where(v => AppLinks.IsIgnored(Environment.GetEnvironmentVariable(v))));
    }

    // Decisão 15 da auditoria de 27/11: no Release, a variável só vale com HTTPS ou loopback; a recusada vai para a porta
    // morta, nunca para o GitHub (decisão do Guilherme de 28/11). O secureOnly: true é a regra do Release, testada nos dois
    // builds; o padrão de cada build vem no teste seguinte.
    [Theory]
    [InlineData("https://releases.exemplo.test/releases", "https://releases.exemplo.test/releases")]
    [InlineData("http://127.0.0.1:1/releases", "http://127.0.0.1:1/releases")]
    [InlineData("http://localhost:54321/releases", "http://localhost:54321/releases")]
    [InlineData("http://exemplo/releases", "http://127.0.0.1:1/releases")]
    [InlineData("http://192.168.0.10:8080/releases", "http://127.0.0.1:1/releases")]
    public void In_release_the_updates_override_needs_https_or_loopback(string overrideUrl, string expected) =>
        AppLinks.UpdatesFor(overrideUrl, secureOnly: true).AbsoluteUri.Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void In_release_without_the_variable_the_default_is_still_github(string? overrideUrl) =>
        // Só a variável recusada vai para a porta morta; sem ela, o app de verdade procura no GitHub.
        AppLinks.UpdatesFor(overrideUrl, secureOnly: true).AbsoluteUri.Should()
            .Be("https://api.github.com/repos/Guidcruz/pitwall-hud/releases?per_page=20");

    [Theory]
    [InlineData("http://exemplo/", true, false)]
    [InlineData("https://releases.exemplo.test/", false, false)]
    [InlineData("http://127.0.0.1:1/", false, false)]
    [InlineData("não é endereço", true, true)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void A_set_variable_that_is_refused_is_reported_as_ignored(string? overrideUrl, bool inRelease, bool inDebug)
    {
        AppLinks.IsIgnored(overrideUrl, secureOnly: true).Should().Be(inRelease);
        AppLinks.IsIgnored(overrideUrl, secureOnly: false).Should().Be(inDebug, "no Debug, só o que nem é endereço");
    }

    [Fact]
    public void Each_build_applies_its_own_rule()
    {
#if DEBUG
        AppLinks.SecureOverridesOnly.Should().BeFalse();
        AppLinks.UpdatesFor("http://exemplo/releases").AbsoluteUri.Should().Be("http://exemplo/releases", "no Debug, como antes");
#else
        AppLinks.SecureOverridesOnly.Should().BeTrue();
        AppLinks.UpdatesFor("http://exemplo/releases").AbsoluteUri.Should().Be("http://127.0.0.1:1/releases", "a porta morta, não o GitHub");
#endif
        // Sem a variável, o GitHub nos dois builds.
        AppLinks.UpdatesFor(null).AbsoluteUri.Should().StartWith("https://api.github.com/repos/Guidcruz/pitwall-hud/releases");
        // O ambiente de teste (CI e roteiros) continua valendo nos dois builds.
        AppLinks.UpdatesFor("http://127.0.0.1:1/releases").AbsoluteUri.Should().Be("http://127.0.0.1:1/releases");
    }
}
