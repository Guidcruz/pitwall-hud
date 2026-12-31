namespace PitWall.Overlays.Map;

/// <summary>
/// Os números dos carros do Mapa já prontos para desenhar, por número, tamanho e cor (auditoria de 2026-11-23, C14).
/// Antes, um dicionário que só crescia: cada tamanho do ponto (redimensionar no modo edição passa por dezenas) e cada
/// número de carro de cada sessão ficavam guardados até fechar o app, e o texto guardado não acompanhava a troca de
/// escala do monitor (o overlay levado para outra tela). Agora a escala do monitor vale para o conjunto inteiro: mudou,
/// começa do zero; e, cheio (<c>capacity</c>), também. Achar um texto já guardado não aloca.
/// </summary>
/// <typeparam name="TText">O texto pronto (no Mapa, o <c>FormattedText</c>).</typeparam>
internal sealed class MapNumberCache<TText>(int capacity) where TText : class
{
    /// <summary>Folga para os carros de uma sessão cheia (64), nos dois tamanhos, e alguns tamanhos do redimensionar.</summary>
    public const int DefaultCapacity = 256;

    private readonly Dictionary<(string Number, double Size, object Brush), TText> _texts = new();
    private double _pixelsPerDip = double.NaN;

    public int Count => _texts.Count;

    /// <param name="brush">A cor, comparada pela referência (os pincéis do Mapa são fixos e congelados).</param>
    /// <param name="create">Monta o texto que falta; estático, com o <paramref name="state"/>, para não alocar a cada quadro.</param>
    public TText Get<TState>(string number, double size, object brush, double pixelsPerDip, TState state,
        Func<TState, string, double, object, TText> create)
    {
        if (pixelsPerDip != _pixelsPerDip)
        {
            _texts.Clear();
            _pixelsPerDip = pixelsPerDip;
        }
        var key = (number, size, brush);
        if (_texts.TryGetValue(key, out var text))
            return text;
        if (_texts.Count >= capacity)
            _texts.Clear();
        text = create(state, number, size, brush);
        _texts[key] = text;
        return text;
    }
}
