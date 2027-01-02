using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Application.Bookings;

public sealed class BookingService(IAppDbContext db, TimeProvider timeProvider, IOptions<BookingOptions> options)
    : IBookingService, IApplicationService
{
    public async Task<BookingDto> HoldAsync(int userId, HoldSeatsRequest request, CancellationToken ct)
    {
        var ids = request.SeatIds;
        var maxSeats = options.Value.MaxSeatsPerBooking;
        if (ids is null || ids.Length == 0 || ids.Length > maxSeats || ids.Distinct().Count() != ids.Length)
        {
            throw InvalidSeatIds($"Choose between 1 and {maxSeats} different seats.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        // Model validation rejects a missing showtime first; this covers callers that bypass it.
        var showtimeId = request.ShowtimeId
            ?? throw Invalid("showtimeId", "The ShowtimeId field is required.");

        var showtime = await db.Showtimes.AsNoTracking()
            .Where(s => s.Id == showtimeId)
            .Select(s => new { s.StartsAt, IsPublic = s.IsActive && s.Movie.IsActive })
            .FirstOrDefaultAsync(ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Showtime not found.");
        if (showtime.StartsAt <= now)
        {
            throw new AppException(ErrorCodes.ShowtimeClosed, "This showtime has already started.");
        }

        if (!showtime.IsPublic)
        {
            throw new AppException(ErrorCodes.ShowtimeClosed, "This showtime is not available.");
        }

        var known = await db.ShowtimeSeats.CountAsync(s => s.ShowtimeId == showtimeId && ids.Contains(s.SeatId), ct);
        if (known != ids.Length)
        {
            throw InvalidSeatIds("Some seats do not belong to this showtime.");
        }

        // A deadlock makes the retry strategy run the whole delegate again.
        var bookingId = await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                await using var transaction = await db.Database.BeginTransactionAsync(token);

                var booking = new Booking
                {
                    Id = Guid.CreateVersion7(),
                    UserId = userId,
                    ShowtimeId = showtimeId,
                    Status = BookingStatus.Pending,
                    ExpiresAt = now.AddMinutes(options.Value.HoldMinutes),
                    CreatedAt = now,
                    UpdatedAt = now,
                    TotalVnd = 0,
                };
                db.Bookings.Add(booking);
                await db.SaveChangesAsync(token);

                // The WHERE clause plus the row count is what prevents a double hold:
                // SQL Server evaluates the condition again after waiting for a row lock.
                var updated = await db.ShowtimeSeats
                    .Where(s => s.ShowtimeId == showtimeId && ids.Contains(s.SeatId)
                        && (s.Status == SeatStatus.Available || (s.Status == SeatStatus.Held && s.HeldUntil < now)))
                    .ExecuteUpdateAsync(
                        x => x.SetProperty(s => s.Status, SeatStatus.Held)
                            .SetProperty(s => s.BookingId, booking.Id)
                            .SetProperty(s => s.HeldUntil, booking.ExpiresAt),
                        token);
                if (updated != ids.Length)
                {
                    await transaction.RollbackAsync(token);

                    // Thrown outside, so that the retry strategy never sees an expected failure.
                    return (Guid?)null;
                }

                var held = await db.ShowtimeSeats.AsNoTracking()
                    .Where(s => s.ShowtimeId == showtimeId && s.BookingId == booking.Id)
                    .Select(s => new { s.SeatId, s.PriceVnd })
                    .ToListAsync(token);
                db.BookingSeats.AddRange(held.Select(s => new BookingSeat
                {
                    BookingId = booking.Id,
                    SeatId = s.SeatId,
                    ShowtimeId = showtimeId,
                    PriceVnd = s.PriceVnd,
                }));
                booking.TotalVnd = held.Sum(s => s.PriceVnd);

                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);

                return booking.Id;
            },
            ct);

        if (bookingId is null)
        {
            throw await SeatUnavailableAsync(showtimeId, ids, now, ct);
        }

        return await GetAsync(userId, bookingId.Value, ct);
    }

    public async Task<BookingDto> GetAsync(int userId, Guid bookingId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return await BookingQueries.GetDtoAsync(db, bookingId, userId, now, ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Booking not found.");
    }

    public async Task<PagedResult<BookingSummaryDto>> ListMineAsync(
        int userId, int? page, int? pageSize, CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = Paging.Normalize(page, pageSize);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var mine = db.Bookings.AsNoTracking().Where(b => b.UserId == userId);
        var totalCount = await mine.CountAsync(ct);

        // A page beyond the int range of Skip holds no rows, so it is answered without querying.
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<BookingSummaryDto>([], normalizedPage, normalizedPageSize, totalCount);
        }

        var rows = await mine
            .OrderByDescending(b => b.CreatedAt)
            .ThenByDescending(b => b.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .Select(b => new
            {
                b.Id,
                MovieTitle = b.Showtime.Movie.Title,
                b.Showtime.StartsAt,
                b.Status,
                b.ExpiresAt,
                b.TotalVnd,
                SeatCount = b.Seats.Count,
                b.CreatedAt,
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new BookingSummaryDto(
                r.Id,
                r.MovieTitle,
                r.StartsAt,
                new Booking { Status = r.Status, ExpiresAt = r.ExpiresAt }.EffectiveStatus(now),
                r.TotalVnd,
                r.SeatCount,
                r.CreatedAt))
            .ToList();

        return new PagedResult<BookingSummaryDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    private async Task<AppException> SeatUnavailableAsync(
        int showtimeId, int[] ids, DateTime now, CancellationToken ct)
    {
        var unavailable = await db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.ShowtimeId == showtimeId && ids.Contains(s.SeatId)
                && !(s.Status == SeatStatus.Available || (s.Status == SeatStatus.Held && s.HeldUntil < now)))
            .OrderBy(s => s.SeatId)
            .Select(s => s.SeatId)
            .ToArrayAsync(ct);

        return new AppException(ErrorCodes.SeatUnavailable, "Some seats are no longer available.")
        {
            Extensions = new Dictionary<string, object?> { ["unavailableSeatIds"] = unavailable },
        };
    }

    private static AppException InvalidSeatIds(string message) => Invalid("seatIds", message);

    private static AppException Invalid(string field, string message) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.")
        {
            FieldErrors = new Dictionary<string, string[]> { [field] = [message] },
        };
}
