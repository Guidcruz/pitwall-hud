namespace PitWall.Connectors.IRacing.Sdk;

/// <summary>
/// Layout da memória compartilhada do SDK do iRacing (irsdk_defines.h, versão 2). Tudo little-endian.
/// <code>
/// irsdk_header (112 bytes)
///   0 ver · 4 status · 8 tickRate · 12 sessionInfoUpdate · 16 sessionInfoLen · 20 sessionInfoOffset
///   24 numVars · 28 varHeaderOffset · 32 numBuf · 36 bufLen · 40 pad[2] · 48 varBuf[4] (16 bytes cada)
/// irsdk_varBuf: 0 tickCount · 4 bufOffset · 8 pad[2]
/// irsdk_varHeader (144 bytes): 0 type · 4 offset · 8 count · 12 countAsTime + pad · 16 name[32] · 48 desc[64] · 112 unit[32]
/// </code>
/// </summary>
internal static class SdkLayout
{
    /// <summary>
    /// Só para desenvolvimento: com a variável PITWALL_SDK_SUFFIX definida (ex.: "-sim"), app e tools/SdkSimulator
    /// usam outros nomes e o simulador roda mesmo com o jogo aberto.
    /// </summary>
    public static readonly string NameSuffix = Environment.GetEnvironmentVariable("PITWALL_SDK_SUFFIX") ?? "";

    public static readonly string MemoryMapName = @"Local\IRSDKMemMapFileName" + NameSuffix;
    public static readonly string DataValidEventName = @"Local\IRSDKDataValidEvent" + NameSuffix;

    public const int StatusConnected = 1;

    public const int HeaderSize = 112;
    public const int OffVer = 0;
    public const int OffStatus = 4;
    public const int OffTickRate = 8;
    public const int OffSessionInfoUpdate = 12;
    public const int OffSessionInfoLen = 16;
    public const int OffSessionInfoOffset = 20;
    public const int OffNumVars = 24;
    public const int OffVarHeaderOffset = 28;
    public const int OffNumBuf = 32;
    public const int OffBufLen = 36;
    public const int OffVarBufs = 48;

    public const int VarBufSize = 16;
    public const int MaxBufs = 4;

    public const int VarHeaderSize = 144;
    public const int VarOffType = 0;
    public const int VarOffOffset = 4;
    public const int VarOffCount = 8;
    public const int VarOffName = 16;
    public const int MaxNameLength = 32;

    /// <summary>Valores "sem limite" do SDK.</summary>
    public const int UnlimitedLaps = 32767;
    public const double UnlimitedTimeSec = 604800.0;
}

internal enum SdkVarType
{
    Char = 0,
    Bool = 1,
    Int = 2,
    BitField = 3,
    Float = 4,
    Double = 5,
}

/// <summary>Uma variável de telemetria localizada no buffer. <c>default</c> = variável inexistente.</summary>
internal readonly record struct SdkVar(string? Name, SdkVarType Type, int Offset, int Count)
{
    public bool Exists => Name is not null;

    public int ElementSize => Type switch
    {
        SdkVarType.Char or SdkVarType.Bool => 1,
        SdkVarType.Double => 8,
        _ => 4,
    };
}
