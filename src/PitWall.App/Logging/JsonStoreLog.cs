using System.IO;
using PitWall.Settings;
using Serilog;

namespace PitWall.App.Logging;

/// <summary>
/// O arquivo de configurações que não abriu vai para o log (L.37, decisão 1 da auditoria de 27/11): o
/// <see cref="JsonStore"/> guarda a cópia ".bad" e o app segue com o padrão, e sem esta linha isso acontecia em silêncio
/// (em 27/11 um build antigo recusou o perfil da medição e abriu só o Standings). Só o nome dos arquivos, como os outros
/// avisos do store.
/// </summary>
public static class JsonStoreLog
{
    /// <summary>O que assina o <see cref="JsonStore.BadCopySaved"/>: um aviso no <paramref name="log"/> para cada ".bad".</summary>
    public static Action<string, string> WarnTo(ILogger log) => (path, reason) =>
        log.Warning("{File} não abriu ({Reason}): a cópia ficou em {Copy}, e o app seguiu com o padrão no lugar dele",
            Path.GetFileName(path), reason, Path.GetFileName(path) + ".bad");
}
