using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PitWall.Settings.Diagnostics;

/// <summary>
/// Tira dados pessoais de um texto: a pasta do usuário do Windows (também escrita em JSON, com barras duplas), o nome
/// do usuário do Windows e o nome da introdução (docs/10: "relatório de diagnóstico não contém chave nem dados pessoais").
/// </summary>
public sealed class Redactor
{
    private readonly List<(Regex Pattern, string Replacement)> _rules = new();

    public Redactor(string? userName, string windowsUser, string userProfileFolder)
    {
        if (userProfileFolder.Length > 0)
        {
            Add(Regex.Escape(userProfileFolder), "%USERPROFILE%");
            Add(Regex.Escape(userProfileFolder.Replace(@"\", @"\\")), "%USERPROFILE%");
            Add(Regex.Escape(userProfileFolder.Replace('\\', '/')), "%USERPROFILE%");
        }
        if (windowsUser.Length >= 3)
            Add(Word(windowsUser), "<usuario>");
        if (!string.IsNullOrWhiteSpace(userName))
        {
            Add(Word(userName.Trim()), "<nome>");
            foreach (var part in userName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length >= 3))
                Add(Word(part), "<nome>");
        }
    }

    /// <summary>
    /// A palavra sem letra colada antes nem depois. O "\b" trataria "_" e dígitos como letra e deixaria passar
    /// "Guilherme_GT3" e "Guilherme2"; o limite só de letras ainda não pega "Cruz" dentro de "Cruzeiro". Fica de fora o
    /// nome colado a outra palavra sem separador ("GuilhermeRacing").
    /// </summary>
    private static string Word(string text) => $@"(?<!\p{{L}}){Regex.Escape(text)}(?!\p{{L}})";

    /// <summary>
    /// O redactor deste PC: o nome da introdução, o usuário do Windows e a pasta do usuário, para o relatório de
    /// diagnóstico (o texto e os nomes dos arquivos dos perfis).
    /// </summary>
    public static Redactor ForCurrentUser(string? userName) =>
        new(userName, Environment.UserName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public string Apply(string text)
    {
        foreach (var (pattern, replacement) in _rules)
            text = pattern.Replace(text, replacement);
        return text;
    }

    /// <summary>
    /// Um nome de arquivo sem dados pessoais e que o Windows aceita ao extrair o .zip: os marcadores "&lt;nome&gt;" e
    /// "&lt;usuario&gt;" viram "_nome_" e "_usuario_" (o mesmo "_" do <c>SettingsStore.ProfilePath</c>). A lista é a
    /// do Windows, fixa, e não a do sistema que monta o .zip: quem extrai é o Windows.
    /// </summary>
    public string ApplyToFileName(string fileName) =>
        string.Concat(Apply(fileName).Select(c => c < ' ' || WindowsInvalidFileNameChars.Contains(c) ? '_' : c));

    private const string WindowsInvalidFileNameChars = "<>:\"/\\|?*";

    private void Add(string pattern, string replacement) =>
        _rules.Add((new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), replacement));
}

/// <summary>
/// Ajuda › Gerar relatório de diagnóstico (docs/03 §5): um .zip com informações do sistema, configurações, perfis e o
/// log das últimas sessões, sem o nome nem a pasta do usuário. O app não envia o arquivo: a pessoa o salva e, se
/// quiser, anexa a uma issue no GitHub.
/// </summary>
public static class DiagnosticReport
{
    public const int MaxLogFiles = 3;

    /// <summary>Do fim de cada log, no máximo isso: o .zip fica pequeno para anexar a uma issue no GitHub.</summary>
    public const int MaxLogBytes = 2 * 1024 * 1024;

    public static byte[] Build(AppPaths paths, IReadOnlyList<string> systemInfo, Redactor redactor)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "info.txt", redactor.Apply(string.Join(Environment.NewLine, systemInfo)));

            // Configurações sem o nome; a pasta do backup automático passa pelo redactor.
            // Sem a cópia ".bad": montar o relatório não mexe nos arquivos da pessoa (um settings.json de versão mais nova
            // que esta não entende viraria ".bad" e sobrescreveria um ".bad" que já estava lá; revisão 1 da L.29).
            var read = JsonStore.Load(paths.SettingsFile, () => new AppSettings(), JsonStore.RetryFor, saveBadCopy: false);
            var settings = read with { UserName = "" };
            Add(zip, "settings.json", redactor.Apply(JsonSerializer.Serialize(settings, JsonStore.Options)));

            if (Directory.Exists(paths.Profiles))
            {
                // Dois perfis podem virar o mesmo nome depois do filtro ("Perfil do Guilherme" e "Perfil do Cruz" viram
                // "Perfil do _nome_"): o segundo ganha " (2)", sem diferenciar maiúsculas, como o Windows ao extrair.
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.EnumerateFiles(paths.Profiles, "*.json").Order(StringComparer.OrdinalIgnoreCase))
                {
                    var name = UniqueName(redactor.ApplyToFileName(Path.GetFileName(file)), used);
                    Add(zip, "profiles/" + name, redactor.Apply(ReadShared(file, int.MaxValue)));
                }
            }

            if (Directory.Exists(paths.Logs))
            {
                var logs = new DirectoryInfo(paths.Logs).EnumerateFiles("*.log")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Take(MaxLogFiles);
                foreach (var log in logs)
                    Add(zip, "logs/" + log.Name, redactor.Apply(ReadShared(log.FullName, MaxLogBytes)));
            }
            // Gravações, traçados e qualquer outro arquivo da pasta ficam de fora de propósito.
        }
        return buffer.ToArray();
    }

    /// <summary>O nome, ou "nome (2).json", "nome (3).json"… quando ele já foi usado.</summary>
    private static string UniqueName(string name, HashSet<string> used)
    {
        var unique = name;
        for (var n = 2; !used.Add(unique); n++)
            unique = $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}";
        return unique;
    }

    /// <summary>Lê mesmo com o arquivo aberto pelo log; arquivos grandes, só o fim.</summary>
    private static string ReadShared(string path, int maxBytes)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > maxBytes)
            stream.Seek(-maxBytes, SeekOrigin.End);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(text);
    }
}
