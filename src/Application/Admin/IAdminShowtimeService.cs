namespace CinemaBooking.Application.Admin;

public interface IAdminShowtimeService
{
    Task<IReadOnlyList<AuditoriumDto>> ListAuditoriumsAsync(CancellationToken ct);

    Task<AdminShowtimeDto> CreateAsync(CreateShowtimeRequest request, CancellationToken ct);
}
