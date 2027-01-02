using System.Data;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Domain.Rules;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Admin;

public sealed class AdminShowtimeService(
    IAppDbContext db,
    TimeProvider timeProvider,
    IDbErrorClassifier errorClassifier)
    : IAdminShowtimeService, IApplicationService
{
    public async Task<IReadOnlyList<AuditoriumDto>> ListAuditoriumsAsync(CancellationToken ct) =>
        await db.Auditoriums.AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new AuditoriumDto(a.Id, a.Name, a.Seats.Count))
            .ToListAsync(ct);

    public async Task<PagedResult<AdminShowtimeListItemDto>> ListAsync(
        int? movieId, int? page, int? pageSize, CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = Paging.Normalize(page, pageSize);

        var showtimes = db.Showtimes.AsNoTracking();
        if (movieId is not null)
        {
            showtimes = showtimes.Where(s => s.MovieId == movieId);
        }

        var totalCount = await showtimes.CountAsync(ct);

        // A page beyond the int range of Skip holds no rows, so it is answered without querying.
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<AdminShowtimeListItemDto>([], normalizedPage, normalizedPageSize, totalCount);
        }

        var items = await showtimes
            .OrderByDescending(s => s.StartsAt)
            .ThenByDescending(s => s.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .Select(s => new AdminShowtimeListItemDto(
                s.Id,
                s.MovieId,
                s.Movie.Title,
                s.AuditoriumId,
                s.Auditorium.Name,
                s.StartsAt,
                s.EndsAt,
                s.BasePriceVnd,
                s.IsActive,
                s.Movie.IsActive,
                db.Bookings.Count(b => b.ShowtimeId == s.Id),
                db.BookingSeats.Count(bs =>
                    bs.Booking.ShowtimeId == s.Id && bs.Booking.Status == BookingStatus.Paid)))
            .ToListAsync(ct);

        return new PagedResult<AdminShowtimeListItemDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<AdminShowtimeDto> CreateAsync(CreateShowtimeRequest request, CancellationToken ct)
    {
        var plan = await PlanAsync(request, ct);

        // The movie is read again in the transaction, so a foreign key failing here means that the
        // auditorium or its seats went away after the plan.
        var (failure, created) = await GuardForeignKeysAsync(
            () => db.Database.CreateExecutionStrategy().ExecuteAsync(
                async token =>
                {
                    db.ChangeTracker.Clear();

                    // Serializable, so that two admins cannot both pass the overlap check, and so that the
                    // movie's duration cannot change before the commit.
                    await using var transaction =
                        await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                    // Returning without a commit rolls the transaction back.
                    var (endsAtFailure, endsAt) = await EndsAtAsync(request.MovieId, plan.StartsAt, token);
                    if (endsAtFailure != ChangeFailure.None)
                    {
                        return (endsAtFailure, (Showtime?)null);
                    }

                    var overlaps = await db.Showtimes.AnyAsync(
                        s => s.AuditoriumId == request.AuditoriumId
                            && s.StartsAt < endsAt
                            && s.EndsAt > plan.StartsAt,
                        token);
                    if (overlaps)
                    {
                        return (ChangeFailure.Overlap, null);
                    }

                    var showtime = new Showtime
                    {
                        MovieId = request.MovieId,
                        AuditoriumId = request.AuditoriumId,
                        StartsAt = plan.StartsAt,
                        EndsAt = endsAt,
                        BasePriceVnd = request.BasePriceVnd,
                        CreatedAt = plan.Now,
                    };
                    db.Showtimes.Add(showtime);

                    // The new rows point at these seats; untracked ones would be inserted a second time.
                    db.Seats.AttachRange(plan.Seats);
                    db.ShowtimeSeats.AddRange(ShowtimeRules.CreateSeats(showtime, plan.Seats));

                    await db.SaveChangesAsync(token);
                    await transaction.CommitAsync(token);

                    return (ChangeFailure.None, showtime);
                },
                ct),
            Gone);

        ThrowIfFailed(failure);

        return ToDto(created!, plan.Seats.Count);
    }

    public async Task<AdminShowtimeDto> UpdateAsync(int id, CreateShowtimeRequest request, CancellationToken ct)
    {
        // An unknown id is reported as such, whatever else is wrong with the request.
        if (!await db.Showtimes.AsNoTracking().AnyAsync(s => s.Id == id, ct))
        {
            throw ShowtimeNotFound();
        }

        var plan = await PlanAsync(request, ct);

        var (failure, updated) = await GuardForeignKeysAsync(
            () => db.Database.CreateExecutionStrategy().ExecuteAsync(
                async token =>
                {
                    db.ChangeTracker.Clear();

                    // Serializable, so that no booking, overlapping showtime or change to the movie's
                    // duration can appear after the checks.
                    await using var transaction =
                        await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                    // Returning without a commit rolls the transaction back.
                    var showtime = await db.Showtimes.FirstOrDefaultAsync(s => s.Id == id, token);
                    if (showtime is null)
                    {
                        return (ChangeFailure.NotFound, (Showtime?)null);
                    }

                    if (await db.Bookings.AnyAsync(b => b.ShowtimeId == id, token))
                    {
                        return (ChangeFailure.InUse, null);
                    }

                    var (endsAtFailure, endsAt) = await EndsAtAsync(request.MovieId, plan.StartsAt, token);
                    if (endsAtFailure != ChangeFailure.None)
                    {
                        return (endsAtFailure, null);
                    }

                    var overlaps = await db.Showtimes.AnyAsync(
                        s => s.Id != id
                            && s.AuditoriumId == request.AuditoriumId
                            && s.StartsAt < endsAt
                            && s.EndsAt > plan.StartsAt,
                        token);
                    if (overlaps)
                    {
                        return (ChangeFailure.Overlap, null);
                    }

                    await db.ShowtimeSeats.Where(s => s.ShowtimeId == id).ExecuteDeleteAsync(token);

                    showtime.MovieId = request.MovieId;
                    showtime.AuditoriumId = request.AuditoriumId;
                    showtime.StartsAt = plan.StartsAt;
                    showtime.EndsAt = endsAt;
                    showtime.BasePriceVnd = request.BasePriceVnd;

                    // The new rows point at these seats; untracked ones would be inserted a second time.
                    db.Seats.AttachRange(plan.Seats);
                    db.ShowtimeSeats.AddRange(ShowtimeRules.CreateSeats(showtime, plan.Seats));

                    await db.SaveChangesAsync(token);
                    await transaction.CommitAsync(token);

                    return (ChangeFailure.None, showtime);
                },
                ct),
            InUse);

        ThrowIfFailed(failure);

        return ToDto(updated!, plan.Seats.Count);
    }

    public async Task SetVisibilityAsync(int id, bool isActive, CancellationToken ct)
    {
        var rows = await db.Showtimes
            .Where(s => s.Id == id)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.IsActive, isActive), ct);
        if (rows == 0)
        {
            throw ShowtimeNotFound();
        }
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var failure = await GuardForeignKeysAsync(
            () => db.Database.CreateExecutionStrategy().ExecuteAsync(
                async token =>
                {
                    db.ChangeTracker.Clear();

                    // Serializable, so that no booking can appear after the check.
                    await using var transaction =
                        await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                    // Returning without a commit rolls the transaction back.
                    if (!await db.Showtimes.AnyAsync(s => s.Id == id, token))
                    {
                        return ChangeFailure.NotFound;
                    }

                    if (await db.Bookings.AnyAsync(b => b.ShowtimeId == id, token))
                    {
                        return ChangeFailure.InUse;
                    }

                    await db.ShowtimeSeats.Where(s => s.ShowtimeId == id).ExecuteDeleteAsync(token);
                    await db.Showtimes.Where(s => s.Id == id).ExecuteDeleteAsync(token);
                    await transaction.CommitAsync(token);

                    return ChangeFailure.None;
                },
                ct),
            InUse);

        ThrowIfFailed(failure);
    }

    /// <summary>
    /// The checks and lookups that a new and a changed showtime share, done before the transaction so that
    /// a bad request is answered early. The end time is worked out again inside the transaction.
    /// </summary>
    private async Task<ShowtimePlan> PlanAsync(CreateShowtimeRequest request, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var startsAt = request.StartsAt.UtcDateTime;
        if (startsAt <= now)
        {
            throw InvalidStartsAt("Start time must be in the future.");
        }

        var duration = await DurationAsync(request.MovieId, ct) ?? throw MovieNotFound();

        // An auditorium without seats has nothing to sell, so it counts as missing.
        var seats = await db.Seats.AsNoTracking()
            .Where(s => s.AuditoriumId == request.AuditoriumId)
            .ToListAsync(ct);
        if (seats.Count == 0)
        {
            throw new AppException(ErrorCodes.NotFound, "Auditorium not found.");
        }

        if (EndsAt(startsAt, duration) is null)
        {
            throw StartsAtTooLate();
        }

        return new ShowtimePlan(now, startsAt, seats);
    }

    /// <summary>The end time from the movie's duration as it is now, for use inside the write transaction.</summary>
    private async Task<(ChangeFailure Failure, DateTime EndsAt)> EndsAtAsync(
        int movieId, DateTime startsAt, CancellationToken ct)
    {
        if (await DurationAsync(movieId, ct) is not { } duration)
        {
            return (ChangeFailure.MovieNotFound, default);
        }

        return EndsAt(startsAt, duration) is { } endsAt
            ? (ChangeFailure.None, endsAt)
            : (ChangeFailure.StartsAtTooLate, default);
    }

    private Task<int?> DurationAsync(int movieId, CancellationToken ct) =>
        db.Movies.AsNoTracking()
            .Where(m => m.Id == movieId)
            .Select(m => (int?)m.DurationMinutes)
            .FirstOrDefaultAsync(ct);

    // The end time of a start this late does not fit in a DateTime.
    private static DateTime? EndsAt(DateTime startsAt, int duration) =>
        startsAt > DateTime.MaxValue.AddMinutes(-(duration + ShowtimeRules.CleaningMinutes))
            ? null
            : ShowtimeRules.EndsAt(startsAt, duration);

    // A row that slips in or goes away between the check and the write is stopped by the restricting
    // foreign keys; what that means depends on the change.
    private async Task<T> GuardForeignKeysAsync<T>(Func<Task<T>> change, Func<AppException> violation)
    {
        try
        {
            return await change();
        }
        catch (Exception ex) when (errorClassifier.IsForeignKeyViolation(ex))
        {
            throw violation();
        }
    }

    private static void ThrowIfFailed(ChangeFailure failure)
    {
        switch (failure)
        {
            case ChangeFailure.NotFound:
                throw ShowtimeNotFound();
            case ChangeFailure.InUse:
                throw InUse();
            case ChangeFailure.Overlap:
                throw Overlap();
            case ChangeFailure.MovieNotFound:
                throw MovieNotFound();
            case ChangeFailure.StartsAtTooLate:
                throw StartsAtTooLate();
        }
    }

    private static AdminShowtimeDto ToDto(Showtime showtime, int seatCount) =>
        new(
            showtime.Id,
            showtime.MovieId,
            showtime.AuditoriumId,
            showtime.StartsAt,
            showtime.EndsAt,
            showtime.BasePriceVnd,
            seatCount);

    private static AppException ShowtimeNotFound() => new(ErrorCodes.NotFound, "Showtime not found.");

    private static AppException MovieNotFound() => new(ErrorCodes.NotFound, "Movie not found.");

    private static AppException Gone() =>
        new(ErrorCodes.NotFound, "The movie or the auditorium no longer exists.");

    private static AppException InUse() =>
        new(ErrorCodes.ResourceInUse, "This showtime has bookings and cannot be changed or deleted.");

    private static AppException Overlap() =>
        new(ErrorCodes.ShowtimeOverlap, "Another showtime in this auditorium overlaps this time.");

    private static AppException StartsAtTooLate() => InvalidStartsAt("Start time is too far in the future.");

    private static AppException InvalidStartsAt(string message) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.")
        {
            FieldErrors = new Dictionary<string, string[]> { ["startsAt"] = [message] },
        };

    private enum ChangeFailure
    {
        None,
        NotFound,
        InUse,
        Overlap,
        MovieNotFound,
        StartsAtTooLate,
    }

    private sealed record ShowtimePlan(DateTime Now, DateTime StartsAt, List<Seat> Seats);
}
