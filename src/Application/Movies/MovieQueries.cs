using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Application.Showtimes;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Movies;

public sealed class MovieQueries(IAppDbContext db, TimeProvider timeProvider) : IMovieQueries, IApplicationService
{
    private const int ShowtimeWindowDays = 14;

    public async Task<PagedResult<MovieDto>> ListAsync(int? page, int? pageSize, CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = Paging.Normalize(page, pageSize);

        var movies = db.Movies.AsNoTracking();
        var totalCount = await movies.CountAsync(ct);

        // A page beyond the int range of Skip holds no rows, so it is answered without querying.
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<MovieDto>([], normalizedPage, normalizedPageSize, totalCount);
        }

        var items = await movies
            .OrderBy(m => m.Title)
            .ThenBy(m => m.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .Select(m => new MovieDto(m.Id, m.Title, m.Description, m.Genre, m.DurationMinutes, m.AgeRating))
            .ToListAsync(ct);

        return new PagedResult<MovieDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<IReadOnlyList<ShowtimeDto>> ListShowtimesAsync(int movieId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var windowEnd = now.AddDays(ShowtimeWindowDays);

        var movieExists = await db.Movies.AsNoTracking().AnyAsync(m => m.Id == movieId, ct);
        if (!movieExists)
        {
            throw new AppException(ErrorCodes.NotFound, "Movie not found.");
        }

        return await db.Showtimes.AsNoTracking()
            .Where(s => s.MovieId == movieId && s.StartsAt > now && s.StartsAt <= windowEnd)
            .OrderBy(s => s.StartsAt)
            .ThenBy(s => s.Id)
            .Select(s => new ShowtimeDto(
                s.Id, s.MovieId, s.AuditoriumId, s.Auditorium.Name, s.StartsAt, s.EndsAt, s.BasePriceVnd))
            .ToListAsync(ct);
    }
}
