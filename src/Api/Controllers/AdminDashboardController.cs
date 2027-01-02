using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Admin;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/admin/dashboard")]
[Authorize(Policy = AuthPolicies.Admin)]
public sealed class AdminDashboardController(IAdminDashboardService dashboard) : ControllerBase
{
    [HttpGet("movie-sales")]
    public async Task<ActionResult<MovieSalesReportDto>> MovieSales(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct) =>
        await dashboard.GetMovieSalesAsync(from, to, ct);
}
