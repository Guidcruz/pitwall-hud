using System.Windows.Media;
using PitWall.Core.Calc;
using PitWall.Overlays.Standings;

namespace PitWall.Overlays.Common;

/// <summary>
/// Cores do aviso de carro ao lado (docs/04 §7): laranja com um lado, vermelho com os dois. As mesmas no Radar e nos
/// lados acesos da borda do Mapa, para não haver duas cores para a mesma coisa (docs/04 §8).
/// </summary>
public static class RadarColors
{
    public static readonly Brush OneSide = StandingsCells.Brush(0xF5A524, 0xBF);
    public static readonly Brush BothSides = StandingsCells.Brush(0xFF6B6B, 0xD9);

    /// <summary>A cor do nível (<see cref="Radar.Alert"/>); nula sem carro ao lado.</summary>
    public static Brush? For(RadarAlert alert) => alert switch
    {
        RadarAlert.OneSide => OneSide,
        RadarAlert.BothSides => BothSides,
        _ => null,
    };
}
