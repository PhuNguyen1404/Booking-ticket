using CinemaBooking.Application.Common;

namespace CinemaBooking.Application.Admin;

public interface IAdminShowtimeService
{
    Task<IReadOnlyList<AuditoriumDto>> ListAuditoriumsAsync(CancellationToken ct);

    Task<PagedResult<AdminShowtimeListItemDto>> ListAsync(
        int? movieId, int? page, int? pageSize, CancellationToken ct);

    Task<AdminShowtimeDto> CreateAsync(CreateShowtimeRequest request, CancellationToken ct);

    Task<AdminShowtimeDto> UpdateAsync(int id, CreateShowtimeRequest request, CancellationToken ct);

    Task SetVisibilityAsync(int id, bool isActive, CancellationToken ct);

    Task DeleteAsync(int id, CancellationToken ct);
}
