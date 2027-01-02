using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Admin;
using CinemaBooking.Application.Common;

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

    [HttpGet("showtimes")]
    public async Task<ActionResult<PagedResult<AdminShowtimeListItemDto>>> ListShowtimes(
        [FromQuery] int? movieId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct) =>
        await showtimes.ListAsync(movieId, page, pageSize, ct);

    [HttpPut("showtimes/{id:int}")]
    public async Task<ActionResult<AdminShowtimeDto>> UpdateShowtime(
        int id,
        CreateShowtimeRequest request,
        CancellationToken ct) =>
        await showtimes.UpdateAsync(id, request, ct);

    [HttpPut("showtimes/{id:int}/visibility")]
    public async Task<IActionResult> SetShowtimeVisibility(
        int id,
        VisibilityRequest request,
        CancellationToken ct)
    {
        await showtimes.SetVisibilityAsync(id, request.IsActive!.Value, ct);

        return NoContent();
    }

    [HttpDelete("showtimes/{id:int}")]
    public async Task<IActionResult> DeleteShowtime(int id, CancellationToken ct)
    {
        await showtimes.DeleteAsync(id, ct);

        return NoContent();
    }

    [HttpPost("showtimes")]
    public async Task<ActionResult<AdminShowtimeDto>> CreateShowtime(
        CreateShowtimeRequest request,
        CancellationToken ct) =>
        // No Location header: there is no endpoint that reads a single showtime.
        StatusCode(StatusCodes.Status201Created, await showtimes.CreateAsync(request, ct));
}
