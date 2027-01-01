using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Domain.Rules;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Support;

public static class TestData
{
    /// <summary>Adds a showtime of the first seeded movie, with one available seat per auditorium seat.</summary>
    public static Task<Showtime> CreateShowtimeAsync(
        CinemaApiFactory f,
        DateTime startsAt,
        int auditoriumId = 1,
        long basePriceVnd = 90_000) =>
        f.ExecuteDbAsync(async db =>
        {
            var movie = await db.Movies.OrderBy(m => m.Id).FirstAsync();
            var seats = await db.Seats.Where(s => s.AuditoriumId == auditoriumId).ToListAsync();
            if (seats.Count == 0)
            {
                throw new InvalidOperationException($"Auditorium {auditoriumId} has no seats.");
            }

            var showtime = new Showtime
            {
                MovieId = movie.Id,
                AuditoriumId = auditoriumId,
                StartsAt = startsAt,
                EndsAt = ShowtimeRules.EndsAt(startsAt, movie.DurationMinutes),
                BasePriceVnd = basePriceVnd,
                CreatedAt = f.Clock.GetUtcNow().UtcDateTime,
            };

            db.Showtimes.Add(showtime);
            db.ShowtimeSeats.AddRange(ShowtimeRules.CreateSeats(showtime, seats));
            await db.SaveChangesAsync();

            return showtime;
        });

    /// <summary>The first <paramref name="count"/> seats of one type, by row and number.</summary>
    public static Task<int[]> SeatIdsAsync(CinemaApiFactory f, int showtimeId, SeatType type, int count) =>
        f.ExecuteDbAsync(async db =>
        {
            var ids = await db.ShowtimeSeats
                .Where(s => s.ShowtimeId == showtimeId && s.Seat.Type == type)
                .OrderBy(s => s.Seat.Row)
                .ThenBy(s => s.Seat.Number)
                .Select(s => s.SeatId)
                .Take(count)
                .ToArrayAsync();

            return ids.Length == count
                ? ids
                : throw new InvalidOperationException(
                    $"Showtime {showtimeId} has only {ids.Length} {type} seats, {count} requested.");
        });
}
