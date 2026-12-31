using PitWall.Connectors.IRacing;
using PitWall.Core.Abstractions;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// A janela do jogo para a "Tela dos overlays" (L.20): só o conector sabe qual é (regra 2); o resto do app recebe um
/// retângulo neutro. Sem o jogo, o roteiro tools/qa/fake-game.ps1 abre uma janela com o título que o conector procura
/// quando PITWALL_SDK_SUFFIX está definido.
/// </summary>
public class GameWindowTests
{
    [Fact]
    public void Fake_game_script_opens_the_window_the_connector_looks_for()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "tools", "qa", "fake-game.ps1"));
        script.Should().Contain($"$form.Text = \"{GameWindow.SimWindowTitle}-sim\"");

        // O game-screen.ps1 espera essa janela antes de abrir o app, procurando como o conector: FindWindowW com a classe
        // nula pelo C# (o PowerShell troca $null por "" num parâmetro string, e a busca não achava nada, 2026-11-16),
        // visível e não minimizada. E passa o caminho do fake-game.ps1 entre aspas: o Start-Process do PowerShell 5.1
        // não põe aspas, e a pasta do repositório tem espaço.
        var runner = File.ReadAllText(Path.Combine(RepoRoot(), "tools", "qa", "game-screen.ps1"));
        runner.Should().Contain($"SimGameWindow(\"{GameWindow.SimWindowTitle}-sim\")");
        runner.Should().Contain("FindWindowW(null, title)").And.Contain("IsIconic(h)").And.Contain("IsWindowVisible(h)");
        runner.Should().NotContain("FindWindowW($null", "o $null vira \"\" e a busca não acha a janela");
        runner.Should().Contain("'\"' + (Join-Path $PSScriptRoot \"fake-game.ps1\") + '\"'");
        // E confere que o conector do app achou o jogo, pela linha do log.
        runner.Should().Contain("Select-String \"Jogo na tela\"");
    }

    [Fact]
    public void Process_name_is_the_one_the_qa_scripts_check()
    {
        // O mesmo nome que os roteiros de tools/qa conferem antes de abrir o app ("nunca com o jogo aberto").
        GameWindow.ProcessName.Should().Be("iRacingSim64DX11");
        File.ReadAllText(Path.Combine(RepoRoot(), "tools", "qa", "edit-mode.ps1")).Should().Contain(GameWindow.ProcessName);
    }

    [Fact]
    public void Connectors_without_a_game_window_say_so()
    {
        // Gravações e prévias não têm janela: a interface responde nulo sem cada conector precisar implementar.
        ITelemetryConnector connector = new NoWindow();
        connector.FindGameWindow().Should().BeNull();
        // E quem tem janela (o conector do jogo sobrescreve) responde pela interface, que é como o app pergunta.
        ITelemetryConnector withWindow = new WithWindow();
        withWindow.FindGameWindow().Should().Be(new ScreenRect(-343, 1440, 5120, 1440));
    }

    private sealed class WithWindow : NoWindowBase
    {
        public override ScreenRect? FindGameWindow() => new ScreenRect(-343, 1440, 5120, 1440);
    }

    private sealed class NoWindow : NoWindowBase;

    private abstract class NoWindowBase : Core.Telemetry.TelemetryConnectorBase
    {
        protected NoWindowBase()
            : base(SystemClock.Instance)
        {
        }

        public override string GameId => "none";
        public override string GameName => "None";
        public override Core.Model.ConnectorCapabilities Capabilities => default;
        public override void Start() { }
        public override void Stop() { }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CLAUDE.md) não encontrada");
    }
}
