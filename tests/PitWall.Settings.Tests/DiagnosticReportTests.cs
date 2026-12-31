using System.IO.Compression;
using System.Text;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.Settings.Diagnostics;

namespace PitWall.Settings.Tests;

/// <summary>docs/10: o relatório de diagnóstico não contém chave nem dados pessoais.</summary>
public class DiagnosticReportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-diag-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <param name="extraProfiles">Perfis além do "Perfil da Marina".</param>
    private Dictionary<string, string> Build(params string[] extraProfiles)
    {
        var paths = new AppPaths(_root);
        var store = new SettingsStore(paths);
        store.SaveApp(new AppSettings
        {
            UserName = "Marina Costa",
            Backup = new BackupSettings { Folder = @"C:\Users\joaosilva\OneDrive\Backups" },
        });
        store.SaveProfile(Profile.CreateDefault("Perfil da Marina"));
        foreach (var extra in extraProfiles)
            store.SaveProfile(Profile.CreateDefault(extra));
        // Um arquivo qualquer na pasta de dados (o relatório só leva o que lista): não pode ir junto.
        File.WriteAllText(Path.Combine(paths.Root, "segredo.txt"), "SEGREDO-1234");
        Directory.CreateDirectory(paths.Logs);
        File.WriteAllText(Path.Combine(paths.Logs, "pitwall-20261009.log"),
            @"[INF] Dados em C:\Users\joaosilva\Documents\PitWallHUD; usuário joaosilva; nome Marina Costa" + Environment.NewLine);

        var redactor = new Redactor("Marina Costa", "joaosilva", @"C:\Users\joaosilva");
        var bytes = DiagnosticReport.Build(paths, ["PitWall HUD 0.1.0", "Windows 11"], redactor);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var reader = new StreamReader(e.Open(), Encoding.UTF8);
            return reader.ReadToEnd();
        });
    }

    [Fact]
    public void Has_info_settings_profiles_and_logs()
    {
        var files = Build();
        files.Keys.Should().Contain(["info.txt", "settings.json", "logs/pitwall-20261009.log"]);
        files.Keys.Should().Contain(k => k.StartsWith("profiles/"));
        files["info.txt"].Should().Contain("PitWall HUD 0.1.0");
    }

    [Fact]
    public void Leaves_out_other_files_and_personal_data()
    {
        var files = Build();
        files.Keys.Should().NotContain(k => k.Contains("segredo"));
        var all = string.Join("\n", files.Keys.Concat(files.Values));
        all.Should().NotContain("SEGREDO");
        all.Should().NotContain("Marina");
        all.Should().NotContain("joaosilva");
        files["logs/pitwall-20261009.log"].Should().Contain(@"%USERPROFILE%\Documents\PitWallHUD");
        files["settings.json"].Should().Contain("%USERPROFILE%");
    }

    /// <summary>
    /// O Windows não extrai um arquivo com &lt;, &gt;, :, ", \, |, ? ou * no nome; até 2026-11-15 o perfil saía como
    /// "profiles/Perfil da &lt;nome&gt;.json" (o ZipFile do .NET Framework abria o .zip com 0 entradas).
    /// </summary>
    private static readonly char[] WindowsInvalid = ['<', '>', ':', '"', '\\', '|', '?', '*'];

    [Fact]
    public void Every_file_name_can_be_extracted_on_Windows()
    {
        var files = Build();
        foreach (var name in files.Keys)
        {
            var parts = name.Split('/');
            parts.Should().OnlyContain(p => p.Length > 0, $"'{name}' não tem pasta vazia");
            parts.Should().OnlyContain(p => p.IndexOfAny(WindowsInvalid) < 0 && !p.Any(char.IsControl),
                $"'{name}' precisa ser um nome válido no Windows");
        }
    }

    [Fact]
    public void The_profile_file_name_uses_a_marker_valid_on_Windows_and_the_content_keeps_the_original()
    {
        var files = Build();
        files.Keys.Should().Contain("profiles/Perfil da _nome_.json");
        files["profiles/Perfil da _nome_.json"].Should().Contain("Perfil da <nome>");
    }

    /// <summary>
    /// "Perfil da Marina", "Perfil da Costa" e "perfil da Marina Costa" viram o mesmo nome depois do filtro (o último só
    /// difere em maiúsculas, o que o Windows não diferencia): cada um ganha um número, e nenhum se perde.
    /// </summary>
    [Fact]
    public void Profiles_with_the_same_name_after_the_filter_get_a_number()
    {
        var files = Build("Perfil da Costa", "perfil da Marina Costa");
        var profiles = files.Keys.Where(k => k.StartsWith("profiles/")).ToList();

        // Na ordem dos nomes de arquivo, sem diferenciar maiúsculas: "Costa.json", "Marina Costa.json" e "Marina.json" (o
        // espaço vem antes do ponto).
        profiles.Should().Equal("profiles/Perfil da _nome_.json", "profiles/perfil da _nome_ (2).json", "profiles/Perfil da _nome_ (3).json");
        profiles.Select(p => files[p]).Should().OnlyContain(text => text.Contains("da <nome>"));
    }
}
