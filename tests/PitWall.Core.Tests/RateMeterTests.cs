using PitWall.Core.Telemetry;

namespace PitWall.Core.Tests;

public class RateMeterTests
{
    [Fact]
    public void Sixty_ticks_in_one_second_is_60_hz()
    {
        var meter = new RateMeter();
        for (var i = 0; i <= 60; i++)
            meter.Tick(i / 60.0);

        meter.RateHz.Should().BeApproximately(60, 1);
    }

    [Fact]
    public void Rate_is_zero_before_the_first_window()
    {
        var meter = new RateMeter();
        meter.Tick(0);
        meter.Tick(0.5);
        meter.RateHz.Should().Be(0);
    }

    [Fact]
    public void Rate_drops_when_ticks_stop()
    {
        var meter = new RateMeter();
        for (var i = 0; i <= 60; i++)
            meter.Tick(i / 60.0);

        meter.Update(3.0);

        meter.RateHz.Should().Be(0);
    }

    [Fact]
    public void Reset_clears_the_rate()
    {
        var meter = new RateMeter();
        for (var i = 0; i <= 60; i++)
            meter.Tick(i / 60.0);
        meter.Reset();
        meter.RateHz.Should().Be(0);
    }
}
