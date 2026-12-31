using System.Text.Json;
using System.Text.Json.Serialization;

namespace PitWall.Settings;

/// <summary>Leitura e gravação de JSON das configurações (docs/01 §Persistência).</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = null,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Quanto tempo insistir num arquivo preso por outro programa (antivírus, OneDrive sincronizando).</summary>
    public static readonly TimeSpan RetryFor = TimeSpan.FromSeconds(3);

    private static readonly TimeSpan RetryEvery = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Avisa, com o caminho, antes de cada espera por um arquivo preso (na leitura e na gravação). Só para os testes:
    /// eles soltam o arquivo quando o código já está esperando, e contam as esperas, sem depender de relógio (L.33: no
    /// runner do GitHub, um <c>Task.Delay</c> de 300 ms para soltar o arquivo atrasou mais que os 3 s de espera).
    /// Chamado na thread de quem lê ou grava, só quando o arquivo está preso.
    /// </summary>
    internal static event Action<string>? WaitingForLockedFile;

    /// <summary>
    /// Um arquivo não abriu e a cópia ".bad" foi gravada ao lado dele (caminho do arquivo, motivo): quem chamou segue
    /// com o padrão. O app escreve um aviso no log (L.37, decisão 1 da auditoria de 27/11: em 27/11 um build antigo
    /// recusou o perfil da medição em silêncio e abriu o padrão). Chamado na thread de quem leu.
    /// </summary>
    public static event Action<string, string>? BadCopySaved;

    /// <summary>
    /// Lê o arquivo; se não existir, devolve <paramref name="fallback"/>. Se estiver corrompido, guarda uma cópia
    /// ".bad" ao lado (para diagnóstico) e devolve o padrão, sem derrubar o app. Se outro programa estiver com ele
    /// preso, tenta de novo por <see cref="RetryFor"/>; depois disso a exceção sobe (quem chamou avisa a pessoa), e o
    /// padrão nunca é gravado por cima do arquivo dela.
    /// </summary>
    public static T Load<T>(string path, Func<T> fallback) => Load(path, fallback, RetryFor);

    public static T Load<T>(string path, Func<T> fallback, TimeSpan retryFor) => Load(path, fallback, retryFor, saveBadCopy: true);

    /// <param name="saveBadCopy">
    /// Falso para um arquivo de uma versão mais nova do app que esta não consegue ler: ele não é danificado, e fica como
    /// está, sem a cópia ".bad".
    /// </param>
    public static T Load<T>(string path, Func<T> fallback, TimeSpan retryFor, bool saveBadCopy) =>
        ReadBytes(path, retryFor) is { } json ? FromBytes(json, path, fallback, saveBadCopy) : fallback();

    /// <summary>
    /// O conteúdo do arquivo, com a mesma espera do <see cref="Load{T}(string, Func{T})"/> num arquivo preso; nulo se não
    /// existe. Lido uma vez só: a versão (<see cref="SchemaVersionOf"/>) e o objeto (<see cref="FromBytes"/>) saem dos
    /// mesmos bytes (L.29, revisão 1: a versão lida à parte, sem espera, deixava um arquivo mais novo preso cair no
    /// caminho comum e virar ".bad").
    /// </summary>
    public static byte[]? ReadBytes(string path, TimeSpan retryFor)
    {
        if (!File.Exists(path))
            return null;
        var started = Environment.TickCount64;
        while (true)
        {
            try
            {
                return File.ReadAllBytes(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return null;
            }
            catch (IOException) when (Environment.TickCount64 - started < retryFor.TotalMilliseconds)
            {
                WaitingForLockedFile?.Invoke(path);
                Thread.Sleep(RetryEvery);
            }
        }
    }

    /// <summary>
    /// Monta o objeto; JSON inválido devolve o padrão e, com <paramref name="saveBadCopy"/>, guarda a cópia ".bad" ao lado
    /// de <paramref name="path"/>. Falso para um arquivo de uma versão mais nova do app que esta não entende: ele não está
    /// danificado, e fica como está.
    /// </summary>
    public static T FromBytes<T>(byte[] json, string path, Func<T> fallback, bool saveBadCopy)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(WithoutBom(json), Options) ?? fallback();
        }
        catch (JsonException ex)
        {
            if (saveBadCopy)
            {
                File.WriteAllBytes(path + ".bad", json);
                BadCopySaved?.Invoke(path, Reason(ex));
            }
            return fallback();
        }
    }

    /// <summary>
    /// O motivo de um arquivo não abrir, para o log: a mensagem do leitor de JSON e, se ela não traz, o caminho do campo
    /// (um conversor que recusa um valor dá só a mensagem dele).
    /// </summary>
    private static string Reason(JsonException ex) =>
        ex.Path is { Length: > 0 } field && !ex.Message.Contains(field, StringComparison.Ordinal)
            ? $"{ex.Message} (campo {field})"
            : ex.Message;

    /// <summary>
    /// O "schemaVersion" do JSON, sem montar o objeto (um arquivo de versão mais nova pode nem ser legível por esta).
    /// Nulo se não é JSON ou não tem o campo.
    /// </summary>
    public static int? SchemaVersionOf(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json.AsMemory(WithoutBom(json).Length == json.Length ? 0 : 3));
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("schemaVersion", out var version)
                   && version.TryGetInt32(out var value)
                ? value
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Sem o BOM do UTF-8 (um arquivo editado à mão no Bloco de Notas antigo ou gravado pelo PowerShell 5.1).</summary>
    private static ReadOnlySpan<byte> WithoutBom(byte[] json) =>
        json.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? json.AsSpan(3) : json;

    /// <summary>O "schemaVersion" gravado no arquivo, com a espera de um arquivo preso; nulo se não existe ou não tem.</summary>
    public static int? ReadSchemaVersion(string path) =>
        ReadBytes(path, RetryFor) is { } json ? SchemaVersionOf(json) : null;

    /// <summary>Quantas vezes tentar gravar um arquivo preso por outro programa (antivírus, OneDrive sincronizando).</summary>
    public const int SaveAttempts = 4;

    /// <summary>A espera entre uma tentativa e a próxima: curta, porque a gravação roda na thread da interface.</summary>
    public static readonly TimeSpan SaveRetryEvery = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// Grava num arquivo temporário e troca de uma vez: nunca deixa um JSON pela metade. Se outro programa estiver com o
    /// arquivo preso, tenta de novo (<see cref="SaveAttempts"/> vezes ao todo, com <see cref="SaveRetryEvery"/> entre
    /// elas); depois disso a exceção sobe, e quem chamou avisa a pessoa (decisão 5 da auditoria de 23/11).
    /// </summary>
    public static void SaveAtomic<T>(string path, T value) => SaveAtomic(path, value, SaveAttempts, SaveRetryEvery);

    public static void SaveAtomic<T>(string path, T value, int attempts, TimeSpan retryEvery)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using (var stream = File.Create(temp))
                    JsonSerializer.Serialize(stream, value, Options);
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < attempts)
            {
                WaitingForLockedFile?.Invoke(path);
                Thread.Sleep(retryEvery);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Desistiu: o temporário não fica para trás (o arquivo da pessoa continua como estava).
                try
                {
                    File.Delete(temp);
                }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
                {
                    // Preso também: some na próxima gravação que der certo.
                }
                throw;
            }
        }
    }
}
