using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Admin;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthPolicies.Admin)]
public sealed class AdminController(IAdminShowtimeService showtimes) : ControllerBase
{
    [HttpGet("auditoriums")]
    public async Task<IActionResult> ListAuditoriums(CancellationToken ct) =>
        Ok(await showtimes.ListAuditoriumsAsync(ct));

    [HttpPost("showtimes")]
    public async Task<ActionResult<AdminShowtimeDto>> CreateShowtime(
        CreateShowtimeRequest request,
        CancellationToken ct) =>
        // No Location header: there is no endpoint that reads a single showtime.
        StatusCode(StatusCodes.Status201Created, await showtimes.CreateAsync(request, ct));
}
