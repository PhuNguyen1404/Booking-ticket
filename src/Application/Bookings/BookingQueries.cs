using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Bookings;

internal static class BookingQueries
{
    /// <summary>The one place that builds a <see cref="BookingDto"/>; null unless the user owns the booking.</summary>
    internal static async Task<BookingDto?> GetDtoAsync(
        IAppDbContext db, Guid bookingId, int userId, DateTime utcNow, CancellationToken ct)
    {
        var row = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && b.UserId == userId)
            .Select(b => new
            {
                b.Id,
                b.ShowtimeId,
                MovieTitle = b.Showtime.Movie.Title,
                AuditoriumName = b.Showtime.Auditorium.Name,
                b.Showtime.StartsAt,
                b.Status,
                b.ExpiresAt,
                b.TotalVnd,
                b.CreatedAt,
                b.PaidAt,
                b.CancelledAt,
                HasRefundPending = b.Payments.Any(p => p.Status == PaymentStatus.RefundPending),
                HasRefunded = b.Payments.Any(p => p.Status == PaymentStatus.Refunded),
                Seats = b.Seats
                    .OrderBy(s => s.Seat.Row)
                    .ThenBy(s => s.Seat.Number)
                    .Select(s => new BookingSeatDto(s.SeatId, s.Seat.Row, s.Seat.Number, s.PriceVnd))
                    .ToList(),
                Combos = b.Combos
                    .OrderBy(x => x.Combo.Name)
                    .Select(x => new BookingComboDto(x.ComboId, x.Combo.Name, x.Quantity, x.UnitPriceVnd))
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return null;
        }

        // The expiry rule lives in the domain entity; the row is only copied into it.
        var status = new Booking { Status = row.Status, ExpiresAt = row.ExpiresAt }.EffectiveStatus(utcNow);

        // Only a cancellation owes the customer money. A paid or open booking can carry the refund of a
        // payment attempt that lost (a parallel request, a lapsed hold); that is not the booking's refund.
        // Any refund still owed outweighs the ones already made, so the order of the payments does not matter.
        var refundStatus = (status, row.HasRefundPending, row.HasRefunded) switch
        {
            (not BookingStatus.Cancelled, _, _) => null,
            (_, true, _) => "Pending",
            (_, _, true) => "Refunded",
            _ => null,
        };

        return new BookingDto(
            row.Id,
            row.ShowtimeId,
            row.MovieTitle,
            row.AuditoriumName,
            row.StartsAt,
            status,
            row.ExpiresAt,
            row.TotalVnd,
            row.CreatedAt,
            row.PaidAt,
            row.CancelledAt,
            refundStatus,
            row.Seats,
            row.Combos);
    }
}
