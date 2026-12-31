namespace PitWall.Core.Calc;

/// <summary>Direção da seta do vento (docs/05 §5.14).</summary>
public static class Wind
{
    // As 8 setas de texto das barras, a partir de "para cima" e no sentido horário, como a seta girada do Sessão.
    private static readonly string[] Arrows = ["↑", "↗", "→", "↘", "↓", "↙", "←", "↖"];

    /// <summary>Em relação ao carro: <c>WindDir − YawNorth</c>, em graus [0, 360). Nulo sem a direção do carro.</summary>
    public static double? RelativeDegrees(double? windDirRad, double? yawNorthRad) =>
        windDirRad is { } wind && yawNorthRad is { } yaw ? Normalize(ToDegrees(wind - yaw)) : null;

    /// <summary>Em relação ao norte: <c>WindDir</c> puro, em graus [0, 360).</summary>
    public static double? NorthDegrees(double? windDirRad) =>
        windDirRad is { } wind ? Normalize(ToDegrees(wind)) : null;

    /// <summary>
    /// Ângulo da seta com a opção do Sessão ("Ao meu carro" ou "Ao norte"): ao carro sem a direção do carro (fora do
    /// carro) vira ao norte, como no Sessão. Nulo sem a direção do vento.
    /// </summary>
    public static double? ArrowDegrees(double? windDirRad, double? yawNorthRad, bool toCar) =>
        (toCar ? RelativeDegrees(windDirRad, yawNorthRad) : null) ?? NorthDegrees(windDirRad);

    /// <summary>
    /// A seta de texto mais perto do ângulo (0 = para cima, sentido horário), em 8 direções de 45°; o meio do caminho
    /// vai para a seguinte (22,5° = ↗). As barras do Standings e do Relative usam esta ("↗ 12 km/h").
    /// </summary>
    public static string Arrow(double degrees) =>
        Arrows[(int)Math.Round(Normalize(degrees) / 45, MidpointRounding.AwayFromZero) % Arrows.Length];

    public static double Normalize(double degrees)
    {
        var d = degrees % 360;
        return d < 0 ? d + 360 : d;
    }

    private static double ToDegrees(double rad) => rad * 180 / Math.PI;
}
