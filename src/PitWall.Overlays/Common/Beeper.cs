using System.IO;
using System.Media;

namespace PitWall.Overlays.Common;

/// <summary>Bipe curto (880 Hz, 80 ms) gerado na memória, sem arquivo de som. No máximo um a cada 1,5 s.</summary>
internal sealed class Beeper
{
    private const int SampleRate = 22050;
    private static readonly Lazy<byte[]> Wave = new(Build);
    private DateTime _last = DateTime.MinValue;

    public void Beep()
    {
        var now = DateTime.UtcNow;
        if ((now - _last).TotalSeconds < 1.5)
            return;
        _last = now;
        try
        {
            using var player = new SoundPlayer(new MemoryStream(Wave.Value, writable: false));
            player.Play();
        }
        catch (Exception)
        {
            // Sem dispositivo de som: o aviso visual continua.
        }
    }

    private static byte[] Build()
    {
        var samples = SampleRate * 80 / 1000;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + samples * 2);
        w.Write("WAVEfmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(SampleRate);
        w.Write(SampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8.ToArray());
        w.Write(samples * 2);
        for (var i = 0; i < samples; i++)
        {
            var fade = Math.Min(1, Math.Min(i, samples - i) / (SampleRate * 0.005));
            w.Write((short)(Math.Sin(2 * Math.PI * 880 * i / SampleRate) * 9000 * fade));
        }
        w.Flush();
        return ms.ToArray();
    }
}
