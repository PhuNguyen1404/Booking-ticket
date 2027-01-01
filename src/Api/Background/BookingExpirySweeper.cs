using CinemaBooking.Application.Bookings;
using CinemaBooking.Application.Common;

using Microsoft.Extensions.Options;

namespace CinemaBooking.Api.Background;

/// <summary>Periodically expires overdue bookings so that their seats can be sold again.</summary>
public sealed class BookingExpirySweeper(
    IServiceScopeFactory scopeFactory,
    IOptions<BookingOptions> options,
    TimeProvider timeProvider,
    ILogger<BookingExpirySweeper> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ExpirySweepEnabled)
        {
            logger.LogInformation("The booking expiry sweeper is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(options.Value.ExpirySweepSeconds), timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var expiry = scope.ServiceProvider.GetRequiredService<IBookingExpiryService>();

                var expired = await expiry.ExpireOverdueAsync(stoppingToken);
                if (expired > 0)
                {
                    logger.LogInformation("Expired {Count} overdue bookings.", expired);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // One failed round must not end the service; the next tick tries again. That includes a
                // cancellation that did not come from the host, such as a database command timeout.
                logger.LogError(ex, "The booking expiry sweep failed.");
            }
        }
    }
}
