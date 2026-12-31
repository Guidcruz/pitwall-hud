using Microsoft.Extensions.Logging;
using PitWall.Overlays.Hosting;

namespace PitWall.Overlays.Tests;

/// <summary>docs/11: um erro num overlay fica nele (log uma vez, "—" na janela) e ele volta sozinho.</summary>
public class OverlayGuardTests
{
    private sealed class CountingLogger : ILogger
    {
        public int Errors { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
                Errors++;
        }
    }

    [Fact]
    public void A_failing_overlay_is_logged_once_and_recovers_by_itself()
    {
        var logger = new CountingLogger();
        OverlayGuard.Logger = logger;
        var owner = new object();
        var other = new object();
        var events = new List<(object Owner, bool Failing)>();
        void Record(object o, bool f)
        {
            if (o == owner || o == other)
                events.Add((o, f));
        }
        OverlayGuard.FailingChanged += Record;
        try
        {
            var broken = true;
            Action update = () =>
            {
                if (broken)
                    throw new InvalidOperationException("quebrou");
            };

            OverlayGuard.Run(owner, "teste-guarda", update).Should().BeFalse();
            OverlayGuard.Run(owner, "teste-guarda", update).Should().BeFalse();
            OverlayGuard.Run(other, "teste-guarda-2", () => { }).Should().BeTrue();
            broken = false;
            OverlayGuard.Run(owner, "teste-guarda", update).Should().BeTrue();
            OverlayGuard.Run(owner, "teste-guarda", update).Should().BeTrue();

            events.Should().Equal((owner, true), (owner, false));
            logger.Errors.Should().Be(1);
        }
        finally
        {
            OverlayGuard.FailingChanged -= Record;
        }
    }
}
