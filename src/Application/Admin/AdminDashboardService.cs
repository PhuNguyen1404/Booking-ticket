using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Admin;

public sealed class AdminDashboardService(IAppDbContext db, TimeProvider timeProvider)
    : IAdminDashboardService, IApplicationService
{
    private const int DefaultRangeDays = 30;
    private const int MaxRangeDays = 366;
    private const int MaxMovies = 100;

    public async Task<MovieSalesReportDto> GetMovieSalesAsync(
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var (start, end) = Range(from, to);

        var paid = db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Paid && b.PaidAt >= start && b.PaidAt < end);

        var bookings = await paid
            .GroupBy(b => b.Showtime.MovieId)
            .Select(g => new { MovieId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var seats = await paid
            .SelectMany(b => b.Seats, (b, s) => new { b.Showtime.MovieId, s.PriceVnd })
            .GroupBy(x => x.MovieId)
            .Select(g => new { MovieId = g.Key, Tickets = g.Count(), Revenue = g.Sum(x => x.PriceVnd) })
            .ToDictionaryAsync(x => x.MovieId, ct);
        var combos = await paid
            .SelectMany(b => b.Combos, (b, c) => new { b.Showtime.MovieId, c.Quantity, c.UnitPriceVnd })
            .GroupBy(x => x.MovieId)
            .Select(g => new { MovieId = g.Key, Revenue = g.Sum(x => (long)x.Quantity * x.UnitPriceVnd) })
            .ToDictionaryAsync(x => x.MovieId, x => x.Revenue, ct);

        // A movie can be missing from the later results: it has no combos sold, or a booking changed
        // between the queries.
        var sales = bookings
            .Select(b =>
            {
                var sold = seats.GetValueOrDefault(b.MovieId);

                return new
                {
                    b.MovieId,
                    Bookings = b.Count,
                    Tickets = sold?.Tickets ?? 0,
                    TicketRevenue = sold?.Revenue ?? 0,
                    ComboRevenue = combos.GetValueOrDefault(b.MovieId),
                };
            })
            .OrderByDescending(x => x.Tickets)
            .ThenByDescending(x => x.TicketRevenue)
            .ThenBy(x => x.MovieId)
            .ToList();

        var totals = new MovieSalesTotalsDto(
            sales.Sum(x => x.Tickets),
            sales.Sum(x => x.Bookings),
            sales.Sum(x => x.TicketRevenue),
            sales.Sum(x => x.ComboRevenue));

        var top = sales.Take(MaxMovies).ToList();
        var ids = top.Select(x => x.MovieId).ToList();

        // A movie with a booking cannot be deleted, so every id is found.
        var movies = await db.Movies.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Title, m.IsActive })
            .ToDictionaryAsync(m => m.Id, ct);

        return new MovieSalesReportDto(
            start,
            end,
            totals,
            [
                .. top.Select(x => new MovieSalesDto(
                    x.MovieId,
                    movies[x.MovieId].Title,
                    movies[x.MovieId].IsActive,
                    x.Tickets,
                    x.Bookings,
                    x.TicketRevenue,
                    x.ComboRevenue)),
            ]);
    }

    private (DateTime From, DateTime To) Range(DateTimeOffset? from, DateTimeOffset? to)
    {
        var end = (to ?? timeProvider.GetUtcNow()).UtcDateTime;

        // An end in the first days of year 1 has no date 30 days before it.
        var start = from?.UtcDateTime
            ?? (end - DateTime.MinValue < TimeSpan.FromDays(DefaultRangeDays)
                ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)
                : end.AddDays(-DefaultRangeDays));

        if (start >= end)
        {
            throw Invalid("from", "From must be earlier than to.");
        }

        if (end - start > TimeSpan.FromDays(MaxRangeDays))
        {
            throw Invalid("to", $"The range cannot be longer than {MaxRangeDays} days.");
        }

        return (start, end);
    }

    private static AppException Invalid(string field, string message) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.")
        {
            FieldErrors = new Dictionary<string, string[]> { [field] = [message] },
        };
}
