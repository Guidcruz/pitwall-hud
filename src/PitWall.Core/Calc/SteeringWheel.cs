namespace PitWall.Core.Calc;

/// <summary>Formato do volante desenhado no Inputs (docs/04 §4).</summary>
public enum WheelKind
{
    /// <summary>Redondo: carros de turismo, GT, stock car, monopostos antigos e de entrada.</summary>
    Round,

    /// <summary>Fórmula moderno: achatado, com alças dos lados (F4, F3, Super Formula, Indy, F1).</summary>
    Formula,

    /// <summary>Protótipo: retangular, de cantos retos (GTP, LMP2, LMP3, DPi).</summary>
    Prototype,
}

/// <summary>
/// Volante do Inputs (docs/04 §4, docs/05 §5.19): o formato que combina com o carro, pelo nome que o jogo manda (e a
/// classe, se o nome não disser), e se o volante chegou no batente. O jogo só informa o ângulo; o desenho de cada
/// carro não está disponível (o modelo 3D é do jogo), então o app tem três formatos genéricos.
/// </summary>
public static class SteeringWheel
{
    // Palavras inteiras do nome do carro (minúsculas, sem pontuação). Monopostos de entrada e antigos (Skip Barber,
    // Formula Vee, FF1600, Lotus 49/79) têm volante redondo e ficam de fora.
    private static readonly string[][] FormulaWords =
    [
        ["f3"], ["f4"], ["ir", "04"], ["ir04"], ["fr2", "0"], ["formula", "renault"], ["indycar"], ["ir", "18"], ["ir18"],
        ["super", "formula"], ["sf23"], ["sf19"], ["w12"], ["w13"], ["w15"], ["fw31"], ["mp4", "30"], ["pro", "mazda"],
        ["pro", "2000"], ["usf", "2000"], ["usf2000"], ["indy", "pro"], ["formula", "3", "5"], ["fr3", "5"], ["f1"],
    ];

    private static readonly string[][] PrototypeWords =
    [
        ["gtp"], ["lmdh"], ["lmp1"], ["lmp2"], ["lmp3"], ["dpi"], ["p217"], ["p320"], ["963"], ["919"], ["r18"],
        ["ts050"], ["arx", "06"], ["arx", "01c"], ["m", "hybrid"], ["v", "series", "r"], ["9x8"], ["499p"],
        ["radical", "sr8"], ["radical", "sr10"],
    ];

    /// <summary>O formato do volante para um carro; sem pista no nome nem na classe, redondo.</summary>
    public static WheelKind KindFor(string? carName, string? className = null)
    {
        var car = Words(carName);
        if (ContainsAny(car, PrototypeWords))
            return WheelKind.Prototype;
        if (ContainsAny(car, FormulaWords))
            return WheelKind.Formula;
        var cls = Words(className);
        if (ContainsAny(cls, PrototypeWords) || cls.Contains("p2") || cls.Contains("p3"))
            return WheelKind.Prototype;
        return WheelKind.Round;
    }

    /// <summary>Chegou no batente: a 98% do ângulo máximo do carro (o jogo informa o máximo de cada lado).</summary>
    public static bool AtLock(double angleRad, double? maxRad) =>
        maxRad is > 0 and var max && Math.Abs(angleRad) >= max * 0.98;

    /// <summary>Graus para mostrar: positivo = volante para a direita (o jogo dá positivo para a esquerda).</summary>
    public static int Degrees(double angleRad) => (int)Math.Round(-angleRad * 180 / Math.PI);

    private static string[] Words(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : new string(text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static bool ContainsAny(string[] words, string[][] phrases)
    {
        foreach (var phrase in phrases)
        {
            for (var i = 0; i + phrase.Length <= words.Length; i++)
            {
                var match = true;
                for (var j = 0; j < phrase.Length && match; j++)
                    match = words[i + j] == phrase[j];
                if (match)
                    return true;
            }
        }
        return false;
    }
}
