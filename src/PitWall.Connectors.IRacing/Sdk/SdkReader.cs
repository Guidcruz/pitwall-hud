using System.Buffers.Binary;
using System.Text;

namespace PitWall.Connectors.IRacing.Sdk;

/// <summary>
/// Lê o cabeçalho, as variáveis e o buffer mais recente da memória do SDK. O buffer de telemetria é copiado
/// para um array reaproveitado (sem alocação por frame) e conferido para não ler um frame pela metade.
/// </summary>
internal sealed class SdkReader
{
    private static readonly Encoding Latin1 = Encoding.Latin1;

    private readonly ISdkMemory _memory;
    private readonly Dictionary<string, SdkVar> _vars = new(StringComparer.Ordinal);
    private int _numVars = -1;
    private int _varHeaderOffset = -1;
    private byte[] _buffer = [];

    public SdkReader(ISdkMemory memory)
    {
        _memory = memory;
    }

    /// <summary>Muda quando a lista de variáveis é relida (as referências <see cref="SdkVar"/> devem ser refeitas).</summary>
    public int LayoutVersion { get; private set; }

    public int LastTickCount { get; private set; } = -1;
    public int TickRate { get; private set; }
    public int SessionInfoUpdate { get; private set; } = -1;
    public bool IsConnected { get; private set; }

    public bool WaitForData(int timeoutMs) => _memory.WaitForData(timeoutMs);

    /// <summary>Copia o frame mais recente se ele for novo. Retorna false se não há frame novo.</summary>
    public bool TryReadFrame()
    {
        var mem = _memory.Span;
        if (mem.Length < SdkLayout.HeaderSize)
            return false;

        IsConnected = (ReadInt(mem, SdkLayout.OffStatus) & SdkLayout.StatusConnected) != 0;
        TickRate = ReadInt(mem, SdkLayout.OffTickRate);
        SessionInfoUpdate = ReadInt(mem, SdkLayout.OffSessionInfoUpdate);
        if (!IsConnected)
            return false;

        LoadVarsIfChanged(mem);

        var numBuf = Math.Clamp(ReadInt(mem, SdkLayout.OffNumBuf), 0, SdkLayout.MaxBufs);
        var bufLen = ReadInt(mem, SdkLayout.OffBufLen);
        if (numBuf == 0 || bufLen <= 0)
            return false;
        if (_buffer.Length != bufLen)
            _buffer = new byte[bufLen];

        // Até 2 tentativas: se o jogo sobrescrever o buffer durante a cópia, o tickCount muda.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var latest = 0;
            var latestTick = int.MinValue;
            for (var i = 0; i < numBuf; i++)
            {
                var tick = ReadInt(mem, SdkLayout.OffVarBufs + i * SdkLayout.VarBufSize);
                if (tick > latestTick)
                {
                    latestTick = tick;
                    latest = i;
                }
            }

            if (latestTick == LastTickCount)
                return false;

            var slot = SdkLayout.OffVarBufs + latest * SdkLayout.VarBufSize;
            var bufOffset = ReadInt(mem, slot + 4);
            if (bufOffset < 0 || bufOffset + bufLen > mem.Length)
                return false;

            mem.Slice(bufOffset, bufLen).CopyTo(_buffer);
            if (ReadInt(mem, slot) == latestTick)
            {
                LastTickCount = latestTick;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// O YAML do SessionInfo como está na memória do jogo (Latin-1, sem o \0 do fim), para decodificar num buffer
    /// reaproveitado: no jogo ele volta a cada ~5 s e passa de 80 KB (docs/06).
    /// </summary>
    public ReadOnlySpan<byte> SessionInfoBytes()
    {
        var mem = _memory.Span;
        var offset = ReadInt(mem, SdkLayout.OffSessionInfoOffset);
        var length = ReadInt(mem, SdkLayout.OffSessionInfoLen);
        if (offset <= 0 || length <= 0 || offset + length > mem.Length)
            return [];
        var bytes = mem.Slice(offset, length);
        var end = bytes.IndexOf((byte)0);
        return end >= 0 ? bytes[..end] : bytes;
    }

    public SdkVar Find(string name) => _vars.TryGetValue(name, out var v) ? v : default;

    public bool Has(string name) => _vars.ContainsKey(name);

    public double? GetDouble(SdkVar v, int index = 0)
    {
        if (!TryGetSpan(v, index, out var span))
            return null;
        return v.Type switch
        {
            SdkVarType.Char or SdkVarType.Bool => span[0],
            SdkVarType.Int or SdkVarType.BitField => BinaryPrimitives.ReadInt32LittleEndian(span),
            SdkVarType.Float => BinaryPrimitives.ReadSingleLittleEndian(span),
            SdkVarType.Double => BinaryPrimitives.ReadDoubleLittleEndian(span),
            _ => null,
        };
    }

    public int? GetInt(SdkVar v, int index = 0)
    {
        if (!TryGetSpan(v, index, out var span))
            return null;
        return v.Type switch
        {
            SdkVarType.Char or SdkVarType.Bool => span[0],
            SdkVarType.Int or SdkVarType.BitField => BinaryPrimitives.ReadInt32LittleEndian(span),
            SdkVarType.Float => (int)BinaryPrimitives.ReadSingleLittleEndian(span),
            SdkVarType.Double => (int)BinaryPrimitives.ReadDoubleLittleEndian(span),
            _ => null,
        };
    }

    public bool? GetBool(SdkVar v, int index = 0) => GetInt(v, index) is { } i ? i != 0 : null;

    private bool TryGetSpan(SdkVar v, int index, out ReadOnlySpan<byte> span)
    {
        var at = v.Offset + index * v.ElementSize;
        if (!v.Exists || (uint)index >= (uint)v.Count || at < 0 || at + v.ElementSize > _buffer.Length)
        {
            span = default;
            return false;
        }
        span = _buffer.AsSpan(at, v.ElementSize);
        return true;
    }

    private void LoadVarsIfChanged(ReadOnlySpan<byte> mem)
    {
        var numVars = ReadInt(mem, SdkLayout.OffNumVars);
        var varHeaderOffset = ReadInt(mem, SdkLayout.OffVarHeaderOffset);
        if (numVars == _numVars && varHeaderOffset == _varHeaderOffset)
            return;

        _vars.Clear();
        for (var i = 0; i < numVars; i++)
        {
            var at = varHeaderOffset + i * SdkLayout.VarHeaderSize;
            if (at < 0 || at + SdkLayout.VarHeaderSize > mem.Length)
                break;
            var header = mem.Slice(at, SdkLayout.VarHeaderSize);
            var nameBytes = header.Slice(SdkLayout.VarOffName, SdkLayout.MaxNameLength);
            var end = nameBytes.IndexOf((byte)0);
            var name = Latin1.GetString(end >= 0 ? nameBytes[..end] : nameBytes);
            var type = (SdkVarType)ReadInt(header, SdkLayout.VarOffType);
            if (!Enum.IsDefined(type))
                continue;
            _vars[name] = new SdkVar(name, type,
                ReadInt(header, SdkLayout.VarOffOffset), ReadInt(header, SdkLayout.VarOffCount));
        }

        _numVars = numVars;
        _varHeaderOffset = varHeaderOffset;
        LayoutVersion++;
    }

    private static int ReadInt(ReadOnlySpan<byte> span, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(span[offset..]);
}
