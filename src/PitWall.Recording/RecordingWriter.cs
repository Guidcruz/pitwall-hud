using System.Buffers.Binary;
using MessagePack;
using PitWall.Core.Model;

namespace PitWall.Recording;

/// <summary>Escreve um arquivo .pwrec de forma síncrona. Use <see cref="SnapshotRecorder"/> para gravar ao vivo.</summary>
public sealed class RecordingWriter : IDisposable
{
    private readonly Stream _stream;
    private readonly byte[] _prefix = new byte[5];
    private SessionInfo? _lastSession;

    public RecordingWriter(Stream stream, RecordingHeader header)
    {
        _stream = stream;
        _stream.Write(RecordingFormat.Magic);
        _stream.WriteByte(RecordingFormat.Version);
        WriteRecord(RecordingFormat.KindHeader, MessagePackSerializer.Serialize(header, RecordingFormat.Options));
    }

    public long FramesWritten { get; private set; }

    public long BytesWritten => _stream.CanSeek ? _stream.Position : -1;

    public void Write(RaceSnapshot snapshot)
    {
        if (!ReferenceEquals(snapshot.Session, _lastSession))
        {
            WriteRecord(RecordingFormat.KindSession,
                MessagePackSerializer.Serialize(snapshot.Session, RecordingFormat.Options));
            _lastSession = snapshot.Session;
        }
        WriteRecord(RecordingFormat.KindFrame,
            MessagePackSerializer.Serialize(FrameRecord.From(snapshot), RecordingFormat.Options));
        FramesWritten++;
    }

    public void Flush() => _stream.Flush();

    public void Dispose()
    {
        _stream.Flush();
        _stream.Dispose();
    }

    private void WriteRecord(byte kind, byte[] payload)
    {
        _prefix[0] = kind;
        BinaryPrimitives.WriteInt32LittleEndian(_prefix.AsSpan(1), payload.Length);
        _stream.Write(_prefix);
        _stream.Write(payload);
    }
}
