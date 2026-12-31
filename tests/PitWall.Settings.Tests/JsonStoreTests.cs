namespace PitWall.Settings.Tests;

/// <summary>Arquivo de configurações preso por outro programa (antivírus, OneDrive): docs/11 §Desconexão e falhas.</summary>
public class JsonStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-json-" + Guid.NewGuid().ToString("N"));
    private readonly string _file;

    public JsonStoreTests()
    {
        Directory.CreateDirectory(_root);
        _file = Path.Combine(_root, "settings.json");
        File.WriteAllText(_file, "{ \"schemaVersion\": 2, \"userName\": \"Guilherme\" }");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    public sealed record Doc(int SchemaVersion, string UserName);

    private static Doc Fallback() => new(0, "padrão");

    [Fact]
    public void Locked_file_is_read_as_soon_as_it_is_released()
    {
        // L.33: solto na segunda espera, sem relógio (o Task.Delay(600) atrasou mais que os 3 s numa máquina ocupada).
        Doc doc;
        using (var locked = new LockedFile(_file, releaseAtWait: 2))
        {
            doc = JsonStore.Load<Doc>(_file, Fallback);
            locked.Waits.Should().Be(2, "esperou enquanto o arquivo estava preso e leu logo depois de ele ser solto");
        }

        doc.UserName.Should().Be("Guilherme", "o arquivo foi solto antes de o tempo de espera acabar");
    }

    [Fact]
    public void File_that_stays_locked_is_never_replaced_by_defaults()
    {
        using var hold = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var load = () => JsonStore.Load<Doc>(_file, Fallback, TimeSpan.FromMilliseconds(300));

        load.Should().Throw<IOException>("quem abre o app precisa saber que o arquivo está preso");
        hold.Dispose();
        File.ReadAllText(_file).Should().Contain("Guilherme");
        File.Exists(_file + ".bad").Should().BeFalse("preso não é corrompido");
    }

    [Fact]
    public void Corrupt_file_is_kept_as_bad_and_defaults_are_used()
    {
        File.WriteAllText(_file, "{ isso não é json");

        var doc = JsonStore.Load<Doc>(_file, Fallback);

        doc.UserName.Should().Be("padrão");
        File.Exists(_file + ".bad").Should().BeTrue();
    }

    [Fact]
    public void Bad_copy_is_reported_with_the_file_and_the_reason()
    {
        // L.37 (decisão 1 da auditoria de 27/11): o perfil recusado virava ".bad" em silêncio, e a medição de 27/11 mediu
        // o padrão sem ninguém saber. O app escreve o aviso no log a partir deste evento.
        const string broken = "{ \"schemaVersion\": 2, \"userName\": }";
        File.WriteAllText(_file, broken);
        var reported = new List<(string Path, string Reason)>();
        void Collect(string path, string reason)
        {
            if (path == _file)
                lock (reported)
                    reported.Add((path, reason));
        }

        JsonStore.BadCopySaved += Collect;
        try
        {
            JsonStore.Load<Doc>(_file, Fallback);
        }
        finally
        {
            JsonStore.BadCopySaved -= Collect;
        }

        reported.Should().ContainSingle().Which.Path.Should().Be(_file, "o aviso diz qual arquivo não abriu");
        File.ReadAllText(_file + ".bad").Should().Be(broken, "a cópia é o arquivo como estava");
        reported[0].Reason.Should().Contain("$.userName", "o motivo diz em que campo a leitura parou");
    }

    [Fact]
    public void Value_this_version_cannot_convert_is_reported_with_the_field()
    {
        // O caso de 27/11: JSON válido, mas um campo com um valor que esta versão não entende.
        File.WriteAllText(_file, "{ \"schemaVersion\": \"dois\", \"userName\": \"Guilherme\" }");
        var reasons = new List<string>();
        void Collect(string path, string reason)
        {
            if (path == _file)
                lock (reasons)
                    reasons.Add(reason);
        }

        JsonStore.BadCopySaved += Collect;
        try
        {
            JsonStore.Load<Doc>(_file, Fallback).UserName.Should().Be("padrão");
        }
        finally
        {
            JsonStore.BadCopySaved -= Collect;
        }

        reasons.Should().ContainSingle().Which.Should().Contain("$.schemaVersion");
    }

    [Fact]
    public void Nothing_is_reported_without_a_bad_copy()
    {
        // Arquivo bom, arquivo que não existe e arquivo de versão mais nova que esta não lê (sem ".bad"): nenhum aviso.
        var missing = Path.Combine(_root, "nao-existe.json");
        var newer = Path.Combine(_root, "mais-nova.json");
        File.WriteAllText(newer, "{ isso não é json");
        var reported = new List<string>();
        void Collect(string path, string reason)
        {
            if (path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
                lock (reported)
                    reported.Add(path);
        }

        JsonStore.BadCopySaved += Collect;
        try
        {
            JsonStore.Load<Doc>(_file, Fallback).UserName.Should().Be("Guilherme");
            JsonStore.Load<Doc>(missing, Fallback);
            JsonStore.Load<Doc>(newer, Fallback, JsonStore.RetryFor, saveBadCopy: false);
        }
        finally
        {
            JsonStore.BadCopySaved -= Collect;
        }

        reported.Should().BeEmpty();
        File.Exists(newer + ".bad").Should().BeFalse();
    }
}
