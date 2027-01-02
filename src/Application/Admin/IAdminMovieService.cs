using CinemaBooking.Application.Common;

namespace CinemaBooking.Application.Admin;

public interface IAdminMovieService
{
    Task<PagedResult<AdminMovieListItemDto>> ListAsync(int? page, int? pageSize, CancellationToken ct);

    Task<AdminMovieDetailDto> GetAsync(int movieId, CancellationToken ct);

    Task<AdminMovieDetailDto> CreateAsync(SaveMovieRequest request, CancellationToken ct);

    Task<AdminMovieDetailDto> UpdateAsync(int movieId, SaveMovieRequest request, CancellationToken ct);

    Task SetVisibilityAsync(int movieId, bool isActive, CancellationToken ct);

    Task DeleteAsync(int movieId, CancellationToken ct);
}
