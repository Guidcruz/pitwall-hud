using System.Buffers.Binary;
using MessagePack;
using PitWall.Core.Model;

namespace PitWall.Recording;

/// <summary>Lê um arquivo .pwrec frame a frame (sem carregar tudo na memória).</summary>
public sealed class RecordingReader : IDisposable
{
    private readonly Stream _stream;
    private readonly long _firstRecordPosition;
    private readonly byte[] _prefix = new byte[5];
    private SessionInfo _session = SessionInfo.Empty;

    private RecordingReader(Stream stream)
    {
        _stream = stream;
        var magic = new byte[RecordingFormat.Magic.Length + 1];
        if (stream.ReadAtLeast(magic, magic.Length, throwOnEndOfStream: false) != magic.Length
            || !magic.AsSpan(0, RecordingFormat.Magic.Length).SequenceEqual(RecordingFormat.Magic))
            throw new InvalidDataException("Não é uma gravação do PitWall HUD.");
        if (magic[^1] != RecordingFormat.Version)
            throw new InvalidDataException($"Versão de gravação {magic[^1]} não suportada.");

        if (!TryReadRecord(out var kind, out var payload) || kind != RecordingFormat.KindHeader)
            throw new InvalidDataException("Gravação sem cabeçalho.");
        Header = MessagePackSerializer.Deserialize<RecordingHeader>(payload, RecordingFormat.Options);
        _firstRecordPosition = stream.CanSeek ? stream.Position : 0;
    }

    public RecordingHeader Header { get; }

    public static RecordingReader Open(string path) =>
        new(new BufferedStream(File.OpenRead(path), 1 << 16));

    public static RecordingReader Open(Stream stream) => new(stream);

    /// <summary>Próximo frame, ou false no fim do arquivo (um final truncado também conta como fim).</summary>
    public bool TryReadNext(out RaceSnapshot snapshot)
    {
        while (TryReadRecord(out var kind, out var payload))
        {
            switch (kind)
            {
                case RecordingFormat.KindSession:
                    _session = MessagePackSerializer.Deserialize<SessionInfo>(payload, RecordingFormat.Options);
                    break;
                case RecordingFormat.KindFrame:
                    var frame = MessagePackSerializer.Deserialize<FrameRecord>(payload, RecordingFormat.Options);
                    snapshot = frame.ToSnapshot(_session);
                    return true;
            }
        }
        snapshot = null!;
        return false;
    }

    /// <summary>Volta ao primeiro frame.</summary>
    public void Rewind()
    {
        _stream.Position = _firstRecordPosition;
        _session = SessionInfo.Empty;
    }

    public void Dispose() => _stream.Dispose();

    private bool TryReadRecord(out byte kind, out byte[] payload)
    {
        kind = 0;
        payload = [];
        if (_stream.ReadAtLeast(_prefix, _prefix.Length, throwOnEndOfStream: false) != _prefix.Length)
            return false;
        kind = _prefix[0];
        var length = BinaryPrimitives.ReadInt32LittleEndian(_prefix.AsSpan(1));
        if (length < 0 || length > 64 * 1024 * 1024)
            return false;
        payload = new byte[length];
        return _stream.ReadAtLeast(payload, length, throwOnEndOfStream: false) == length;
    }
}
