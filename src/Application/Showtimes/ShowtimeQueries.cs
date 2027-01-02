using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Showtimes;

public sealed class ShowtimeQueries(IAppDbContext db, TimeProvider timeProvider) : IShowtimeQueries, IApplicationService
{
    public async Task<SeatMapDto> GetSeatMapAsync(int showtimeId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var header = await db.Showtimes.AsNoTracking()
            .Where(s => s.Id == showtimeId && s.IsActive && s.Movie.IsActive)
            .Select(s => new { s.Id, MovieTitle = s.Movie.Title, AuditoriumName = s.Auditorium.Name, s.StartsAt })
            .FirstOrDefaultAsync(ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Showtime not found.");

        var rows = await db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.ShowtimeId == showtimeId)
            .OrderBy(s => s.Seat.Row)
            .ThenBy(s => s.Seat.Number)
            .Select(s => new { s.SeatId, s.Seat.Row, s.Seat.Number, s.Seat.Type, s.PriceVnd, s.Status, s.HeldUntil })
            .ToListAsync(ct);

        // The expiry rule lives in the domain entity; the row is only copied into it.
        var seats = rows.Select(r => new SeatDto(
                r.SeatId,
                r.Row,
                r.Number,
                r.Type,
                r.PriceVnd,
                new ShowtimeSeat { Status = r.Status, HeldUntil = r.HeldUntil }.EffectiveStatus(now)))
            .ToList();

        return new SeatMapDto(header.Id, header.MovieTitle, header.AuditoriumName, header.StartsAt, seats);
    }
}
