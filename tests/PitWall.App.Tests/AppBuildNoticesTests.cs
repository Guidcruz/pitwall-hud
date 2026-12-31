using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PitWall.App.Tests;

/// <summary>
/// Cada pacote que vai junto do app, inclusive os que vêm por tabela (transitivos), está no THIRD-PARTY-NOTICES.txt com a
/// versão certa. Fica aqui, e não no PitWall.Overlays.Tests, porque este projeto referencia o app: o build compila o
/// app antes e copia o PitWallHUD.deps.json para a pasta dos testes, então o arquivo existe em qualquer configuração.
/// </summary>
public class AppBuildNoticesTests
{
    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "THIRD-PARTY-NOTICES.txt")))
            dir = dir.Parent;
        return dir?.FullName ?? "";
    }

    [Fact]
    public void Lists_every_package_in_the_app_build()
    {
        var deps = Path.Combine(AppContext.BaseDirectory, "PitWallHUD.deps.json");
        File.Exists(deps).Should().BeTrue(
            "o build deste projeto copia o PitWallHUD.deps.json do app; compile antes: dotnet build PitWallHUD.sln ({0})", deps);
        var notices = File.ReadAllText(Path.Combine(FindRoot(), "THIRD-PARTY-NOTICES.txt"));

        // Só o que tem DLL de execução: analisadores (MessagePackAnalyzer) ficam na compilação.
        using var json = JsonDocument.Parse(File.ReadAllText(deps));
        var libraries = json.RootElement.GetProperty("libraries");
        var packages = json.RootElement.GetProperty("targets").EnumerateObject().First().Value.EnumerateObject()
            .Where(p => libraries.GetProperty(p.Name).GetProperty("type").GetString() == "package"
                        && p.Value.TryGetProperty("runtime", out _))
            .Select(p => p.Name.Split('/'))
            .ToList();

        packages.Should().NotBeEmpty();
        packages.Where(p => !Regex.IsMatch(notices, $@"(?m)^\s+{Regex.Escape(p[0])}\s+{Regex.Escape(p[1])}\s"))
            .Select(p => $"{p[0]} {p[1]}")
            .Should().BeEmpty("cada pacote do build do app vai no THIRD-PARTY-NOTICES.txt com a versão (regra 7)");
    }
}
