using PitWall.Connectors.IRacing.Sdk;

namespace PitWall.Connectors.IRacing.Tests;

public class SdkReaderTests
{
    private static FakeSdkMemory Memory(int numBuf = 1) => new(
    [
        ("Speed", SdkVarType.Float, 1),
        ("Gear", SdkVarType.Int, 1),
        ("SessionTime", SdkVarType.Double, 1),
        ("IsOnTrack", SdkVarType.Bool, 1),
        ("SessionFlags", SdkVarType.BitField, 1),
        ("CarIdxLapDistPct", SdkVarType.Float, 64),
    ], "---\nWeekendInfo:\n TrackName: test\n", numBuf);

    [Fact]
    public void Reads_each_variable_type()
    {
        var mem = Memory();
        mem.Set("Speed", 52.5).Set("Gear", 4).Set("SessionTime", 1234.5678).Set("IsOnTrack", 1)
            .Set("SessionFlags", 0x10004).Set("CarIdxLapDistPct", 0.75, index: 12);
        mem.Commit(tick: 10);
        var reader = new SdkReader(mem);

        reader.TryReadFrame().Should().BeTrue();

        reader.GetDouble(reader.Find("Speed")).Should().BeApproximately(52.5, 1e-6);
        reader.GetInt(reader.Find("Gear")).Should().Be(4);
        reader.GetDouble(reader.Find("SessionTime")).Should().Be(1234.5678);
        reader.GetBool(reader.Find("IsOnTrack")).Should().BeTrue();
        reader.GetInt(reader.Find("SessionFlags")).Should().Be(0x10004);
        reader.GetDouble(reader.Find("CarIdxLapDistPct"), 12).Should().BeApproximately(0.75, 1e-6);
        reader.TickRate.Should().Be(60);
    }

    [Fact]
    public void Missing_variable_or_index_out_of_range_is_null()
    {
        var mem = Memory();
        mem.Commit(1);
        var reader = new SdkReader(mem);
        reader.TryReadFrame();

        reader.Find("DoesNotExist").Exists.Should().BeFalse();
        reader.GetDouble(reader.Find("DoesNotExist")).Should().BeNull();
        reader.GetDouble(reader.Find("CarIdxLapDistPct"), 64).Should().BeNull();
        reader.GetDouble(reader.Find("Speed"), 1).Should().BeNull();
    }

    [Fact]
    public void Same_tick_is_not_a_new_frame()
    {
        var mem = Memory();
        mem.Commit(5);
        var reader = new SdkReader(mem);

        reader.TryReadFrame().Should().BeTrue();
        reader.TryReadFrame().Should().BeFalse();

        mem.Commit(6);
        reader.TryReadFrame().Should().BeTrue();
        reader.LastTickCount.Should().Be(6);
    }

    [Fact]
    public void Picks_the_buffer_with_the_highest_tick()
    {
        var mem = Memory(numBuf: 3);
        mem.Set("Gear", 1, buf: 0).Set("Gear", 3, buf: 1).Set("Gear", 2, buf: 2);
        mem.Commit(100, buf: 0);
        mem.Commit(102, buf: 1);
        mem.Commit(101, buf: 2);
        var reader = new SdkReader(mem);

        reader.TryReadFrame().Should().BeTrue();
        reader.GetInt(reader.Find("Gear")).Should().Be(3);
    }

    [Fact]
    public void Not_connected_gives_no_frame()
    {
        var mem = Memory();
        mem.Commit(1);
        mem.SetConnected(false);
        var reader = new SdkReader(mem);

        reader.TryReadFrame().Should().BeFalse();
        reader.IsConnected.Should().BeFalse();
    }

    [Fact]
    public void Reads_session_info_yaml()
    {
        var reader = new SdkReader(Memory());
        reader.TryReadFrame();
        var yaml = System.Text.Encoding.Latin1.GetString(reader.SessionInfoBytes());
        yaml.Should().Contain("TrackName: test").And.NotContain("\0");
    }
}
