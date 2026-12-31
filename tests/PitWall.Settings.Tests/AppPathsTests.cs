using PitWall.Settings;

namespace PitWall.Settings.Tests;

public class AppPathsTests
{
    // Os testes usam AppPaths.For, e não o Default: o Default lê o PITWALL_DATA_DIR, que o ambiente de teste define.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Without_the_variable_the_root_is_PitWallHUD_in_documents(string? dataDir)
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var paths = AppPaths.For(dataDir);
        paths.Root.Should().Be(Path.Combine(documents, "PitWallHUD"));
        paths.IsDefault.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Downloaded_installers_stay_out_of_documents(string? dataDir)
    {
        // Documentos costuma estar no OneDrive: um instalador de dezenas de MB não deve ir junto.
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        AppPaths.For(dataDir).Updates.Should().Be(Path.Combine(local, "PitWallHUD", "updates"));
    }

    [Fact]
    public void With_the_variable_everything_goes_to_that_folder()
    {
        // O ambiente de teste: perfis, logs, licença e o cache na pasta indicada, nada em Documentos.
        var paths = AppPaths.For(@"C:\Temp\pitwall-test");
        paths.Root.Should().Be(@"C:\Temp\pitwall-test");
        paths.Updates.Should().Be(@"C:\Temp\pitwall-test\cache\updates");
        paths.IsDefault.Should().BeFalse();
    }

    [Fact]
    public void Default_reads_the_variable() =>
        AppPaths.Default.Root.Should().Be(AppPaths.For(Environment.GetEnvironmentVariable("PITWALL_DATA_DIR")).Root);

    [Fact]
    public void Subfolders_live_under_root()
    {
        var paths = new AppPaths(@"C:\x");
        paths.Logs.Should().Be(@"C:\x\logs");
        paths.Recordings.Should().Be(@"C:\x\recordings");
        paths.SettingsFile.Should().Be(@"C:\x\settings.json");
        paths.Updates.Should().Be(@"C:\x\cache\updates");
        paths.IsDefault.Should().BeFalse();
    }
}
