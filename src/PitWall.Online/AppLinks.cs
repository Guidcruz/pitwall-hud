namespace PitWall.Online;

/// <summary>Páginas do site do projeto que o app abre no navegador.</summary>
public enum SitePage { Project, Terms, Privacy }

/// <summary>O que a pessoa quer abrir no GitHub: um problema ou uma ideia (cada um com o seu modelo de issue).</summary>
public enum IssueKind { Bug, Idea }

/// <summary>
/// Endereços que o app usa. A única conexão do próprio app é a das atualizações (a lista de releases do GitHub e o
/// download); o resto são páginas que ele só abre no navegador. O que está vazio aparece como "Em breve" na tela. Para
/// testar a atualização com o servidor de releases falso: <c>PITWALL_UPDATE_URL=http://127.0.0.1:54329/releases</c>.
/// </summary>
public static class AppLinks
{
    public const string UpdatesVariable = "PITWALL_UPDATE_URL";

    /// <summary>
    /// No build Release, <see cref="UpdatesVariable"/> só vale com HTTPS ou loopback (<see cref="SecureUrl.IsSecure"/>;
    /// decisão 15 da auditoria de 2026-11-27); o Debug aceita qualquer endereço. A variável recusada (no Release, sem HTTPS
    /// nem loopback; nos dois builds, um valor que nem é endereço) leva o app ao endereço morto (<see cref="DeadUpdates"/>),
    /// nunca ao GitHub: quem define a variável é um teste, e um teste com o endereço errado não pode baixar a versão de
    /// verdade (decisões do Guilherme de 2026-11-28). Sem a variável, o GitHub. Os roteiros de <c>tools/qa</c> e o CI usam
    /// o 127.0.0.1, que vale nos dois.
    /// </summary>
#if DEBUG
    public const bool SecureOverridesOnly = false;
#else
    public const bool SecureOverridesOnly = true;
#endif

    /// <summary>As atualizações na porta morta, como nos roteiros, quando a variável é recusada.</summary>
    public static Uri DeadUpdates { get; } = new("http://127.0.0.1:1/releases");

    /// <summary>
    /// Lista de releases do repositório público, de onde vêm as atualizações (docs/01 › Distribuição).
    /// </summary>
    public static Uri? Updates { get; } = UpdatesFor(Environment.GetEnvironmentVariable(UpdatesVariable));

    /// <summary>
    /// A variável definida que este build recusou (<see cref="IsIgnored"/>), para o log da abertura. Só o nome: o valor não
    /// vai para o log.
    /// </summary>
    public static IReadOnlyList<string> IgnoredVariables { get; } =
    [
        .. new[] { UpdatesVariable }.Where(name => IsIgnored(Environment.GetEnvironmentVariable(name))),
    ];

    /// <summary>
    /// As atualizações para o valor de <c>PITWALL_UPDATE_URL</c> (recebido aqui, para os testes não dependerem do
    /// ambiente): sem a variável (nula ou vazia), o repositório público; recusada (<see cref="IsIgnored"/>), o
    /// <see cref="DeadUpdates"/>.
    /// </summary>
    public static Uri UpdatesFor(string? overrideUrl, bool secureOnly = SecureOverridesOnly) =>
        IsIgnored(overrideUrl, secureOnly) ? DeadUpdates
            : Parse(overrideUrl) ?? new Uri("https://api.github.com/repos/Guidcruz/pitwall-hud/releases?per_page=20");

    /// <summary>
    /// A variável existe (não é nula nem vazia) e este build a recusa: o valor não é um endereço, ou, com
    /// <paramref name="secureOnly"/> (o Release), não é HTTPS nem loopback.
    /// </summary>
    public static bool IsIgnored(string? overrideUrl, bool secureOnly = SecureOverridesOnly) =>
        !string.IsNullOrEmpty(overrideUrl)
        && (Parse(overrideUrl) is not { } uri || (secureOnly && !SecureUrl.IsSecure(uri)));

    /// <summary>Site do projeto (Gui Racing Apps). Os endereços das páginas terminam em "/".</summary>
    public static Uri SiteBase { get; } = new("https://guiracing.app/");

    /// <summary>O repositório público do app: o código-fonte (GPL-3.0), as releases e as issues.</summary>
    public static Uri Repository { get; } = new("https://github.com/Guidcruz/pitwall-hud");

    /// <summary>Página do Ko-fi do projeto (o pagamento acontece todo lá, no navegador).</summary>
    public static Uri? Kofi { get; } = new("https://ko-fi.com/guilhermecruz");

    public static Uri? Discord => null;

    /// <summary>
    /// A página de abrir uma issue no repositório público, já no modelo do tipo (<c>bug.yml</c> ou <c>ideia.yml</c>, em
    /// <c>.github/ISSUE_TEMPLATE</c>). Sem o modelo, o GitHub abre o formulário em branco. O app não envia nada: a pessoa
    /// escreve no navegador e, se quiser, anexa o relatório de diagnóstico que salvou na Ajuda.
    /// </summary>
    public static Uri NewIssue(IssueKind kind) =>
        new(Repository + "/issues/new?template=" + (kind == IssueKind.Bug ? "bug.yml" : "ideia.yml"));

    /// <summary>
    /// Página do site no idioma do app: português sem prefixo, inglês e espanhol com /en/ e /es/. Outro idioma abre em inglês.
    /// </summary>
    public static Uri SitePageFor(SitePage page, string language)
    {
        var lang = language.Length >= 2 ? language[..2].ToLowerInvariant() : language;
        var path = (page, lang) switch
        {
            (SitePage.Project, "pt") => "pitwall-hud/",
            (SitePage.Terms, "pt") => "termos/",
            (SitePage.Privacy, "pt") => "privacidade/",
            (SitePage.Project, "es") => "es/pitwall-hud/",
            (SitePage.Terms, "es") => "es/terminos/",
            (SitePage.Privacy, "es") => "es/privacidad/",
            (SitePage.Project, _) => "en/pitwall-hud/",
            (SitePage.Terms, _) => "en/terms/",
            _ => "en/privacy/",
        };
        return new Uri(SiteBase, path);
    }

    private static Uri? Parse(string? value) =>
        value is { Length: > 0 } && Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;
}
