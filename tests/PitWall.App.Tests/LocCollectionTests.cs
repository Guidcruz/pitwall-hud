using System.IO;

namespace PitWall.App.Tests;

/// <summary>
/// Os testes da antiga tela de Ativação falhavam às vezes na solução inteira (até 2026-11-18): outra classe de teste, rodando ao
/// mesmo tempo, trocava o idioma (<c>Loc.Instance.SetCulture</c>), e o aviso do <c>Loc</c> refazia a lista de PCs da
/// tela na thread dela enquanto o teste lia a lista ("Collection was modified", rótulos repetidos). O idioma é um só no
/// processo: toda classe que troca o idioma, lê textos ou monta uma tela fica na coleção "Loc" (<see cref="LocCollection"/>).
/// </summary>
public class LocCollectionTests
{
    private static readonly string[] SharedLanguageMarks = ["Loc.Instance", "ViewModel(", "WpfHost.Run"];

    [Fact]
    public void Every_test_class_that_touches_the_app_language_is_in_the_loc_collection()
    {
        var folder = Path.Combine(RepoRoot(), "tests", "PitWall.App.Tests");
        var outside = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(Path.GetRelativePath(folder, f)))
            .Where(f => Path.GetFileName(f) != nameof(LocCollectionTests) + ".cs")
            .Select(f => (Name: Path.GetRelativePath(folder, f), Text: File.ReadAllText(f)))
            .Where(f => f.Text.Contains("[Fact") || f.Text.Contains("[Theory"))
            .Where(f => SharedLanguageMarks.Any(f.Text.Contains) && !f.Text.Contains("[Collection(\"Loc\")]"))
            .Select(f => f.Name)
            .ToList();

        outside.Should().BeEmpty("essas classes rodariam junto com as que trocam o idioma");
    }

    private static bool IsBuildOutput(string relativePath)
    {
        var first = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first.Equals("bin", StringComparison.OrdinalIgnoreCase) || first.Equals("obj", StringComparison.OrdinalIgnoreCase);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CLAUDE.md) não encontrada");
    }
}
