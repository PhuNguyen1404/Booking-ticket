using CinemaBooking.Application.Common;

namespace CinemaBooking.Application.Admin;

public interface IAdminComboService
{
    /// <summary>Every combo, hidden ones included, ordered by name.</summary>
    Task<PagedResult<AdminComboDto>> ListAsync(int? page, int? pageSize, CancellationToken ct);

    Task<AdminComboDto> CreateAsync(SaveComboRequest request, CancellationToken ct);

    Task<AdminComboDto> UpdateAsync(int comboId, SaveComboRequest request, CancellationToken ct);

    Task SetVisibilityAsync(int comboId, bool isActive, CancellationToken ct);

    /// <summary>Only a combo that no booking has taken can be deleted.</summary>
    Task DeleteAsync(int comboId, CancellationToken ct);
}
