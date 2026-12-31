using System.Diagnostics;

namespace PitWall.Core.Abstractions;

/// <summary>Relógio injetável, para os testes controlarem o tempo.</summary>
public interface IClock
{
    DateTime UtcNow { get; }

    /// <summary>Segundos monotônicos (não volta no tempo nem pula com o relógio do Windows).</summary>
    double MonotonicSeconds { get; }
}

public sealed class SystemClock : IClock
{
    public static SystemClock Instance { get; } = new();

    public DateTime UtcNow => DateTime.UtcNow;

    public double MonotonicSeconds => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
