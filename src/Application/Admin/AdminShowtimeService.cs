using System.Data;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Rules;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Admin;

public sealed class AdminShowtimeService(IAppDbContext db, TimeProvider timeProvider)
    : IAdminShowtimeService, IApplicationService
{
    public async Task<IReadOnlyList<AuditoriumDto>> ListAuditoriumsAsync(CancellationToken ct) =>
        await db.Auditoriums.AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new AuditoriumDto(a.Id, a.Name, a.Seats.Count))
            .ToListAsync(ct);

    public async Task<AdminShowtimeDto> CreateAsync(CreateShowtimeRequest request, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var startsAt = request.StartsAt.UtcDateTime;
        if (startsAt <= now)
        {
            throw InvalidStartsAt("Start time must be in the future.");
        }

        var duration = await db.Movies.AsNoTracking()
            .Where(m => m.Id == request.MovieId)
            .Select(m => (int?)m.DurationMinutes)
            .FirstOrDefaultAsync(ct)
            ?? throw new AppException(ErrorCodes.NotFound, "Movie not found.");

        // An auditorium without seats has nothing to sell, so it counts as missing.
        var seats = await db.Seats.AsNoTracking()
            .Where(s => s.AuditoriumId == request.AuditoriumId)
            .ToListAsync(ct);
        if (seats.Count == 0)
        {
            throw new AppException(ErrorCodes.NotFound, "Auditorium not found.");
        }

        // The end time of a start this late does not fit in a DateTime.
        if (startsAt > DateTime.MaxValue.AddMinutes(-(duration + ShowtimeRules.CleaningMinutes)))
        {
            throw InvalidStartsAt("Start time is too far in the future.");
        }

        var endsAt = ShowtimeRules.EndsAt(startsAt, duration);

        var created = await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                // Serializable, so that two admins cannot both pass the overlap check.
                await using var transaction =
                    await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                var overlaps = await db.Showtimes.AnyAsync(
                    s => s.AuditoriumId == request.AuditoriumId && s.StartsAt < endsAt && s.EndsAt > startsAt,
                    token);
                if (overlaps)
                {
                    await transaction.RollbackAsync(token);

                    // Thrown outside, so that the retry strategy never sees an expected failure.
                    return null;
                }

                var showtime = new Showtime
                {
                    MovieId = request.MovieId,
                    AuditoriumId = request.AuditoriumId,
                    StartsAt = startsAt,
                    EndsAt = endsAt,
                    BasePriceVnd = request.BasePriceVnd,
                    CreatedAt = now,
                };
                db.Showtimes.Add(showtime);

                // The new rows point at these seats; untracked ones would be inserted a second time.
                db.Seats.AttachRange(seats);
                db.ShowtimeSeats.AddRange(ShowtimeRules.CreateSeats(showtime, seats));

                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);

                return showtime;
            },
            ct)
            ?? throw new AppException(
                ErrorCodes.ShowtimeOverlap, "Another showtime in this auditorium overlaps this time.");

        return new AdminShowtimeDto(
            created.Id,
            created.MovieId,
            created.AuditoriumId,
            created.StartsAt,
            created.EndsAt,
            created.BasePriceVnd,
            seats.Count);
    }

    private static AppException InvalidStartsAt(string message) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.")
        {
            FieldErrors = new Dictionary<string, string[]> { ["startsAt"] = [message] },
        };
}
