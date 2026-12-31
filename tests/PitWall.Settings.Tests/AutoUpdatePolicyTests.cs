using PitWall.Settings;

namespace PitWall.Settings.Tests;

/// <summary>
/// A atualização automática só age na pasta de dados padrão: com <c>PITWALL_DATA_DIR</c> (ambiente de teste), um app de
/// teste instalaria a versão pública por cima do app de verdade (auditoria geral de 2026-11-23, C4).
/// </summary>
public class AutoUpdatePolicyTests
{
    private static readonly UpdateSettings AutoOn = new() { Auto = true };
    private static readonly UpdateSettings AutoOff = new() { Auto = false };

    [Fact]
    public void In_the_default_data_folder_the_option_decides()
    {
        var policy = AutoUpdatePolicy.For(AppPaths.For(null));

        policy.Allowed.Should().BeTrue();
        policy.DisabledReason.Should().BeNull();
        policy.IsOn(AutoOn).Should().BeTrue();
        policy.IsOn(AutoOff).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"C:\Temp\pitwall-test")]
    [InlineData(@"C:\Users\alguem\AppData\Local\Temp\pitwall-perf-123")]
    public void In_a_test_data_folder_it_is_off_even_with_the_option_on(string dataDir)
    {
        var policy = AutoUpdatePolicy.For(AppPaths.For(dataDir));

        policy.Allowed.Should().BeFalse();
        policy.IsOn(AutoOn).Should().BeFalse("o app de teste não baixa nem instala sozinho");
        policy.IsOn(AutoOff).Should().BeFalse();
        policy.DisabledReason.Should().Contain("PITWALL_DATA_DIR", "o log diz por que ficou desligada");
    }

    [Fact]
    public void The_variable_pointing_to_the_default_folder_is_the_default_folder()
    {
        // PITWALL_DATA_DIR com Documentos\PitWallHUD é a pasta de verdade: a regra olha a pasta, não a variável.
        var documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PitWallHUD");

        AutoUpdatePolicy.For(AppPaths.For(documents)).IsOn(AutoOn).Should().BeTrue();
    }

    [Fact]
    public void The_option_is_on_by_default() =>
        new AutoUpdatePolicy(defaultDataFolder: true).IsOn(new UpdateSettings()).Should().BeTrue("docs/03 §6: ligada no padrão");
}
