using System.Reflection;
using System.Runtime.CompilerServices;

namespace PitWall.Connectors.IRacing.Session;

/// <summary>
/// Recorta o YAML do SessionInfo antes do YamlDotNet: fica só com as chaves que o <see cref="SessionInfoDocument"/>
/// lê (a árvore sai das próprias classes, então campo novo lá já entra aqui) e põe entre aspas os textos livres.
/// No jogo o YAML volta a cada ~5 s com ResultsPositions, CameraInfo, CarSetup, temperaturas e contadores de
/// incidente que não usamos; recortado, o texto só muda quando muda o que importa, e o parse fica bem menor
/// (docs/01 §Desempenho, docs/06). Linha a linha com spans, sem regex e sem alocar: escreve num
/// <see cref="YamlBuffer"/> reaproveitado.
/// </summary>
internal static class SessionInfoYamlFilter
{
    /// <summary>Mais que a profundidade da árvore (raiz → DriverInfo → Drivers → campo).</summary>
    private const int MaxDepth = 8;

    // Campos de texto livre que o iRacing não põe entre aspas e que podem ter ':' '#' '{' etc.
    private static readonly HashSet<string> FreeTextKeys = new(StringComparer.Ordinal)
    {
        "UserName", "TeamName", "AbbrevName", "Initials", "CarScreenName", "CarScreenNameShort",
        "CarClassShortName", "TrackDisplayName", "TrackDisplayShortName", "TrackConfigName", "TrackName",
        "TrackCity", "TrackCountry", "SeriesName", "SessionName", "ClubName", "DivisionName", "FlairName",
        "CarDesignStr", "HelmetDesignStr", "SuitDesignStr", "CarNumberDesignStr", "CarSponsor_1", "CarSponsor_2",
    };

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> FreeText =
        FreeTextKeys.GetAlternateLookup<ReadOnlySpan<char>>();

    private static readonly Node Root = Node.From(typeof(SessionInfoDocument));

    /// <summary>Versão em texto, para os testes e para quem tem o YAML numa string.</summary>
    public static string Crop(string yaml)
    {
        var output = new YamlBuffer(yaml.Length / 2);
        Crop(yaml, output);
        return output.Span.ToString();
    }

    /// <summary>Escreve em <paramref name="output"/> (zerado antes) o YAML recortado, com '\n' no fim de cada linha.</summary>
    public static void Crop(ReadOnlySpan<char> yaml, YamlBuffer output)
    {
        output.Clear();
        var frames = new Frames();
        frames[0] = new Frame(-1, Root);
        var depth = 1;
        // Coluna da chave descartada cujas linhas mais fundas (filhos, itens de lista) também saem; -1: nenhuma.
        var skipColumn = -1;

        var rest = yaml;
        while (!rest.IsEmpty)
        {
            var newline = rest.IndexOf('\n');
            var line = newline >= 0 ? rest[..newline] : rest;
            rest = newline >= 0 ? rest[(newline + 1)..] : default;
            if (!line.IsEmpty && line[^1] == '\r')
                line = line[..^1];

            var indent = CountSpaces(line);
            if (indent == line.Length)
                continue;
            var content = line[indent..];
            if (indent == 0 && (content.StartsWith("---") || content.StartsWith("...")))
            {
                AppendLine(output, line);
                depth = 1;
                skipColumn = -1;
                continue;
            }

            // Item de lista ("- CarIdx: 3"): a chave conta pela coluna dela, não pela do traço.
            var dash = content[0] == '-' && (content.Length == 1 || content[1] == ' ');
            var keyStart = dash ? indent + 1 + CountSpaces(line[(indent + 1)..]) : indent;
            var column = keyStart;

            if (skipColumn >= 0)
            {
                if (column > skipColumn)
                    continue;
                skipColumn = -1;
            }
            while (depth > 1 && frames[depth - 1].Column >= column)
                depth--;

            var keyLength = KeyLength(line[keyStart..]);
            if (keyLength == 0)
            {
                // Não é "chave: valor" (o jogo não manda isso). Na coluna 0 não é de nenhuma seção que lemos: sai com
                // o que estiver abaixo. Mais para dentro fica como veio, como antes do recorte.
                if (column == 0)
                    skipColumn = 0;
                else
                    AppendLine(output, line);
                continue;
            }

            var key = line.Slice(keyStart, keyLength);
            if (frames[depth - 1].Node.TryGet(key, out var node))
            {
                AppendKeyValue(output, line, keyStart, keyLength);
                if (!node.IsLeaf && depth < MaxDepth)
                    frames[depth++] = new Frame(column, node);
                continue;
            }

            // Chave que não lemos: sai com tudo que está abaixo dela. Num item de lista, o traço fica (com a chave
            // vazia, que o YamlDotNet ignora), senão os campos seguintes do item cairiam no item anterior.
            if (dash)
            {
                output.Append(line[..keyStart]);
                output.Append(key);
                output.Append(":\n");
            }
            skipColumn = column;
        }
    }

    private static void AppendKeyValue(YamlBuffer output, ReadOnlySpan<char> line, int keyStart, int keyLength)
    {
        var key = line.Slice(keyStart, keyLength);
        var afterColon = line[(keyStart + keyLength + 1)..];
        if (!FreeText.Contains(key) || afterColon.IsEmpty)
        {
            AppendLine(output, line);
            return;
        }

        // Põe entre aspas simples os valores de texto livre, para nomes como "Team: A #1" não quebrarem o YAML.
        var value = afterColon.TrimStart(" \t").TrimEnd();
        if (value.IsEmpty || (value.Length >= 2 && value[0] == value[^1] && value[0] is '\'' or '"'))
        {
            AppendLine(output, line);
            return;
        }
        output.Append(line[..keyStart]);
        output.Append(key);
        output.Append(": '");
        while (true)
        {
            var quote = value.IndexOf('\'');
            if (quote < 0)
                break;
            output.Append(value[..(quote + 1)]);
            output.Append('\'');
            value = value[(quote + 1)..];
        }
        output.Append(value);
        output.Append("'\n");
    }

    private static void AppendLine(YamlBuffer output, ReadOnlySpan<char> line)
    {
        output.Append(line);
        output.Append('\n');
    }

    private static int CountSpaces(ReadOnlySpan<char> text)
    {
        var i = 0;
        while (i < text.Length && text[i] == ' ')
            i++;
        return i;
    }

    /// <summary>Tamanho da chave em "Chave: valor" ou "Chave:"; 0 se a linha não for assim.</summary>
    private static int KeyLength(ReadOnlySpan<char> text)
    {
        var i = 0;
        while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
            i++;
        if (i == 0 || i >= text.Length || text[i] != ':')
            return 0;
        return i + 1 == text.Length || text[i + 1] is ' ' or '\t' ? i : 0;
    }

    private readonly record struct Frame(int Column, Node Node);

    [InlineArray(MaxDepth)]
    private struct Frames
    {
        private Frame _element;
    }

    /// <summary>As chaves que o documento lê num nível do YAML; folha quando é um texto.</summary>
    internal sealed class Node
    {
        private static readonly Node Leaf = new(new Dictionary<string, Node>(StringComparer.Ordinal));

        private readonly Dictionary<string, Node>.AlternateLookup<ReadOnlySpan<char>> _children;

        private Node(Dictionary<string, Node> children)
        {
            _children = children.GetAlternateLookup<ReadOnlySpan<char>>();
            IsLeaf = children.Count == 0;
        }

        public bool IsLeaf { get; }

        public bool TryGet(ReadOnlySpan<char> key, out Node node) => _children.TryGetValue(key, out node!);

        /// <summary>
        /// As propriedades da classe viram as chaves (o YamlDotNet usa os nomes como estão). Só texto, classe e
        /// <c>List&lt;classe&gt;</c>, como no <see cref="SessionInfoDocument"/>: outro tipo (número, array, dicionário,
        /// lista de textos) quebra aqui, na carga do app e nos testes, em vez de virar um recorte errado.
        /// </summary>
        public static Node From(Type type)
        {
            var children = new Dictionary<string, Node>(StringComparer.Ordinal);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var propertyType = property.PropertyType;
                if (propertyType == typeof(string))
                {
                    children[property.Name] = Leaf;
                    continue;
                }
                if (propertyType.IsGenericType && propertyType.GetGenericTypeDefinition() == typeof(List<>))
                    propertyType = propertyType.GetGenericArguments()[0];
                if (!IsDocumentClass(propertyType))
                    throw new NotSupportedException(
                        $"{type.Name}.{property.Name}: o recorte do SessionInfo só entende string, classe e List<classe> ({property.PropertyType})");
                children[property.Name] = From(propertyType);
            }
            return new Node(children);
        }

        private static bool IsDocumentClass(Type type) =>
            type.IsClass && type != typeof(string) && !type.IsArray && !type.IsGenericType && !type.IsAbstract;
    }
}

/// <summary>Texto reaproveitado entre uma leitura e outra do YAML (cresce e não encolhe).</summary>
internal sealed class YamlBuffer(int capacity = 0)
{
    private char[] _chars = new char[Math.Max(capacity, 256)];

    public int Length { get; private set; }

    public ReadOnlySpan<char> Span => _chars.AsSpan(0, Length);

    public void Clear() => Length = 0;

    /// <summary>Zera e devolve <paramref name="length"/> caracteres para preencher (a leitura do YAML do SDK).</summary>
    public Span<char> Reset(int length)
    {
        Length = 0;
        Ensure(length);
        Length = length;
        return _chars.AsSpan(0, length);
    }

    public void Append(ReadOnlySpan<char> text)
    {
        Ensure(Length + text.Length);
        text.CopyTo(_chars.AsSpan(Length));
        Length += text.Length;
    }

    public void Append(char c)
    {
        Ensure(Length + 1);
        _chars[Length++] = c;
    }

    private void Ensure(int needed)
    {
        if (needed <= _chars.Length)
            return;
        // Folga de 50 %: o YAML do jogo cresce aos poucos (resultados da sessão) e cada troca de array no LOH custa.
        Array.Resize(ref _chars, Math.Max(needed, _chars.Length + _chars.Length / 2));
    }
}
