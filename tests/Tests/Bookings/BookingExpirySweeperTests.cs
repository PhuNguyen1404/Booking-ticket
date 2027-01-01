using System.Collections.Concurrent;

using CinemaBooking.Api.Background;
using CinemaBooking.Application.Bookings;
using CinemaBooking.Application.Common;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CinemaBooking.Tests.Bookings;

public sealed class BookingExpirySweeperTests
{
    [Fact]
    public Task A_failed_round_is_logged_and_the_next_round_still_runs() =>
        AssertNextRoundRunsAfterAsync(new InvalidOperationException("first round fails"));

    // A cancellation that does not come from the host, such as a database command timeout, is just a failed round.
    [Fact]
    public Task A_round_cancelled_by_something_else_than_the_host_does_not_stop_the_sweeper() =>
        AssertNextRoundRunsAfterAsync(new OperationCanceledException("first round fails"));

    private static async Task AssertNextRoundRunsAfterAsync(Exception firstFailure)
    {
        var expiry = new FailingOnceExpiryService(firstFailure);
        await using var provider = new ServiceCollection()
            .AddSingleton<IBookingExpiryService>(expiry)
            .BuildServiceProvider();
        var clock = new TimerSignallingTimeProvider();
        var logger = new RecordingLogger();
        using var sweeper = new BookingExpirySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new BookingOptions { ExpirySweepSeconds = 10 }),
            clock,
            logger);

        await sweeper.StartAsync(CancellationToken.None);
        // The host runs ExecuteAsync in the background, so the clock must not move before the timer exists.
        await clock.TimerCreated.WaitAsync(TimeSpan.FromSeconds(5));
        clock.Advance(TimeSpan.FromSeconds(10));
        await WaitForCallsAsync(expiry, 1);
        clock.Advance(TimeSpan.FromSeconds(10));
        await WaitForCallsAsync(expiry, 2);
        await sweeper.StopAsync(CancellationToken.None);

        var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Same(firstFailure, error.Exception);
    }

    private static async Task WaitForCallsAsync(FailingOnceExpiryService expiry, int calls)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (expiry.Calls < calls)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class FailingOnceExpiryService(Exception firstFailure) : IBookingExpiryService
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task<int> ExpireOverdueAsync(CancellationToken ct) =>
            Interlocked.Increment(ref _calls) == 1
                ? throw firstFailure
                : Task.FromResult(0);
    }

    private sealed class TimerSignallingTimeProvider : FakeTimeProvider
    {
        private readonly TaskCompletionSource _timerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task TimerCreated => _timerCreated.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _timerCreated.TrySetResult();

            return timer;
        }
    }

    private sealed class RecordingLogger : ILogger<BookingExpirySweeper>
    {
        public ConcurrentQueue<(LogLevel Level, Exception? Exception)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue((logLevel, exception));
    }
}
