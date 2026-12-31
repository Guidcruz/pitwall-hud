using System.Buffers.Binary;
using System.Text;
using PitWall.Connectors.IRacing.Sdk;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>Memória do SDK montada num byte[], no mesmo layout do iRacing (ver SdkLayout).</summary>
internal sealed class FakeSdkMemory : ISdkMemory
{
    private readonly Dictionary<string, (SdkVarType Type, int Offset, int Count)> _vars = new();
    private readonly int _bufLen;
    private readonly int _bufOffset;
    private readonly int _numBuf;
    private byte[] _mem;
    private int _sessionInfoCapacity;

    public FakeSdkMemory(IEnumerable<(string Name, SdkVarType Type, int Count)> vars, string yaml, int numBuf = 1)
    {
        var varList = vars.ToList();
        _numBuf = numBuf;

        var offset = 0;
        foreach (var (name, type, count) in varList)
        {
            _vars[name] = (type, offset, count);
            offset += count * new SdkVar(name, type, 0, count).ElementSize;
        }
        _bufLen = Math.Max(offset, 4);

        var varHeaderOffset = SdkLayout.HeaderSize;
        var yamlBytes = Encoding.Latin1.GetBytes(yaml + "\0");
        var sessionInfoOffset = varHeaderOffset + varList.Count * SdkLayout.VarHeaderSize;
        _bufOffset = sessionInfoOffset + yamlBytes.Length;
        _mem = new byte[_bufOffset + _bufLen * numBuf];

        WriteInt(SdkLayout.OffVer, 2);
        WriteInt(SdkLayout.OffStatus, SdkLayout.StatusConnected);
        WriteInt(SdkLayout.OffTickRate, 60);
        WriteInt(SdkLayout.OffSessionInfoUpdate, 1);
        WriteInt(SdkLayout.OffSessionInfoLen, yamlBytes.Length);
        WriteInt(SdkLayout.OffSessionInfoOffset, sessionInfoOffset);
        WriteInt(SdkLayout.OffNumVars, varList.Count);
        WriteInt(SdkLayout.OffVarHeaderOffset, varHeaderOffset);
        WriteInt(SdkLayout.OffNumBuf, numBuf);
        WriteInt(SdkLayout.OffBufLen, _bufLen);
        for (var i = 0; i < numBuf; i++)
        {
            WriteInt(SdkLayout.OffVarBufs + i * SdkLayout.VarBufSize, -1);
            WriteInt(SdkLayout.OffVarBufs + i * SdkLayout.VarBufSize + 4, _bufOffset + i * _bufLen);
        }

        for (var i = 0; i < varList.Count; i++)
        {
            var (name, type, count) = varList[i];
            var at = varHeaderOffset + i * SdkLayout.VarHeaderSize;
            WriteInt(at + SdkLayout.VarOffType, (int)type);
            WriteInt(at + SdkLayout.VarOffOffset, _vars[name].Offset);
            WriteInt(at + SdkLayout.VarOffCount, count);
            Encoding.Latin1.GetBytes(name).CopyTo(_mem, at + SdkLayout.VarOffName);
        }
        yamlBytes.CopyTo(_mem, sessionInfoOffset);
        _sessionInfoCapacity = yamlBytes.Length;
    }

    public ReadOnlySpan<byte> Span => _mem;

    public int WaitCalls { get; private set; }

    public bool WaitForData(int timeoutMs)
    {
        WaitCalls++;
        Thread.Sleep(Math.Min(timeoutMs, 2));
        return true;
    }

    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;

    public void SetConnected(bool connected) =>
        WriteInt(SdkLayout.OffStatus, connected ? SdkLayout.StatusConnected : 0);

    /// <summary>Escreve um valor no buffer <paramref name="buf"/>.</summary>
    public FakeSdkMemory Set(string name, double value, int index = 0, int buf = 0)
    {
        var (type, offset, count) = _vars[name];
        if (index >= count)
            throw new ArgumentOutOfRangeException(nameof(index));
        var size = new SdkVar(name, type, 0, count).ElementSize;
        var at = _bufOffset + buf * _bufLen + offset + index * size;
        var span = _mem.AsSpan(at);
        switch (type)
        {
            case SdkVarType.Char or SdkVarType.Bool: span[0] = (byte)value; break;
            case SdkVarType.Int or SdkVarType.BitField: BinaryPrimitives.WriteInt32LittleEndian(span, (int)value); break;
            case SdkVarType.Float: BinaryPrimitives.WriteSingleLittleEndian(span, (float)value); break;
            case SdkVarType.Double: BinaryPrimitives.WriteDoubleLittleEndian(span, value); break;
        }
        return this;
    }

    /// <summary>Publica o buffer <paramref name="buf"/> com o tick dado (como o jogo faz a cada frame).</summary>
    public void Commit(int tick, int buf = 0) => WriteInt(SdkLayout.OffVarBufs + buf * SdkLayout.VarBufSize, tick);

    public void ReplaceSessionInfo(string yaml, int update)
    {
        var bytes = Encoding.Latin1.GetBytes(yaml + "\0");
        if (bytes.Length > _sessionInfoCapacity)
        {
            // Recria a memória com um bloco novo no fim, com folga, para o novo YAML (só em teste; o jogo reserva um
            // bloco fixo). Os reenvios seguintes do mesmo tamanho reescrevem no lugar.
            _sessionInfoCapacity = bytes.Length + bytes.Length / 4;
            var grown = new byte[_mem.Length + _sessionInfoCapacity];
            Array.Copy(_mem, grown, _mem.Length);
            WriteInt(grown, SdkLayout.OffSessionInfoOffset, _mem.Length);
            _mem = grown;
        }
        var offset = BinaryPrimitives.ReadInt32LittleEndian(_mem.AsSpan(SdkLayout.OffSessionInfoOffset));
        bytes.CopyTo(_mem, offset);
        WriteInt(SdkLayout.OffSessionInfoLen, bytes.Length);
        WriteInt(SdkLayout.OffSessionInfoUpdate, update);
    }

    private static void WriteInt(byte[] mem, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(mem.AsSpan(at), value);

    private void WriteInt(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(_mem.AsSpan(at), value);

    /// <summary>Variáveis que o SnapshotBuilder usa, com os tipos do SDK.</summary>
    public static IEnumerable<(string, SdkVarType, int)> StandardVars()
    {
        const int cars = 64;
        return
        [
            ("SessionTime", SdkVarType.Double, 1), ("SessionNum", SdkVarType.Int, 1),
            ("SessionState", SdkVarType.Int, 1), ("SessionFlags", SdkVarType.BitField, 1),
            ("SessionTimeRemain", SdkVarType.Double, 1), ("SessionLapsRemainEx", SdkVarType.Int, 1),
            ("SessionTimeOfDay", SdkVarType.Float, 1), ("IsReplayPlaying", SdkVarType.Bool, 1),
            ("PlayerCarIdx", SdkVarType.Int, 1),
            ("TrackTempCrew", SdkVarType.Float, 1), ("AirTemp", SdkVarType.Float, 1),
            ("WindVel", SdkVarType.Float, 1), ("WindDir", SdkVarType.Float, 1),
            ("RelativeHumidity", SdkVarType.Float, 1), ("FogLevel", SdkVarType.Float, 1),
            ("Precipitation", SdkVarType.Float, 1), ("TrackWetness", SdkVarType.Int, 1), ("Skies", SdkVarType.Int, 1),
            ("FuelLevel", SdkVarType.Float, 1), ("FuelLevelPct", SdkVarType.Float, 1),
            ("FuelUsePerHour", SdkVarType.Float, 1), ("Throttle", SdkVarType.Float, 1),
            ("Brake", SdkVarType.Float, 1), ("Clutch", SdkVarType.Float, 1),
            ("SteeringWheelAngle", SdkVarType.Float, 1), ("Gear", SdkVarType.Int, 1),
            ("Speed", SdkVarType.Float, 1), ("RPM", SdkVarType.Float, 1), ("BrakeABSactive", SdkVarType.Bool, 1),
            ("dcTractionControl", SdkVarType.Float, 1),
            ("Lap", SdkVarType.Int, 1), ("LapCompleted", SdkVarType.Int, 1), ("LapDistPct", SdkVarType.Float, 1),
            ("LapCurrentLapTime", SdkVarType.Float, 1), ("LapLastLapTime", SdkVarType.Float, 1),
            ("LapBestLapTime", SdkVarType.Float, 1),
            ("LapDeltaToBestLap", SdkVarType.Float, 1), ("LapDeltaToBestLap_OK", SdkVarType.Bool, 1),
            ("LapDeltaToSessionLastlLap", SdkVarType.Float, 1), ("LapDeltaToSessionLastlLap_OK", SdkVarType.Bool, 1),
            ("PlayerCarMyIncidentCount", SdkVarType.Int, 1), ("PlayerCarTeamIncidentCount", SdkVarType.Int, 1),
            ("PitSvFlags", SdkVarType.BitField, 1), ("PitSvFuel", SdkVarType.Float, 1),
            ("IsOnTrack", SdkVarType.Bool, 1), ("IsInGarage", SdkVarType.Bool, 1), ("IsOnTrackCar", SdkVarType.Bool, 1),
            ("CarLeftRight", SdkVarType.Int, 1), ("YawNorth", SdkVarType.Float, 1),
            ("CarIdxLap", SdkVarType.Int, cars), ("CarIdxLapCompleted", SdkVarType.Int, cars),
            ("CarIdxLapDistPct", SdkVarType.Float, cars), ("CarIdxPosition", SdkVarType.Int, cars),
            ("CarIdxClassPosition", SdkVarType.Int, cars), ("CarIdxF2Time", SdkVarType.Float, cars),
            ("CarIdxEstTime", SdkVarType.Float, cars), ("CarIdxLastLapTime", SdkVarType.Float, cars),
            ("CarIdxBestLapTime", SdkVarType.Float, cars), ("CarIdxOnPitRoad", SdkVarType.Bool, cars),
            ("CarIdxTrackSurface", SdkVarType.Int, cars), ("CarIdxSessionFlags", SdkVarType.BitField, cars),
            ("CarIdxTireCompound", SdkVarType.Int, cars),
        ];
    }
}
