using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Application.Bookings;

public sealed class BookingCancellationService(
    IAppDbContext db,
    IPaymentGateway gateway,
    TimeProvider timeProvider,
    IOptions<BookingOptions> options,
    ILogger<BookingCancellationService> logger)
    : IBookingCancellationService, IApplicationService
{
    public async Task<BookingDto> CancelAsync(int userId, Guid id, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var booking = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == id && b.UserId == userId)
            .Select(b => new { b.Status, b.ExpiresAt, b.Showtime.StartsAt })
            .FirstOrDefaultAsync(ct)
            ?? throw NotFound();

        // The expiry rule lives in the domain entity; the row is only copied into it.
        switch (new Booking { Status = booking.Status, ExpiresAt = booking.ExpiresAt }.EffectiveStatus(now))
        {
            case BookingStatus.Expired:
                throw new AppException(ErrorCodes.BookingExpired, "This booking has expired.");

            case BookingStatus.Pending:
                if (!await CancelPendingAsync(id, now, ct))
                {
                    await EnsureCancelledElsewhereAsync(id, ct);
                }

                break;

            case BookingStatus.Paid:
                if (now > booking.StartsAt.AddMinutes(-options.Value.CancelCutoffMinutes))
                {
                    throw new AppException(
                        ErrorCodes.CancelWindowClosed, "It is too close to the showtime to cancel this booking.");
                }

                if (await CancelPaidAsync(id, now, ct))
                {
                    // Only the call that won the cancellation refunds, so the money goes back once.
                    await RefundAsync(id);
                }
                else
                {
                    await EnsureCancelledElsewhereAsync(id, ct);
                }

                break;
        }

        return await BookingQueries.GetDtoAsync(db, id, userId, now, ct) ?? throw NotFound();
    }

    /// <summary>False when the booking is no longer pending.</summary>
    private Task<bool> CancelPendingAsync(Guid id, DateTime now, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                await using var transaction = await db.Database.BeginTransactionAsync(token);

                if (!await MarkCancelledAsync(id, BookingStatus.Pending, now, token))
                {
                    return false;
                }

                await db.ShowtimeSeats
                    .Where(s => s.BookingId == id && s.Status == SeatStatus.Held)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(s => s.Status, SeatStatus.Available)
                            .SetProperty(s => s.BookingId, (Guid?)null)
                            .SetProperty(s => s.HeldUntil, (DateTime?)null),
                        token);

                await transaction.CommitAsync(token);

                return true;
            },
            ct);

    /// <summary>False when the booking is no longer paid.</summary>
    private Task<bool> CancelPaidAsync(Guid id, DateTime now, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                await using var transaction = await db.Database.BeginTransactionAsync(token);

                if (!await MarkCancelledAsync(id, BookingStatus.Paid, now, token))
                {
                    return false;
                }

                await db.ShowtimeSeats
                    .Where(s => s.BookingId == id && s.Status == SeatStatus.Booked)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(s => s.Status, SeatStatus.Available)
                            .SetProperty(s => s.BookingId, (Guid?)null),
                        token);

                await db.Payments
                    .Where(p => p.BookingId == id && p.Status == PaymentStatus.Succeeded)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(p => p.Status, PaymentStatus.RefundPending)
                            .SetProperty(p => p.UpdatedAt, now),
                        token);

                await transaction.CommitAsync(token);

                return true;
            },
            ct);

    private async Task<bool> MarkCancelledAsync(Guid id, BookingStatus expected, DateTime now, CancellationToken ct) =>
        await db.Bookings
            .Where(b => b.Id == id && b.Status == expected)
            .ExecuteUpdateAsync(
                x => x.SetProperty(b => b.Status, BookingStatus.Cancelled)
                    .SetProperty(b => b.CancelledAt, now)
                    .SetProperty(b => b.UpdatedAt, now),
                ct) == 1;

    /// <summary>After a lost update: a parallel cancellation is a success, any other change is not.</summary>
    private async Task EnsureCancelledElsewhereAsync(Guid id, CancellationToken ct)
    {
        var status = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == id)
            .Select(b => b.Status)
            .FirstOrDefaultAsync(ct);
        if (status != BookingStatus.Cancelled)
        {
            throw new AppException(ErrorCodes.BookingNotPending, "The booking changed while it was being cancelled.");
        }
    }

    // The database is committed first and the irreversible provider call comes afterwards (BE-15):
    // a payment left in RefundPending records a refund that is still owed and can be repeated.
    // The booking is cancelled at this point, so nothing here is linked to the request: a client that
    // disconnects does not stop the refund. A provider failure leaves the payment RefundPending instead of
    // failing the cancellation, which is already done.
    private async Task RefundAsync(Guid bookingId)
    {
        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.BookingId == bookingId && p.Status == PaymentStatus.RefundPending)
            .Select(p => new { p.Id, p.ProviderReference, p.AmountVnd })
            .ToListAsync(CancellationToken.None);

        foreach (var payment in payments)
        {
            if (payment.ProviderReference is null)
            {
                // Without a reference the provider cannot tell which charge to give back.
                logger.LogWarning(
                    "Refund pending for booking {BookingId}: payment {PaymentId} has no provider reference",
                    bookingId,
                    payment.Id);
                continue;
            }

            PaymentResult result;
            try
            {
                result = await gateway.RefundWithTimeoutAsync(
                    payment.ProviderReference, payment.AmountVnd, timeProvider, options.Value);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex, "Refund pending for booking {BookingId}, payment {PaymentId}", bookingId, payment.Id);
                continue;
            }

            if (!result.Succeeded)
            {
                logger.LogWarning(
                    "Refund pending for booking {BookingId}, payment {PaymentId}: {FailureReason}",
                    bookingId,
                    payment.Id,
                    result.FailureReason);
                continue;
            }

            try
            {
                await db.Payments
                    .Where(p => p.Id == payment.Id && p.Status == PaymentStatus.RefundPending)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(p => p.Status, PaymentStatus.Refunded)
                            .SetProperty(p => p.UpdatedAt, timeProvider.GetUtcNow().UtcDateTime),
                        CancellationToken.None);
            }
            catch (Exception ex)
            {
                // The money went back but the record still says RefundPending; a repeat must check the provider.
                logger.LogError(
                    ex,
                    "Refund of payment {PaymentId} for booking {BookingId} succeeded but could not be recorded",
                    payment.Id,
                    bookingId);
            }
        }
    }

    private static AppException NotFound() => new(ErrorCodes.NotFound, "Booking not found.");
}
