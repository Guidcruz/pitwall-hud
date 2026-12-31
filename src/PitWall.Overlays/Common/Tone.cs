using System.Windows.Media;
using PitWall.Overlays.Standings;

namespace PitWall.Overlays.Common;

/// <summary>Cor de um texto de overlay, decidida pelos apresentadores (testáveis sem WPF).</summary>
public enum Tone { Normal, Warning, Good, Bad, Muted, Accent, Warm, Cool }

internal static class ToneBrushes
{
    private static readonly SolidColorBrush Normal = StandingsCells.Brush(0xE8EAEE);
    private static readonly SolidColorBrush Muted = StandingsCells.Brush(0x9AA1AD);
    private static readonly SolidColorBrush Warm = StandingsCells.Brush(0xFF9A6B);
    private static readonly SolidColorBrush Cool = StandingsCells.Brush(0x7FBDFF);

    public static Brush Get(Tone tone) => tone switch
    {
        Tone.Bad => InfoBar.Resource("Danger"),
        Tone.Good => InfoBar.Resource("Success"),
        Tone.Muted => Muted,
        Tone.Accent => InfoBar.Resource("AccHi"),
        Tone.Warning => InfoBar.Resource("Acc"),
        Tone.Warm => Warm,
        Tone.Cool => Cool,
        _ => Normal,
    };
}
