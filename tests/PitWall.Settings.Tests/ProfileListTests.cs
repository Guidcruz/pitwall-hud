using PitWall.Settings;

namespace PitWall.Settings.Tests;

/// <summary>
/// A lista de perfis não relê os arquivos que não mudaram (auditoria de 2026-11-23, C12): o que se vê na lista é o
/// mesmo de antes, e um arquivo novo, mudado, gravado ou excluído aparece como está no disco.
/// </summary>
public sealed class ProfileListTests : IDisposable
{
    private static readonly DateTime First = new(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Second = new(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-list-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public ProfileListTests()
    {
        _store = new SettingsStore(new AppPaths(_root));
        Directory.CreateDirectory(Path.Combine(_root, "profiles"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string ProfileFile(string name) => Path.Combine(_root, "profiles", name + ".json");

    private static Profile Named(string name, DateTime lastUsed) => Profile.CreateDefault(name) with { LastUsedUtc = lastUsed };

    [Fact]
    public void An_unchanged_profile_is_not_read_again()
    {
        // Com o arquivo preso por outro programa, a lista de antes esperava 3 s e dava erro (JsonStore.ReadBytes).
        _store.SaveProfile(Named("GT3", First)).Should().BeTrue();
        _store.LoadAllProfiles().Single().LastUsedUtc.Should().Be(First);

        using (new FileStream(ProfileFile("GT3"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            _store.LoadAllProfiles().Single().LastUsedUtc.Should().Be(First, "vale o perfil já lido; o arquivo nem é aberto");
    }

    [Fact]
    public void A_profile_changed_outside_the_app_is_read_again()
    {
        _store.SaveProfile(Named("GT3", First));
        _store.LoadAllProfiles();

        JsonStore.SaveAtomic(ProfileFile("GT3"), Named("GT3", Second));
        File.SetLastWriteTimeUtc(ProfileFile("GT3"), DateTime.UtcNow.AddSeconds(5));

        _store.LoadAllProfiles().Single().LastUsedUtc.Should().Be(Second);
    }

    [Fact]
    public void A_profile_saved_by_the_store_is_read_again_even_with_the_same_date_and_size()
    {
        _store.SaveProfile(Named("GT3", First));
        _store.LoadAllProfiles();
        var info = new FileInfo(ProfileFile("GT3"));
        var (written, length) = (info.LastWriteTimeUtc, info.Length);

        _store.SaveProfile(Named("GT3", Second)).Should().BeTrue();
        File.SetLastWriteTimeUtc(ProfileFile("GT3"), written);
        new FileInfo(ProfileFile("GT3")).Length.Should().Be(length, "o teste precisa do mesmo tamanho");

        _store.LoadAllProfiles().Single().LastUsedUtc.Should().Be(Second, "gravar pelo store esquece o que foi lido");
    }

    [Fact]
    public void New_and_removed_files_show_up_as_they_are()
    {
        _store.SaveProfile(Named("GT3", First));
        _store.LoadAllProfiles().Select(p => p.Name).Should().Equal("GT3");

        JsonStore.SaveAtomic(ProfileFile("F1600"), Named("F1600", Second));
        _store.LoadAllProfiles().Select(p => p.Name).Should().Equal("F1600", "GT3");

        File.Delete(ProfileFile("GT3"));
        _store.LoadAllProfiles().Select(p => p.Name).Should().Equal("F1600");

        _store.DeleteProfile("F1600").Should().BeTrue();
        _store.LoadAllProfiles().Should().BeEmpty();
    }

    [Fact]
    public void A_profile_that_could_not_be_read_is_read_again_next_time()
    {
        // Um perfil novo preso o tempo todo dá o erro de sempre depois da espera (docs/11), e nada fica guardado.
        JsonStore.SaveAtomic(ProfileFile("GT3"), Named("GT3", First));

        using (new FileStream(ProfileFile("GT3"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            _store.Invoking(s => s.LoadAllProfiles()).Should().Throw<IOException>();

        _store.LoadAllProfiles().Single().LastUsedUtc.Should().Be(First, "a leitura que não deu não fica guardada");
    }

    [Fact]
    public void A_newer_profile_in_the_list_is_reported_once_and_stays_newer()
    {
        var newer = new List<string>();
        _store.NewerVersionFound += (path, _) => newer.Add(path);
        JsonStore.SaveAtomic(ProfileFile("Futuro"), Named("Futuro", First) with { SchemaVersion = Profile.CurrentSchemaVersion + 1 });

        _store.LoadAllProfiles().Single().SchemaVersion.Should().Be(Profile.CurrentSchemaVersion + 1);
        _store.LoadAllProfiles().Single().SchemaVersion.Should().Be(Profile.CurrentSchemaVersion + 1);

        newer.Should().ContainSingle(p => p.EndsWith("Futuro.json", StringComparison.Ordinal));
        _store.NewerVersionFiles.Should().ContainSingle();
    }
}
