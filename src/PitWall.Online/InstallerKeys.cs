namespace PitWall.Online;

/// <summary>
/// Chaves públicas Ed25519 que o app aceita na assinatura do instalador (<see cref="InstallerEd25519"/>; docs/01 ›
/// Distribuição e atualização). É o par do instalador (decisão de 2026-11-24): a privada fica
/// no PC do Guilherme, fora do repositório e do OneDrive, e o <c>build/publish.ps1</c> recebe só o caminho dela.
/// </summary>
public static class InstallerKeys
{
    /// <summary>
    /// Marcador enquanto a chave de produção não foi gerada. Com ele, a lista de produção fica vazia e toda atualização é
    /// recusada; o <c>InstallerKeysTests</c> falha no build Release (o <c>publish.ps1</c> roda os testes em Release) e o
    /// <c>InstallerTool installer-check</c> recusa a chave.
    /// </summary>
    public const string Pending = "PENDENTE: cole aqui a pública do InstallerTool installer-keygen";

    /// <summary>
    /// Só no build Debug: a pública de uma chave de teste descartável (os roteiros de <c>tools/qa</c> geram uma na hora,
    /// assinam o instalador falso e passam a pública ao app por aqui). O build Release ignora a variável.
    /// </summary>
    public const string TestKeyVariable = "PITWALL_UPDATE_KEY";

    /// <summary>
    /// Produção, em base64. Para trocar o par sem perder as atualizações, publique antes uma versão com as duas chaves
    /// nesta lista, assinada com a antiga.
    /// </summary>
    private static readonly string[] ProductionText =
    [
        "9avE7mEddT9MsKSZM2Z9R8wOqTyGki7BGYMmS7BZvKM=", // 25/11/2026, gerada pelo Guilherme (installer-keygen)
    ];

    public static IReadOnlyList<byte[]> Production { get; } = ProductionText.Select(ParseKey).OfType<byte[]>().ToList();

    /// <summary>A chave de produção ainda é o marcador (ou nenhuma é válida).</summary>
    public static bool IsPending => ProductionText.Contains(Pending) || Production.Count == 0;

    /// <summary>As deste build, com a chave de teste do ambiente no Debug.</summary>
    public static IReadOnlyList<byte[]> ForThisBuild { get; } = For(Environment.GetEnvironmentVariable(TestKeyVariable));

    /// <summary>
    /// As deste build para o valor de <see cref="TestKeyVariable"/> (recebido aqui, para os testes não dependerem do
    /// ambiente): no Debug, produção mais a de teste, se for uma chave válida; no Release, só produção.
    /// </summary>
    public static IReadOnlyList<byte[]> For(string? testKey)
    {
#if DEBUG
        return ParseKey(testKey) is { } key ? [.. Production, key] : Production;
#else
        _ = testKey;
        return Production;
#endif
    }

    /// <summary>Uma chave pública em base64 (32 bytes), ou nulo.</summary>
    public static byte[]? ParseKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        try
        {
            var key = Convert.FromBase64String(text.Trim());
            return key.Length == Ed25519.KeySize ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
