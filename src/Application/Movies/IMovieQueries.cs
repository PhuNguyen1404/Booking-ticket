using CinemaBooking.Application.Common;
using CinemaBooking.Application.Showtimes;

namespace CinemaBooking.Application.Movies;

public interface IMovieQueries
{
    Task<PagedResult<MovieDto>> ListAsync(int? page, int? pageSize, CancellationToken ct);

    /// <summary>The movie with its cast in billing order.</summary>
    Task<MovieDetailDto> GetAsync(int movieId, CancellationToken ct);

    /// <summary>Showtimes that start within the next 14 days, ordered by start time.</summary>
    Task<IReadOnlyList<ShowtimeDto>> ListShowtimesAsync(int movieId, CancellationToken ct);
}
