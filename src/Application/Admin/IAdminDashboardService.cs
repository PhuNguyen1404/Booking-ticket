namespace CinemaBooking.Application.Admin;

public interface IAdminDashboardService
{
    /// <summary>Sales per movie, best seller first. The range defaults to the 30 days up to now.</summary>
    Task<MovieSalesReportDto> GetMovieSalesAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
}
