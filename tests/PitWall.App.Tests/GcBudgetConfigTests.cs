using System.IO;
using System.Text.Json;

namespace PitWall.App.Tests;

/// <summary>
/// O orçamento da gen0 (L.8, docs/01 §Desempenho) vai no PitWallHUD.runtimeconfig.json, que o build deste projeto copia
/// do app. Sem a opção, o GC volta ao orçamento que cresce com o cache L3 e o app segura ~10 MB a mais.
/// </summary>
public class GcBudgetConfigTests
{
    [Fact]
    public void App_runtimeconfig_limits_the_gen0_budget_to_5_MB()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "PitWallHUD.runtimeconfig.json");
        File.Exists(path).Should().BeTrue(
            "o build deste projeto copia o PitWallHUD.runtimeconfig.json do app; compile antes: dotnet build PitWallHUD.sln ({0})", path);

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var properties = json.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
        properties.TryGetProperty("System.GC.Gen0MaxBudget", out var budget).Should().BeTrue();
        budget.GetInt64().Should().Be(5 * 1024 * 1024);
    }

    /// <summary>
    /// Os projetos de teste desligam a coleta concorrente para medir alocação exata (Directory.Build.props, 2026-11-19);
    /// o app continua com ela. Se a opção vazar para o app, este teste reprova.
    /// </summary>
    [Fact]
    public void App_runtimeconfig_keeps_the_concurrent_gc()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "PitWallHUD.runtimeconfig.json");
        File.Exists(path).Should().BeTrue(
            "o build deste projeto copia o PitWallHUD.runtimeconfig.json do app; compile antes: dotnet build PitWallHUD.sln ({0})", path);

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var properties = json.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
        properties.TryGetProperty("System.GC.Concurrent", out _).Should().BeFalse(
            "a coleta concorrente só fica desligada nos projetos de teste");
    }
}
