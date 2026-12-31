using System.Globalization;
using PitWall.Core.Calc;

namespace PitWall.Core.Formatting;

/// <summary>
/// Texto do número do Delta ("−0,34", "—"), refeito só quando o valor mostrado (em centésimos) ou o idioma muda. O
/// Delta atualiza a 30 Hz e o delta do jogo muda a cada quadro; com 2 casas, o texto fica igual na maior parte deles
/// e não aloca (regra 6).
/// </summary>
public sealed class DeltaNumberText
{
    private readonly CachedText<(int? Hundredths, CultureInfo Culture)> _text = new();

    /// <param name="shownDelta">O delta que vale mostrar (<see cref="DeltaNumber.Shown"/>); nulo → "—".</param>
    public string Get(double? shownDelta, CultureInfo culture) =>
        _text.Get((shownDelta is { } d ? DeltaNumber.Hundredths(d) : null, culture), 0, 0,
            static (raw, _) => raw.Hundredths is { } h ? DeltaNumber.Text(h, raw.Culture) : "—");
}
