using PitWall.Settings.Diagnostics;

namespace PitWall.Settings.Tests;

/// <summary>
/// O nome do perfil vai no relatório de diagnóstico (o arquivo de cada perfil) e pode ser o da pessoa: sai pelo
/// redactor (auditoria de 2026-11-02, eixo B, achado 6). Desde o GR-020.2 não há feedback, e o antigo ApplyToName
/// (o nome do perfil no feedback) saiu: os casos dele valem para o Apply.
/// </summary>
public class RedactorTests
{
    private static readonly Redactor Redactor = new("Guilherme Cruz", "joaosilva", @"C:\Users\joaosilva");

    [Theory]
    [InlineData("Guilherme", "<nome>")]
    [InlineData("Perfil do Guilherme", "Perfil do <nome>")]
    [InlineData("Guilherme Cruz", "<nome>")]
    [InlineData("cruz - GT3", "<nome> - GT3")]
    [InlineData("GUILHERME", "<nome>")]
    [InlineData("Guilherme_GT3", "<nome>_GT3")]
    [InlineData("GT3_Guilherme", "GT3_<nome>")]
    [InlineData("GUILHERME 2", "<nome> 2")]
    [InlineData("Guilherme2", "<nome>2")]
    public void Profile_with_the_persons_name_gets_the_marker(string profile, string expected) =>
        Redactor.Apply(profile).Should().Be(expected);

    [Theory]
    [InlineData("joaosilva", "<usuario>")]
    [InlineData("GT3 do joaosilva", "GT3 do <usuario>")]
    [InlineData("joaosilva_spa", "<usuario>_spa")]
    public void Profile_with_the_windows_user_gets_the_marker(string profile, string expected) =>
        Redactor.Apply(profile).Should().Be(expected);

    [Theory]
    [InlineData("GT3 Spa")]
    [InlineData("Padrão")]
    [InlineData("Endurance noite")]
    [InlineData("Cruzeiro")]
    public void Common_profile_goes_unchanged(string profile) =>
        Redactor.Apply(profile).Should().Be(profile);

    /// <summary>O nome curto da introdução não apaga pedaço de outra palavra.</summary>
    [Fact]
    public void Short_name_does_not_cut_other_words()
    {
        var redactor = new Redactor("Al", "joaosilva", @"C:\Users\joaosilva");
        redactor.Apply("GT3 Albacete").Should().Be("GT3 Albacete");
        redactor.Apply("GT3 do Al").Should().Be("GT3 do <nome>");
    }

    /// <summary>A pasta do usuário continua redigida nas três escritas (normal, JSON e com barras normais).</summary>
    [Theory]
    [InlineData(@"C:\Users\joaosilva\Documents", @"%USERPROFILE%\Documents")]
    [InlineData(@"C:\\Users\\joaosilva\\Documents", @"%USERPROFILE%\\Documents")]
    [InlineData("C:/Users/joaosilva/Documents", "%USERPROFILE%/Documents")]
    [InlineData(@"D:\Dados\joaosilva\x", @"D:\Dados\<usuario>\x")]
    public void User_folder_is_still_redacted(string text, string expected) =>
        Redactor.Apply(text).Should().Be(expected);

    /// <summary>No nome de arquivo do diagnóstico, o marcador não pode ter "&lt;" nem "&gt;" (o Windows não extrai).</summary>
    [Theory]
    [InlineData("Perfil do Guilherme.json", "Perfil do _nome_.json")]
    [InlineData("GT3 do joaosilva.json", "GT3 do _usuario_.json")]
    [InlineData("GT3 Spa.json", "GT3 Spa.json")]
    [InlineData("Padrão.json", "Padrão.json")]
    public void File_name_gets_a_marker_valid_on_Windows(string fileName, string expected) =>
        Redactor.ApplyToFileName(fileName).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Without_a_name_in_the_intro_the_profile_goes_unchanged(string? userName) =>
        new Redactor(userName, "joaosilva", @"C:\Users\joaosilva").Apply("GT3 Spa").Should().Be("GT3 Spa");

    [Fact]
    public void Current_user_redactor_takes_the_windows_user_and_folder()
    {
        var redactor = Redactor.ForCurrentUser("Marina Costa");
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        redactor.Apply("Perfil da Marina").Should().Be("Perfil da <nome>");
        if (folder.Length > 0)
            redactor.Apply(folder + @"\Documents").Should().Be(@"%USERPROFILE%\Documents");
        if (Environment.UserName.Length >= 3)
            redactor.Apply("GT3 " + Environment.UserName).Should().Be("GT3 <usuario>");
    }
}
