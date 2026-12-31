using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>Cor da barra de RPM do Inputs (docs/04 §4).</summary>
public enum ShiftLightState
{
    /// <summary>Abaixo da primeira luz.</summary>
    Normal,

    /// <summary>Da primeira luz até o ponto de troca.</summary>
    Near,

    /// <summary>No ponto de troca ou acima.</summary>
    Shift,

    /// <summary>Onde as luzes do carro piscam.</summary>
    Blink,
}

/// <summary>
/// Barra de RPM do Inputs (docs/05 §5.22): quanto da barra está cheio e em que cor, pelas luzes de troca que o jogo
/// informa para o carro. Sem os valores do carro não há barra: o app não inventa o RPM de troca. Nada aqui aloca (a
/// barra é desenhada a 60 Hz).
/// </summary>
public static class ShiftLight
{
    /// <summary>Piscadas por segundo no estado <see cref="ShiftLightState.Blink"/> (acesa e apagada, 125 ms cada).</summary>
    public const double BlinkHz = 4;

    /// <summary>
    /// Confere os valores do carro. Sem a primeira luz ou o ponto de troca (ausentes, zero, negativos ou a primeira
    /// acima do ponto de troca): nulo, sem barra. O pisca só vale acima do ponto de troca; o fim da barra é o limite
    /// do motor quando ele fica acima do ponto de troca, senão o pisca, senão o próprio ponto de troca; a marcha lenta
    /// só vale abaixo da primeira luz, senão a barra começa em 0.
    /// </summary>
    public static ShiftLightRpm? Create(double? idle, double? first, double? shift, double? blink, double? redLine)
    {
        if (!Positive(first) || !Positive(shift) || first > shift)
            return null;
        var shiftRpm = shift!.Value;
        double? blinkRpm = Positive(blink) && blink > shiftRpm ? blink : null;
        var top = Positive(redLine) && redLine > shiftRpm ? redLine!.Value : blinkRpm ?? shiftRpm;
        var idleRpm = idle is { } i && double.IsFinite(i) && i > 0 && i < first ? i : 0;
        return new ShiftLightRpm(idleRpm, first!.Value, shiftRpm, blinkRpm, top);
    }

    /// <summary>Quanto da barra está cheio, de 0 (marcha lenta) a 1 (o fim da barra); RPM inválido dá 0.</summary>
    public static double Fraction(double rpm, ShiftLightRpm lights) =>
        double.IsFinite(rpm) ? Math.Clamp((rpm - lights.Idle) / (lights.Top - lights.Idle), 0, 1) : 0;

    /// <summary>A cor da barra pelo RPM: normal, perto (primeira luz), trocar (ponto de troca) ou piscar.</summary>
    public static ShiftLightState StateOf(double rpm, ShiftLightRpm lights)
    {
        if (!double.IsFinite(rpm))
            return ShiftLightState.Normal;
        if (lights.Blink is { } blink && rpm >= blink)
            return ShiftLightState.Blink;
        if (rpm >= lights.Shift)
            return ShiftLightState.Shift;
        return rpm >= lights.First ? ShiftLightState.Near : ShiftLightState.Normal;
    }

    /// <summary>
    /// Se a barra aparece neste instante: sempre, menos no pisca, em que ela fica acesa e apagada a cada 125 ms
    /// (<see cref="BlinkHz"/>), pelo relógio da sessão (num replay pausado, para junto).
    /// </summary>
    public static bool IsLit(ShiftLightState state, double timeSec)
    {
        if (state != ShiftLightState.Blink || !double.IsFinite(timeSec))
            return true;
        var half = (long)Math.Floor(timeSec * BlinkHz * 2);
        return (half & 1) == 0;
    }

    private static bool Positive(double? value) => value is { } v && double.IsFinite(v) && v > 0;
}
