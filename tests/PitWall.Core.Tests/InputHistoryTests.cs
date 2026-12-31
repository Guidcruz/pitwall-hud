using FluentAssertions;
using PitWall.Core.Telemetry;
using Xunit;

namespace PitWall.Core.Tests;

public class InputHistoryTests
{
    [Fact]
    public void Keeps_the_newest_samples_in_order()
    {
        var history = new InputHistory(4);
        for (var i = 1; i <= 6; i++)
            history.Add(i, i / 10.0, 0, 0);

        history.Count.Should().Be(4);
        Enumerable.Range(0, 4).Select(i => history[i].Time).Should().Equal(3, 4, 5, 6);
        history.Last!.Value.Throttle.Should().Be(0.6);
    }

    [Fact]
    public void Ignores_repeated_frames_and_restarts_when_time_goes_back()
    {
        var history = new InputHistory(10);
        history.Add(10, 1, 0, 0);
        history.Add(10, 0.5, 0, 0);
        history.Count.Should().Be(1);

        history.Add(9.9, 0.5, 0, 0); // oscilação mínima: ignora
        history.Count.Should().Be(1);

        history.Add(2, 0.3, 0, 0); // nova sessão / replay
        history.Count.Should().Be(1);
        history[0].Time.Should().Be(2);
    }

    [Fact]
    public void Clamps_pedals_and_finds_the_start_of_the_window()
    {
        var history = new InputHistory(100);
        for (var i = 0; i < 50; i++)
            history.Add(i * 0.1, 1.2, -0.1, 0.5);

        history[0].Throttle.Should().Be(1);
        history[0].Brake.Should().Be(0);
        history.FirstAtOrAfter(1.95).Should().Be(20);
        history.FirstAtOrAfter(-5).Should().Be(0);
        history.FirstAtOrAfter(99).Should().Be(50);
    }
}
