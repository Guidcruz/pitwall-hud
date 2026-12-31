using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Overlays.Standings;

namespace PitWall.Overlays.Inputs;

/// <summary>
/// O que a barra de RPM do Inputs desenha a cada quadro (docs/04 §4): a largura, em passos de 0,5 %, e a cor do estado
/// (<see cref="ShiftLight"/>). Diz só o que mudou, e a largura sai de uma tabela de valores já convertidos para
/// objeto: escrever um número numa propriedade do WPF convertia o double num objeto novo a cada quadro.
/// </summary>
public sealed class RpmBarPresenter
{
    /// <summary>Passos da largura: 0,5 % (menos de meio pixel numa barra de 70 px).</summary>
    public const int Steps = 200;

    /// <summary>Abaixo da primeira luz: o cinza das legendas (text-muted).</summary>
    public static readonly Brush Normal = StandingsCells.Brush(0x9AA1AD);

    /// <summary>Perto da troca: o amarelo de aviso (warning).</summary>
    public static readonly Brush Near = StandingsCells.Brush(0xE8C547);

    /// <summary>Trocar e piscar: o vermelho (danger).</summary>
    public static readonly Brush Shift = StandingsCells.Brush(0xFF7A7A);

    /// <summary>O pisca apagado.</summary>
    public static readonly Brush Off = Brushes.Transparent;

    private static readonly object[] Widths = Enumerable.Range(0, Steps + 1).Select(i => (object)(i / (double)Steps)).ToArray();

    private int _step = -1;
    private Brush? _brush;

    /// <summary>A largura nova, como fração já em objeto, ou nulo quando ela não mudou de passo.</summary>
    public object? NextWidth(double fraction)
    {
        var step = (int)Math.Round(Math.Clamp(double.IsFinite(fraction) ? fraction : 0, 0, 1) * Steps);
        if (step == _step)
            return null;
        _step = step;
        return Widths[step];
    }

    /// <summary>A cor nova, ou nulo quando ela não mudou.</summary>
    public Brush? NextBrush(ShiftLightState state, bool lit)
    {
        var brush = BrushFor(state, lit);
        if (ReferenceEquals(brush, _brush))
            return null;
        _brush = brush;
        return brush;
    }

    public static Brush BrushFor(ShiftLightState state, bool lit) => !lit ? Off : state switch
    {
        ShiftLightState.Near => Near,
        ShiftLightState.Shift or ShiftLightState.Blink => Shift,
        _ => Normal,
    };
}
