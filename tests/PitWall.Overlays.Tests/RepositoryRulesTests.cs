using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PitWall.Overlays.Tests;

/// <summary>Regras do CLAUDE.md que dá para conferir no código (docs/10 › Checklist).</summary>
public class RepositoryRulesTests
{
    private static readonly string Src = FindSrc();

    private static string FindSrc()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PitWall.Online")))
            dir = dir.Parent;
        return dir is null ? "" : Path.Combine(dir.FullName, "src");
    }

    /// <summary>
    /// O arquivo está numa pasta bin ou obj dentro de <paramref name="root"/>? Olha só o caminho a partir da raiz: um clone
    /// guardado dentro de uma pasta "bin" não pode excluir tudo. O <c>&lt;projeto&gt;_&lt;sufixo&gt;_wpftmp.csproj</c>
    /// também é do build: o WPF o cria ao lado do .csproj do App enquanto compila o XAML, e um <c>dotnet test</c> que
    /// compila e testa junto (sem o <c>--no-build</c>) o achava como um projeto a mais (2 falhas, 27/11).
    /// </summary>
    internal static bool IsBuildOutput(string root, string path) =>
        Path.GetFileNameWithoutExtension(path).EndsWith("_wpftmp", StringComparison.OrdinalIgnoreCase)
        || Path.GetRelativePath(root, path)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .SkipLast(1)
            .Any(dir => dir.Equals("bin", StringComparison.OrdinalIgnoreCase) || dir.Equals("obj", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Code() =>
        Directory.EnumerateFiles(Src, "*.cs", SearchOption.AllDirectories).Where(f => !IsBuildOutput(Src, f));

    private const string Connector = "PitWall.Connectors.IRacing";
    private const string App = "PitWall.App";

    /// <summary>Cada projeto de src/ (lido do disco, assim um projeto novo entra sozinho): versão do .NET e referências.</summary>
    private static readonly Dictionary<string, (string Framework, string[] References)> Projects =
        Directory.EnumerateFiles(Src, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(Src, f))
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => ReadProject(f));

    private static (string Framework, string[] References) ReadProject(string csproj)
    {
        var xml = XDocument.Load(csproj);
        var frameworks = xml.Descendants().Where(e => e.Name.LocalName is "TargetFramework" or "TargetFrameworks")
            .Select(e => $"{e.Name.LocalName}={e.Value.Trim()}")
            .ToList();
        // Um projeto com um só TargetFramework aparece como o valor puro; qualquer outra coisa aparece inteira na falha.
        var framework = frameworks is [var single] && single.StartsWith("TargetFramework=", StringComparison.Ordinal)
            ? single["TargetFramework=".Length..]
            : string.Join("; ", frameworks);
        var references = xml.Descendants().Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension((string?)e.Attribute("Include") ?? ""))
            .Order(StringComparer.Ordinal)
            .ToArray();
        return (framework, references);
    }

    /// <summary>
    /// O grafo combinado (docs/01 › Arquitetura). O Core, as configurações, a rede e as gravações ficam em net10.0 puro:
    /// é isso que os mantém sem WPF (regra 1). Os overlays não conhecem a rede (regra 4). O projeto da licença saiu no
    /// GR-020.2: o app é todo gratuito.
    /// </summary>
    private static readonly Dictionary<string, (string Framework, string[] References)> Expected = new()
    {
        ["PitWall.Core"] = ("net10.0", []),
        ["PitWall.Settings"] = ("net10.0", ["PitWall.Core"]),
        ["PitWall.Online"] = ("net10.0", []),
        ["PitWall.Recording"] = ("net10.0", ["PitWall.Core"]),
        [Connector] = ("net10.0-windows", ["PitWall.Core"]),
        ["PitWall.UI"] = ("net10.0-windows", ["PitWall.Core", "PitWall.Settings"]),
        ["PitWall.Overlays"] = ("net10.0-windows", ["PitWall.Core", "PitWall.Settings", "PitWall.UI"]),
        [App] = ("net10.0-windows",
        [
            Connector, "PitWall.Core", "PitWall.Online", "PitWall.Overlays", "PitWall.Recording", "PitWall.Settings",
            "PitWall.UI",
        ]),
    };

    [Fact]
    public void Network_calls_only_in_PitWall_Online()
    {
        // A internet só para as atualizações (desde o GR-020.2 não há ativação, mural nem envio): tudo passa pelos
        // clientes do PitWall.Online; o App só cria o HttpClient e os entrega.
        var network = new Regex(@"\b(HttpClient|WebClient|WebRequest|HttpRequestMessage|TcpClient|UdpClient|Socket|Dns)\b");
        var allowed = new[] { Path.Combine(Src, "PitWall.Online") + Path.DirectorySeparatorChar, Path.Combine(Src, "PitWall.App", "App.xaml.cs") };
        Code().Where(f => !allowed.Any(a => f.StartsWith(a, StringComparison.OrdinalIgnoreCase)))
            .Where(f => network.IsMatch(File.ReadAllText(f)))
            .Select(Path.GetFileName)
            .Should().BeEmpty();
    }

    [Fact]
    public void No_support_server_left_in_the_app()
    {
        // GR-020.2: sem licença, feedback nem mural, o app não fala com o servidor de suporte (o Supabase) nem lê o
        // endereço dele; a única conexão é a das releases no GitHub. Os colchetes deixam o próprio teste fora do git grep
        // do critério de aceite do GR-020.2.
        var server = new Regex(@"supa[b]ase|functions/v1|PITWALL_API_UR[L]", RegexOptions.IgnoreCase);
        Code().Where(f => server.IsMatch(File.ReadAllText(f)))
            .Select(Path.GetFileName)
            .Should().BeEmpty();
    }

    [Fact]
    public void Project_graph_and_dotnet_versions_are_the_agreed_ones()
    {
        var changes = new List<string>();
        foreach (var name in Projects.Keys.Union(Expected.Keys).Order(StringComparer.Ordinal))
        {
            if (!Expected.TryGetValue(name, out var expected))
            {
                changes.Add($"{name}: projeto novo em src/ ({Projects[name].Framework}; referências: {string.Join(", ", Projects[name].References)})");
                continue;
            }
            if (!Projects.TryGetValue(name, out var actual))
            {
                changes.Add($"{name}: o projeto sumiu de src/");
                continue;
            }
            if (actual.Framework != expected.Framework)
                changes.Add($"{name}: TargetFramework mudou de {expected.Framework} para {actual.Framework}");
            changes.AddRange(actual.References.Except(expected.References).Select(r => $"{name}: referência nova a {r}"));
            changes.AddRange(expected.References.Except(actual.References).Select(r => $"{name}: perdeu a referência a {r}"));
        }

        // Juntas numa linha cada: o BeEmpty de uma lista só mostraria a primeira mudança.
        string.Join(Environment.NewLine, changes).Should().BeEmpty(
            "o grafo de projetos e a versão do .NET são decisão do Guilherme (regras 1, 2 e 4): uma referência ou um " +
            "projeto novo entra primeiro no docs/01-arquitetura.md e no docs/decisoes.md, e só depois neste teste");
    }

    [Fact]
    public void Shared_build_files_do_not_change_the_dotnet_version()
    {
        // O teste acima lê cada .csproj; um TargetFramework ou UseWPF no Directory.Build.* passaria por cima dele.
        var root = Path.GetDirectoryName(Src)!;
        Directory.EnumerateFiles(root, "Directory.Build.*", SearchOption.TopDirectoryOnly)
            .Concat(Directory.EnumerateFiles(Src, "Directory.Build.*", SearchOption.AllDirectories))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"<(TargetFrameworks?|UseWPF|UseWindowsForms)\b"))
            .Select(Path.GetFileName)
            .Should().BeEmpty();
    }

    public static TheoryData<string> ProjectsOtherThanAppAndConnector() =>
        new(Projects.Keys.Where(p => p is not App and not Connector).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(ProjectsOtherThanAppAndConnector))]
    public void Only_the_app_knows_the_iRacing_connector(string project)
    {
        // Overlays leem o RaceSnapshot, nunca o SDK (outros jogos no futuro). Confere também o que vem por tabela: um
        // projeto que referencia outro que conhece o conector também o conhece.
        var seen = new HashSet<string>();
        var pending = new Stack<string>(Projects[project].References);
        while (pending.TryPop(out var next))
        {
            if (!seen.Add(next) || !Projects.TryGetValue(next, out var info))
                continue;
            foreach (var r in info.References)
                pending.Push(r);
        }
        seen.Should().NotContain(Connector, "só o App e o próprio conector conhecem o {0} (regra 2)", Connector);
    }

    [Theory]
    [InlineData(@"C:\bin\repo\src\PitWall.Core\Calc\FuelCalculator.cs", false)]
    [InlineData(@"C:\bin\repo\src\PitWall.App\Objects\MainWindow.xaml", false)]
    [InlineData(@"C:\bin\repo\src\PitWall.App\bin\Debug\net10.0-windows\App.xaml", true)]
    [InlineData(@"C:\bin\repo\src\PitWall.App\obj\Debug\App.g.cs", true)]
    [InlineData(@"C:\bin\repo\src\PitWall.Core\Binary\Reader.cs", false)]
    [InlineData(@"C:\bin\repo\src\PitWall.App\PitWall.App_pmb2mcdm_wpftmp.csproj", true)]
    [InlineData(@"C:\bin\repo\src\PitWall.App\PitWall.App.csproj", false)]
    public void Build_output_is_judged_from_the_root(string path, bool expected) =>
        IsBuildOutput(@"C:\bin\repo\src", path).Should().Be(expected);
}
