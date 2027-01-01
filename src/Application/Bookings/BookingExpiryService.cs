using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Bookings;

public sealed class BookingExpiryService(IAppDbContext db, TimeProvider timeProvider)
    : IBookingExpiryService, IApplicationService
{
    public Task<int> ExpireOverdueAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                await using var transaction = await db.Database.BeginTransactionAsync(token);

                // Safe with several instances running at once: each WHERE clause only matches rows still overdue.
                var expired = await db.Bookings
                    .Where(b => b.Status == BookingStatus.Pending && b.ExpiresAt < now)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(b => b.Status, BookingStatus.Expired)
                            .SetProperty(b => b.UpdatedAt, now),
                        token);

                await db.ShowtimeSeats
                    .Where(s => s.Status == SeatStatus.Held && s.HeldUntil < now)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(s => s.Status, SeatStatus.Available)
                            .SetProperty(s => s.BookingId, (Guid?)null)
                            .SetProperty(s => s.HeldUntil, (DateTime?)null),
                        token);

                await transaction.CommitAsync(token);

                return expired;
            },
            ct);
    }
}
