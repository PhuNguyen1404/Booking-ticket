using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Application.Bookings;

public sealed class BookingPaymentService(
    IAppDbContext db,
    IPaymentGateway gateway,
    TimeProvider timeProvider,
    IOptions<BookingOptions> options,
    ILogger<BookingPaymentService> logger)
    : IBookingPaymentService, IApplicationService
{
    private enum CommitResult
    {
        Paid,
        NotPending,
        Expired,
        ComboUnavailable,
    }

    private sealed record ComboCharge(int ComboId, int Quantity, long UnitPriceVnd);

    public async Task<BookingDto> PayAsync(
        int userId,
        Guid bookingId,
        PaymentOutcome outcome,
        IReadOnlyList<ComboLineRequest> combos,
        CancellationToken ct)
    {
        var startedAt = UtcNow();
        EnsureValidLines(combos);

        var booking = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && b.UserId == userId)
            .Select(b => new { b.Status, b.ExpiresAt, b.TotalVnd, SeatCount = b.Seats.Count })
            .FirstOrDefaultAsync(ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Booking not found.");

        // A repeated request must not charge again.
        if (booking.Status == BookingStatus.Paid)
        {
            return await GetDtoAsync(userId, bookingId, ct);
        }

        if (booking.Status is BookingStatus.Cancelled or BookingStatus.Expired)
        {
            throw NotPending();
        }

        var effective = new Booking { Status = booking.Status, ExpiresAt = booking.ExpiresAt }
            .EffectiveStatus(startedAt);
        if (effective == BookingStatus.Expired)
        {
            throw Expired();
        }

        var lines = await PriceCombosAsync(combos, ct);

        // A pending booking's total is the price of its seats alone; combos are only added by the commit.
        var seatTotal = booking.TotalVnd;
        var amount = seatTotal + lines.Sum(l => l.Quantity * l.UnitPriceVnd);

        // No transaction is open while the network is called (BE-14). The charge comes first and the commit
        // second; a commit that does not happen is compensated by a refund (BE-15).
        var charge = await ChargeAsync(bookingId, amount, outcome, ct);

        // From here on the provider has answered, so a client that disconnects must not stop the bookkeeping.
        if (!charge.Succeeded)
        {
            logger.LogInformation(
                "Payment was declined for booking {BookingId}: {FailureReason}", bookingId, charge.FailureReason);

            db.Payments.Add(NewPayment(
                Guid.CreateVersion7(), bookingId, amount, PaymentStatus.Declined,
                charge.ProviderReference, startedAt, startedAt));
            await db.SaveChangesAsync(CancellationToken.None);

            throw new AppException(ErrorCodes.PaymentDeclined, "The payment was declined.");
        }

        var paymentId = Guid.CreateVersion7();
        CommitResult result;
        try
        {
            result = await CommitAsync(
                bookingId, paymentId, seatTotal, amount, lines, booking.SeatCount, charge.ProviderReference);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Saving the payment failed for booking {BookingId}", bookingId);

            // The error may have arrived after the database applied the commit.
            if (!await IsCommittedAsync(paymentId, bookingId))
            {
                await RefundAsync(bookingId, amount, charge.ProviderReference, startedAt);
                throw;
            }

            result = CommitResult.Paid;
        }

        if (result != CommitResult.Paid)
        {
            await RefundAsync(bookingId, amount, charge.ProviderReference, startedAt);

            if (result == CommitResult.Expired)
            {
                throw Expired();
            }

            if (result == CommitResult.ComboUnavailable)
            {
                throw ComboUnavailable();
            }

            var status = await db.Bookings.AsNoTracking()
                .Where(b => b.Id == bookingId)
                .Select(b => b.Status)
                .FirstOrDefaultAsync(ct);

            // Paid means that a parallel request won; this one has already given its charge back.
            if (status != BookingStatus.Paid)
            {
                throw NotPending();
            }
        }

        return await GetDtoAsync(userId, bookingId, ct);
    }

    private static void EnsureValidLines(IReadOnlyList<ComboLineRequest> combos)
    {
        // Model validation does not look at a null element of the list.
        if (combos.Any(l => l is null))
        {
            throw InvalidCombos("A combo line must not be empty.");
        }

        if (combos.DistinctBy(l => l.ComboId).Count() != combos.Count)
        {
            throw InvalidCombos("Each combo may appear only once.");
        }
    }

    /// <summary>Takes the prices from the database; the client only names the combos (BE-3).</summary>
    private async Task<List<ComboCharge>> PriceCombosAsync(
        IReadOnlyList<ComboLineRequest> combos, CancellationToken ct)
    {
        if (combos.Count == 0)
        {
            return [];
        }

        var ids = combos.Select(l => l.ComboId!.Value).ToList();
        var prices = await db.Combos.AsNoTracking()
            .Where(c => ids.Contains(c.Id) && c.IsActive)
            .Select(c => new { c.Id, c.PriceVnd })
            .ToDictionaryAsync(c => c.Id, c => c.PriceVnd, ct);
        if (prices.Count != ids.Count)
        {
            throw ComboUnavailable();
        }

        return [.. combos.Select(l => new ComboCharge(l.ComboId!.Value, l.Quantity, prices[l.ComboId!.Value]))];
    }

    // Accepted limitation: a real provider may have taken the money of a charge that timed out here.
    // The fake gateway cannot do that.
    private async Task<PaymentResult> ChargeAsync(
        Guid bookingId, long amountVnd, PaymentOutcome outcome, CancellationToken ct)
    {
        var startedAt = timeProvider.GetTimestamp();

        try
        {
            return await gateway.ChargeWithTimeoutAsync(
                bookingId, amountVnd, outcome, timeProvider, options.Value, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "Payment charge failed for booking {BookingId} after {ElapsedMs} ms",
                bookingId,
                (long)timeProvider.GetElapsedTime(startedAt).TotalMilliseconds);

            throw new AppException(
                ErrorCodes.PaymentProviderError, "The payment provider could not process the payment.");
        }
    }

    private async Task<CommitResult> CommitAsync(
        Guid bookingId,
        Guid paymentId,
        long seatTotalVnd,
        long amountVnd,
        List<ComboCharge> lines,
        int seatCount,
        string? providerReference)
    {
        // Read again: time has passed while the provider was working.
        var now = UtcNow();

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                // A retry after a commit whose answer was lost must not count as somebody else's payment.
                if (await db.Payments.AnyAsync(p => p.Id == paymentId, token))
                {
                    return CommitResult.Paid;
                }

                await using var transaction = await db.Database.BeginTransactionAsync(token);

                var paid = await db.Bookings
                    .Where(b => b.Id == bookingId
                        && b.Status == BookingStatus.Pending
                        && b.TotalVnd == seatTotalVnd)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(b => b.Status, BookingStatus.Paid)
                            .SetProperty(b => b.TotalVnd, amountVnd)
                            .SetProperty(b => b.PaidAt, now)
                            .SetProperty(b => b.UpdatedAt, now),
                        token);
                if (paid == 0)
                {
                    await transaction.RollbackAsync(token);
                    return CommitResult.NotPending;
                }

                var booked = await db.ShowtimeSeats
                    .Where(s => s.BookingId == bookingId && s.Status == SeatStatus.Held && s.HeldUntil >= now)
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(s => s.Status, SeatStatus.Booked)
                            .SetProperty(s => s.HeldUntil, (DateTime?)null),
                        token);
                if (booked != seatCount)
                {
                    await transaction.RollbackAsync(token);
                    return CommitResult.Expired;
                }

                if (lines.Count > 0)
                {
                    // Read again inside the transaction: a combo can be hidden or deleted during the charge.
                    // The price stays the one that was charged.
                    var ids = lines.Select(l => l.ComboId).ToList();
                    if (await db.Combos.CountAsync(c => ids.Contains(c.Id) && c.IsActive, token) != lines.Count)
                    {
                        await transaction.RollbackAsync(token);
                        return CommitResult.ComboUnavailable;
                    }

                    // New entities on every attempt: a retry starts from a cleared change tracker.
                    db.BookingCombos.AddRange(lines.Select(l => new BookingCombo
                    {
                        BookingId = bookingId,
                        ComboId = l.ComboId,
                        Quantity = l.Quantity,
                        UnitPriceVnd = l.UnitPriceVnd,
                    }));
                }

                db.Payments.Add(NewPayment(
                    paymentId, bookingId, amountVnd, PaymentStatus.Succeeded, providerReference, now, now));
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);

                return CommitResult.Paid;
            },
            CancellationToken.None);
    }

    private async Task<bool> IsCommittedAsync(Guid paymentId, Guid bookingId)
    {
        try
        {
            return await db.Payments.AnyAsync(p => p.Id == paymentId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Unknown counts as not committed: money without a ticket is the outcome to avoid.
            logger.LogError(ex, "Could not check the saved payment of booking {BookingId}", bookingId);
            return false;
        }
    }

    /// <summary>
    /// Gives a charge back and records it; never throws, so that the caller reports why the payment failed.
    /// The record carries the start of the attempt. It does not change what a paid booking shows: a refund
    /// status is only reported for a cancelled booking (<see cref="BookingQueries"/>).
    /// </summary>
    private async Task RefundAsync(Guid bookingId, long amountVnd, string? providerReference, DateTime startedAt)
    {
        var status = await TryRefundAsync(bookingId, amountVnd, providerReference)
            ? PaymentStatus.Refunded
            : PaymentStatus.RefundPending;

        try
        {
            db.ChangeTracker.Clear();
            db.Payments.Add(NewPayment(
                Guid.CreateVersion7(), bookingId, amountVnd, status, providerReference, startedAt, UtcNow()));
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Could not record a {PaymentStatus} payment for booking {BookingId}, reference {ProviderReference}",
                status,
                bookingId,
                providerReference);
        }
    }

    private async Task<bool> TryRefundAsync(Guid bookingId, long amountVnd, string? providerReference)
    {
        if (providerReference is null)
        {
            logger.LogError("No provider reference to refund for booking {BookingId}", bookingId);
            return false;
        }

        try
        {
            var refund = await gateway.RefundWithTimeoutAsync(
                providerReference, amountVnd, timeProvider, options.Value);
            if (!refund.Succeeded)
            {
                logger.LogError(
                    "Refund was rejected for booking {BookingId}: {FailureReason}", bookingId, refund.FailureReason);
            }

            return refund.Succeeded;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Refund failed for booking {BookingId}", bookingId);
            return false;
        }
    }

    private async Task<BookingDto> GetDtoAsync(int userId, Guid bookingId, CancellationToken ct) =>
        await BookingQueries.GetDtoAsync(db, bookingId, userId, UtcNow(), ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Booking not found.");

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;

    private static Payment NewPayment(
        Guid id,
        Guid bookingId,
        long amountVnd,
        PaymentStatus status,
        string? providerReference,
        DateTime createdAt,
        DateTime updatedAt) => new()
        {
            Id = id,
            BookingId = bookingId,
            AmountVnd = amountVnd,
            Status = status,
            ProviderReference = providerReference,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt,
        };

    private static AppException NotPending() =>
        new(ErrorCodes.BookingNotPending, "This booking can no longer be paid.");

    private static AppException Expired() =>
        new(ErrorCodes.BookingExpired, "The seat hold of this booking has expired.");

    private static AppException ComboUnavailable() =>
        new(ErrorCodes.ComboUnavailable, "A combo is no longer available.");

    private static AppException InvalidCombos(string message) =>
        new(ErrorCodes.ValidationFailed, message)
        {
            FieldErrors = new Dictionary<string, string[]> { ["combos"] = [message] },
        };
}
