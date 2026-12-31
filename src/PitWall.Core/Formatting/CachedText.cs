namespace PitWall.Core.Formatting;

/// <summary>
/// Texto de uma célula que só é formatado de novo quando o valor bruto muda. As tabelas atualizam até 20 vezes por
/// segundo e quase nada muda de uma vez para a outra; formatar sempre criava strings novas a cada atualização (L.8,
/// docs/diario/2026-11-14-l8-memoria.md). Devolve a mesma instância enquanto o valor e a geração forem os mesmos.
/// </summary>
/// <typeparam name="T">
/// Valor bruto com tudo de que o texto depende, inclusive o formato escolhido (uma tupla, por exemplo). Comparado com
/// <see cref="EqualityComparer{T}.Default"/>, sem alocar para tuplas de valores.
/// </typeparam>
public sealed class CachedText<T>
{
    private T _raw = default!;
    private int _generation;
    private bool _has;
    private string _text = "";

    /// <param name="raw">O valor que o texto mostra.</param>
    /// <param name="generation">
    /// Muda quando o idioma muda: o texto é refeito mesmo com o mesmo valor (os formatos e a cultura vêm do idioma).
    /// </param>
    /// <param name="state">O que a formatação precisa e não muda o texto por si (a cultura, o objeto do piloto…).</param>
    /// <param name="format">Use uma lambda <c>static</c>, para não criar um delegate a cada chamada.</param>
    public string Get<TState>(T raw, int generation, TState state, Func<T, TState, string> format)
    {
        if (_has && generation == _generation && EqualityComparer<T>.Default.Equals(raw, _raw))
            return _text;
        _text = format(raw, state);
        _raw = raw;
        _generation = generation;
        _has = true;
        return _text;
    }
}
