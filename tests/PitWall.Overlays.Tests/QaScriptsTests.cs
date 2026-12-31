using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace PitWall.Overlays.Tests;

/// <summary>
/// Os roteiros de <c>tools/qa</c> que abrem o app, lidos como texto, sem rodar nada (L.37, decisão 1 e achado Q8 da
/// auditoria de 27/11). Em 27/11 o <c>perf.ps1</c> mediu o Release de 15/11: o binário velho recusou o perfil de hoje e
/// abriu o padrão, só com o Standings, e a medição foi descartada.
/// </summary>
public class QaScriptsTests
{
    private static readonly string Qa = Path.Combine(FindRepoRoot(), "tools", "qa");

    // Um build de verdade (o comando, não o texto de um aviso "rode dotnet build").
    private static readonly Regex Build = new(@"&\s*dotnet\s+build\b", RegexOptions.IgnoreCase);
    private static readonly Regex Launch = new(@"\bStart-Process\b|ProcessStartInfo", RegexOptions.IgnoreCase);
    private static readonly Regex OpensApp = new(@"PitWallHUD\.exe", RegexOptions.IgnoreCase);
    private static readonly Regex OpensSimulator = new(@"SdkSimulator\.exe", RegexOptions.IgnoreCase);

    // Conferem que o executável existe e param com "rode dotnet build" em vez de compilar. Ficam para depois (nota da
    // L.37): cada um tem travas próprias do ambiente, e o build entra junto com elas.
    private static readonly string[] CheckExeOnly =
        ["app-screens.ps1", "backup-profiles-updates.ps1", "special-cases.ps1"];

    // Abrem o app que o build\publish.ps1 gera: o smoke-publish.ps1, o de artifacts\publish; o update-e2e.ps1, o instalado
    // pelo instalador de verdade dentro do Windows Sandbox (L.41).
    private static readonly string[] PublishedApp = ["smoke-publish.ps1", "update-e2e.ps1"];

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PitWallHUD.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("PitWallHUD.sln not found above " + AppContext.BaseDirectory);
    }

    private static Dictionary<string, string[]> Scripts() =>
        Directory.EnumerateFiles(Qa, "*.ps1").ToDictionary(f => Path.GetFileName(f), File.ReadAllLines);

    private static int FirstLine(string[] lines, Regex pattern) =>
        Array.FindIndex(lines, l => !l.TrimStart().StartsWith('#') && pattern.IsMatch(l));

    private static int FirstLine(string[] lines, string text) =>
        Array.FindIndex(lines, l => !l.TrimStart().StartsWith('#') && l.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static bool BuiltBefore(string[] lines, string project, int launch) =>
        FirstLine(lines, project) is var line && line >= 0 && line < launch;

    [Theory]
    [InlineData("perf.ps1", true)]
    [InlineData("race-launch.ps1", false)]
    public void Measurement_scripts_build_what_they_open_and_say_which_binary(string name, bool simulator)
    {
        var lines = Scripts()[name];
        var launch = FirstLine(lines, Launch);
        var build = FirstLine(lines, Build);

        launch.Should().BeGreaterThan(0, $"{name} abre o app");
        build.Should().BeInRange(0, launch - 1, $"{name} compila antes de abrir");
        FirstLine(lines, @"src\PitWall.App\PitWall.App.csproj").Should().BeInRange(0, launch - 1, $"{name} compila o app");
        if (simulator)
            FirstLine(lines, @"tools\SdkSimulator\SdkSimulator.csproj").Should().BeInRange(0, launch - 1, $"{name} compila o simulador");
        lines.Should().Contain(l => l.Contains("-c $Config", StringComparison.Ordinal) && Build.IsMatch(l),
            $"{name} compila na configuração pedida, a que ele abre");
        lines.Should().Contain(l => l.Contains("RESULTADO: FALHOU (build)", StringComparison.Ordinal));
        // O binário usado: o commit e a data do PitWallHUD.dll, antes de abrir.
        FirstLine(lines, "rev-parse --short HEAD").Should().BeInRange(0, launch - 1, $"{name} diz o commit");
        FirstLine(lines, "PitWallHUD.dll").Should().BeInRange(0, launch - 1, $"{name} diz a data do PitWallHUD.dll");
        // Um perfil recusado (".bad") reprova.
        lines.Should().Contain(l => l.Contains("*.bad", StringComparison.Ordinal), $"{name} procura arquivos .bad");
        lines.Should().Contain(l => l.Contains("perfil recusado: o app abriu o padrão", StringComparison.Ordinal));
    }

    [Fact]
    public void Perf_gives_a_verdict_against_rule_6_and_counts_the_visible_overlays()
    {
        var lines = Scripts()["perf.ps1"];

        // Decisão 25: as metas pela média (CPU de um núcleo e memória privada), a máxima só como informação.
        lines.Should().Contain(l => l.Contains("$k.Average -lt 10", StringComparison.Ordinal));
        lines.Should().Contain(l => l.Contains("$m.Average -lt 80", StringComparison.Ordinal));
        lines.Should().Contain(l => l.Contains("RESULTADO: PASSOU", StringComparison.Ordinal));
        // Decisão 1: as janelas de overlay visíveis do processo em cada amostra.
        foreach (var api in new[] { "EnumWindows", "GetWindowThreadProcessId", "IsWindowVisible" })
            lines.Should().Contain(l => l.Contains(api, StringComparison.Ordinal), $"a contagem usa o {api}");
        lines.Should().Contain(l => l.Contains("[PerfQa]::VisibleOverlays($app.Id)", StringComparison.Ordinal));
    }

    [Fact]
    public void Conference_race_measures_the_first_minutes_without_recording()
    {
        // Decisão do Guilherme de 2026-11-28: a meta da regra 6 vale sem gravação. O race-launch.ps1 só aperta "Gravar"
        // depois de -RecordAfter (padrão 600 s), com o painel minimizado (pausado) e sem teclado; o race-shots.ps1 com
        // -Data separa o trecho sem gravação, que é o da meta.
        var scripts = Scripts();
        var launch = scripts["race-launch.ps1"];
        launch[0].Should().Contain("[int]$RecordAfter = 600");
        var wait = FirstLine(launch, "while ((Get-Date) -lt $at)");
        var press = FirstLine(launch, "InvokePattern]::Pattern).Invoke()");
        wait.Should().BeGreaterThan(0, "espera o tempo sem gravação");
        press.Should().BeGreaterThan(wait, "aperta Gravar só depois da espera");
        FirstLine(launch, "SetWindowVisualState($minimized)").Should().BeInRange(0, wait, "o painel fica minimizado durante a espera");
        launch.Should().NotContain(l => l.Contains("SendKeys", StringComparison.OrdinalIgnoreCase) || l.Contains("keybd_event", StringComparison.OrdinalIgnoreCase),
            "nada de teclado: o foco fica com o jogo");
        scripts["exit-test.ps1"].Should().Contain(l => l.Contains("race-launch.ps1", StringComparison.Ordinal) && l.Contains("-RecordAfter 0", StringComparison.Ordinal),
            "o teste de saída precisa da gravação ligada na hora");

        var shots = scripts["race-shots.ps1"];
        shots[0].Should().Contain("[string]$Data = \"\"");
        shots.Should().Contain(l => l.StartsWith("$header = ", StringComparison.Ordinal) && l.TrimEnd().EndsWith(";gravando\"", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("Stretch-Line \"sem\"", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("$coreAvg -lt 10", StringComparison.Ordinal) && l.Contains("$privAvg -lt 80", StringComparison.Ordinal),
            "o trecho sem gravação dá PASSOU/FALHOU pelas médias");

        // Rodada 4: só conta como gravando um .pwrec criado depois que o race-shots.ps1 começou (uma gravação antiga
        // numa pasta reaproveitada não estraga a S1); o aquecimento de 20 s fica fora das médias e a saída diz; a pasta
        // real inclui a do %OneDrive%; o veredito avisa que o painel minimizado pesa um pouco.
        shots.Should().Contain(l => l.Contains("*.pwrec", StringComparison.Ordinal) && l.Contains("$_.CreationTime -ge $start", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("$warmupSec = 20", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("sem os primeiros $warmupSec s do app", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("$env:OneDrive \"Documentos\\PitWallHUD\"", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("painel de diagnóstico aberto e minimizado", StringComparison.Ordinal)
            && l.Contains("perf.ps1 sem -Record", StringComparison.Ordinal));
        // Teste na tela de 28/11 (no 8b116d8): o race-shots.ps1 abria antes do app, que o race-launch.ps1 ainda
        // compilava, e saía com "o PitWall HUD fechou" e 0 amostras. Agora espera o app aparecer (-AppWaitMin, 5 min),
        // e o "fechou" só vale depois de o app ter sido visto; passado o prazo, sai sem veredito.
        string.Join(" ", shots.Take(3)).Should().Contain("[int]$AppWaitMin = 5");
        shots.Should().ContainSingle(l => l.Contains("o PitWall HUD fechou: fim", StringComparison.Ordinal))
            .Which.TrimStart().Should().StartWith("elseif ($appSeen)", "o \"fechou\" só depois de o app ter sido visto aberto");
        var waiting = FirstLine(shots, "aguardando o PitWall HUD");
        waiting.Should().BeGreaterThan(0);
        waiting.Should().BeGreaterThan(FirstLine(shots, "o PitWall HUD fechou: fim"), "a espera é o ramo de quando o app ainda não foi visto");
        shots.Should().Contain(l => l.Contains("-ge $AppWaitMin", StringComparison.Ordinal) && l.Contains("sem veredito", StringComparison.Ordinal));
        shots.Should().Contain(l => l.Contains("if ($noApp)", StringComparison.Ordinal) && l.Contains("sem veredito", StringComparison.Ordinal));

        // O fechamento do painel não derruba o roteiro, e a janela da frente é conferida antes e depois.
        var close = FirstLine(launch, "WindowPattern]::Pattern).Close()");
        close.Should().BeGreaterThan(0);
        launch.Take(close).Reverse().First(l => l.Trim().Length > 0).Trim().Should().Be("try {", "o Close() do painel fica num try");
        launch.Count(l => l.Contains("[RaceLaunchQa]::GetForegroundWindow()", StringComparison.Ordinal)).Should().Be(2);

        // O teste curto na tela (record-after.ps1): o simulador em "-sim", o race-launch.ps1 com -RecordAfter e o
        // race-shots.ps1 -Data com o simulador no lugar do jogo.
        var test = scripts["record-after.ps1"];
        test.Should().Contain(l => Sets(l, "PITWALL_SDK_SUFFIX"));
        test.Should().Contain(l => l.Contains("race-launch.ps1", StringComparison.Ordinal) && l.Contains("-RecordAfter $RecordAfter", StringComparison.Ordinal));
        test.Should().Contain(l => l.Contains("race-shots.ps1", StringComparison.Ordinal));
        test.Should().Contain(l => l.Contains("\"-GameProcess\", \"SdkSimulator\"", StringComparison.Ordinal) && l.Contains("\"-Data\"", StringComparison.Ordinal));
        test.Should().Contain(l => l.Contains("Remove-Item -Recurse -Force $d, $outDir", StringComparison.Ordinal), "apaga as pastas no fim");
        // O app de verdade do Guilherme, aberto no meio do teste, nunca é fechado: só o pid que o race-launch.ps1
        // imprime, com o executável da build desta pasta; o resto que se fecha é o simulador e o race-shots.ps1.
        test.Where(l => l.Contains(".Kill()", StringComparison.Ordinal)).Should().NotBeEmpty()
            .And.OnlyContain(l => Regex.IsMatch(l, @"\$(testApp|sim|shots)\.Kill\(\)") && !Regex.IsMatch(l, @"\$(p|app)\.Kill\(\)"),
            "só o app de teste, o simulador e o race-shots.ps1");
        test.Should().Contain(l => l.Contains(@"PitWall HUD aberto \(pid (\d+)\)", StringComparison.Ordinal));
        test.Should().Contain(l => l.Contains("$p.Path.StartsWith($buildRoot", StringComparison.Ordinal));
        test.Should().NotContain(l => l.Contains("Get-Process -Name \"PitWallHUD\"", StringComparison.Ordinal),
            "o app não é escolhido pelo nome");
        launch.Should().Contain(l => l.Contains("\"PitWall HUD aberto (pid $($app.Id))", StringComparison.Ordinal),
            "o pid que o record-after.ps1 lê");

        // No perf.ps1, a rodada com -Record é o custo da gravação: sem meta, antes de as metas entrarem no resultado.
        var perf = scripts["perf.ps1"];
        var noGoal = FirstLine(perf, "elseif ($Record) {");
        noGoal.Should().BeGreaterThan(0);
        noGoal.Should().BeLessThan(FirstLine(perf, "$failures.Add(\"CPU média"));
        perf[noGoal].Should().Contain("SEM META");
    }

    [Fact]
    public void Prepare_only_default_leaves_the_profile_to_the_app()
    {
        // A S2 da corrida de conferência (decisões 28 e 29 da auditoria de 27/11): perf.ps1 -PrepareOnly <pasta>
        // -Profile default grava só o settings.json, com a introdução feita (senão o app abre na introdução e o
        // race-launch.ps1 não acha a janela "PitWall HUD"), e nenhum perfil: o app cria o padrão de fábrica ao abrir.
        var lines = Scripts()["perf.ps1"];
        lines.Should().ContainSingle(l => l.Trim() == "$factory = $PrepareOnly -and $Profile -eq \"default\"");
        var settings = lines.Where(l => l.Contains("WriteAllText((Join-Path $data \"settings.json\")", StringComparison.Ordinal)).ToList();
        settings.Should().ContainSingle();
        settings[0].Should().StartWith("[IO.File]::WriteAllText(", "o settings.json é gravado com qualquer -Profile")
            .And.Contain("\"\"onboardingDone\"\": true");
        var profile = lines.Where(l => l.Contains("\"profiles\\Padrão.json\"), $profileJson", StringComparison.Ordinal)).ToList();
        profile.Should().ContainSingle();
        profile[0].Should().StartWith("if (-not $factory) {", "a S2 não grava perfil");
        lines.Should().Contain(l => l.Contains("New-Item -ItemType Directory -Force $(if ($factory) { $data } else { Join-Path $data \"profiles\" })", StringComparison.Ordinal),
            "a S2 não cria nem a pasta profiles");
        lines.Should().Contain(l => l.Contains("if ($factory -and $profileFiles.Count -gt 0)", StringComparison.Ordinal),
            "uma pasta com perfil é recusada, mesmo com -Force: o padrão só nasce sem arquivo");
    }

    [Fact]
    public void No_script_talks_to_the_license_or_the_support_server()
    {
        // GR-020.2: sem licença e sem servidor de apoio. Nenhum roteiro emite licença, abre o servidor de apoio falso ou
        // fala com o servidor (a ativação, o feedback e o mural saíram do app). Desde o GR-020.8 a variável do endereço da
        // API também saiu dos roteiros: o app não a lê, e a trava passou a pedir só as três do ambiente de teste. Os
        // colchetes deixam o próprio teste fora do git grep dos critérios de aceite do GR-020.2 e do GR-020.8 (que procuram
        // esses nomes em tests/).
        var gone = new Regex(@"Licens[e]Tool|FakeSuppor[t]Server|license\.pwli[c]|license-private|/activat[e]|/clai[m]|/feedback|/wall\b" +
                             @"|PITWALL_API_UR[L]",
            RegexOptions.IgnoreCase);
        var offenders = Scripts().SelectMany(s => s.Value.Select((l, i) => (s.Key, Line: i + 1, Text: l)))
            .Where(x => gone.IsMatch(x.Text))
            .Select(x => $"{x.Key}:{x.Line}: {x.Text.Trim()}")
            .ToList();
        offenders.Should().BeEmpty();
    }

    [Fact]
    public void Scripts_that_open_the_app_or_the_simulator_build_them_first()
    {
        var offenders = new List<string>();
        foreach (var (name, lines) in Scripts())
        {
            if (PublishedApp.Contains(name) || CheckExeOnly.Contains(name))
                continue;
            var app = lines.Any(l => OpensApp.IsMatch(l));
            var simulator = lines.Any(l => OpensSimulator.IsMatch(l));
            var launch = FirstLine(lines, Launch);
            if ((!app && !simulator) || launch < 0)
                continue;
            var build = FirstLine(lines, Build);
            if (build < 0 || build > launch)
                offenders.Add($"{name}: sem build antes da linha {launch + 1}");
            if (app && !BuiltBefore(lines, @"src\PitWall.App\PitWall.App.csproj", launch))
                offenders.Add($"{name}: não compila o app antes de abrir");
            if (simulator && !BuiltBefore(lines, @"tools\SdkSimulator\SdkSimulator.csproj", launch))
                offenders.Add($"{name}: não compila o simulador antes de abrir");
        }

        offenders.Should().BeEmpty("um build velho mede e fotografa outra coisa (o perf.ps1 de 27/11)");
        // O exit-test.ps1 abre o app pelo race-launch.ps1, que compila.
        Scripts()["exit-test.ps1"].Should().Contain(l => l.Contains("race-launch.ps1", StringComparison.Ordinal));
    }

    [Fact]
    public void Scripts_that_open_the_app_set_the_test_variables()
    {
        // Achado Q8 da auditoria de 27/11: pasta de dados temporária, atualizações na porta 1 (ou num servidor do próprio
        // roteiro) e a memória "-sim". A corrida de conferência (race-launch.ps1) lê o jogo de verdade: sem o "-sim", de
        // propósito, e nunca o define. O endereço da API saiu da lista no GR-020.2 (o app não o lê mais) e dos roteiros no
        // GR-020.8 (o No_script_talks_to_the_license_or_the_support_server confere).
        var offenders = new List<string>();
        foreach (var (name, lines) in Scripts())
        {
            if (!lines.Any(l => OpensApp.IsMatch(l)))
                continue;
            var wanted = name == "race-launch.ps1"
                ? new[] { "PITWALL_DATA_DIR", "PITWALL_UPDATE_URL" }
                : ["PITWALL_DATA_DIR", "PITWALL_UPDATE_URL", "PITWALL_SDK_SUFFIX"];
            foreach (var variable in wanted)
                if (!lines.Any(l => Sets(l, variable)))
                    offenders.Add($"{name}: não define {variable}");
        }

        offenders.Should().BeEmpty();
        Scripts()["race-launch.ps1"].Should().NotContain(l => Sets(l, "PITWALL_SDK_SUFFIX"),
            "a corrida de conferência lê a memória do jogo");
        // Quem abre o simulador também o põe na memória "-sim".
        foreach (var (name, lines) in Scripts().Where(s => s.Value.Any(l => OpensSimulator.IsMatch(l))))
            lines.Should().Contain(l => Sets(l, "PITWALL_SDK_SUFFIX"), $"{name} abre o simulador");
    }

    [Fact]
    public void Update_rehearsal_installs_only_inside_the_sandbox_without_network()
    {
        // L.41 (decisões do Guilherme de 28/11): o instalador de verdade só roda no Windows Sandbox (no PC ele usaria a
        // pasta, o AppId e o mutex do app de verdade), a rede do Sandbox fica desligada por padrão, e o worktree
        // descartável com a chave de teste nunca é commitado nem enviado.
        var lines = Scripts()["update-e2e.ps1"];
        var code = lines.Where(l => !l.TrimStart().StartsWith('#')).ToList();

        code.Should().Contain(l => l.Trim() == "$SandboxUser = \"WDAGUtilityAccount\"");
        var guard = FirstLine(lines, "if ($env:USERNAME -ne $SandboxUser)");
        guard.Should().BeGreaterThan(0, "o -Inside recusa fora do usuário do Sandbox");
        guard.Should().BeLessThan(FirstLine(lines, "Start-Process -FilePath $setup"), "a trava vem antes do instalador");
        guard.Should().BeLessThan(FirstLine(lines, "New-Object System.Diagnostics.ProcessStartInfo $installExe"), "e antes de abrir o app");

        code.Should().Contain(l => l.Contains("$net = if ($Network) { \"Default\" } else { \"Disable\" }", StringComparison.Ordinal));
        code.Should().Contain(l => l.Contains("<Networking>$net</Networking>", StringComparison.Ordinal));
        code.Should().Contain(l => l.Contains("<ReadOnly>true</ReadOnly>", StringComparison.Ordinal), "os artefatos entram só para leitura");

        // O worktree descartável: --detach (sem branch), nada de commit nem push, e sai sem --force.
        code.Should().Contain(l => l.Contains("\"worktree\", \"add\", \"--detach\"", StringComparison.Ordinal));
        code.Should().NotContain(l => Regex.IsMatch(l, @"""(commit|push)""") || l.Contains("--force", StringComparison.Ordinal));
        // As pastas das chaves de verdade e a pasta de dados real ficam de fora (só pelo prefixo, sem citar a de release).
        code.Should().Contain(l => l.Contains("(Join-Path $env:LOCALAPPDATA \"PitWallHUD\")", StringComparison.Ordinal));
        code.Should().NotContain(l => l.Contains("PitWallHUD-release", StringComparison.OrdinalIgnoreCase));

        // A lista negra de botões, como no backup-profiles-updates.ps1.
        code.Should().Contain(l => l.Contains("'Enviar|Ativar|Perdeu|claim'", StringComparison.Ordinal));
    }

    private static bool Sets(string line, string variable) =>
        Regex.IsMatch(line, $@"(\$env:{variable}\s*=|EnvironmentVariables\[""{variable}""\]\s*=)", RegexOptions.IgnoreCase);
}
