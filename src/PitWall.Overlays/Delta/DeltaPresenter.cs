using System.Globalization;
using PitWall.Core.Calc;
using PitWall.Core.Formatting;
using PitWall.Core.Model;
using PitWall.Core.Tracking;
using PitWall.Overlays.Common;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.Overlays.Delta;

/// <param name="Stale">Setor ainda da volta anterior (mostrado esmaecido).</param>
public sealed record DeltaSector(string Text, Tone Tone, bool Stale);

/// <summary>Tudo que o overlay mostra (docs/04 §6, mockup Delta.dc.html).</summary>
/// <param name="Fill">Fração da metade da barra preenchida (0–1).</param>
/// <param name="Faster">Delta negativo: a barra cresce para a esquerda, em verde.</param>
public sealed record DeltaDisplay(
    string ReferenceText,
    string Number,
    Tone NumberTone,
    double Fill,
    bool Faster,
    string RangeText,
    string Predicted,
    IReadOnlyList<DeltaSector> Sectors);

/// <summary>
/// Monta o Delta a partir do snapshot, dos tempos de referência e dos setores do <see cref="LapDeltaTracker"/>
/// (docs/05 §5.12). O número é o do jogo, com 2 casas, e aparece mesmo sem o tempo da referência; aí só o tempo e a
/// volta prevista ficam com "—". Acima do teto (<see cref="DeltaNumber.Ceiling"/>), o número também vira "—", com a
/// barra vazia.
/// </summary>
public static class DeltaPresenter
{
    /// <param name="numberText">
    /// O texto do número guardado entre as atualizações (o overlay passa o dele, regra 6); nulo = formata na hora.
    /// </param>
    public static DeltaDisplay Build(RaceSnapshot snap, DeltaReferenceTimes references, DeltaSectors sectors,
        DeltaSettings s, CultureInfo culture, DeltaNumberText? numberText = null)
    {
        var loc = Loc.Instance;
        var reference = references.Get(s.Reference);
        // Carro parado na pista, reboque, box: acima do teto o delta do jogo não diz mais nada sobre a volta.
        var delta = DeltaNumber.Shown(DeltaReferences.Delta(snap, s.Reference), reference);
        var hundredths = delta is { } d0 ? DeltaNumber.Hundredths(d0) : 0;

        var refText = loc.Format("Dlt.Vs", loc["Dlt.Ref." + s.Reference], RaceFormat.LapTime(reference, culture));
        var range = s.Range > 0 ? s.Range : 1;
        var fill = delta is { } d ? Math.Min(1, Math.Abs(d) / range) : 0;
        var tone = delta is null || !s.ColorNumber || hundredths == 0 ? Tone.Normal
            : hundredths < 0 ? Tone.Good : Tone.Bad;
        var number = numberText?.Get(delta, culture)
                     ?? (delta is null ? "—" : DeltaNumber.Text(hundredths, culture));

        var list = new DeltaSector[DeltaSectors.Count];
        for (var i = 0; i < list.Length; i++)
        {
            var value = sectors.Get(s.Reference, i);
            var stale = sectors.LapOf(i) != snap.Player.Lap;
            list[i] = value is { } v
                ? new DeltaSector($"S{i + 1} {Signed(v, 2, culture)}", v < 0 ? Tone.Good : Tone.Bad, stale)
                : new DeltaSector($"S{i + 1} —", Tone.Muted, stale);
        }

        var predicted = DeltaReferences.Predicted(reference, delta);
        return new DeltaDisplay(
            refText,
            number,
            tone,
            fill,
            delta < 0,
            range.ToString("0.0", culture) + "s",
            predicted is { } p ? RaceFormat.LapTime(p, culture) : "—",
            list);
    }

    /// <summary>"−0,12" / "+0,03" (sinal de menos tipográfico, como no mockup); usado nos chips dos setores.</summary>
    public static string Signed(double value, int decimals, CultureInfo culture)
    {
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        var text = Math.Abs(rounded).ToString("0." + new string('0', decimals), culture);
        return (rounded < 0 ? "−" : "+") + text;
    }
}
