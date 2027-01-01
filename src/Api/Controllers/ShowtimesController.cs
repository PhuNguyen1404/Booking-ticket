using CinemaBooking.Application.Showtimes;

using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/showtimes")]
public sealed class ShowtimesController(IShowtimeQueries showtimes) : ControllerBase
{
    [HttpGet("{id:int}/seats")]
    public async Task<ActionResult<SeatMapDto>> Seats(int id, CancellationToken ct) =>
        await showtimes.GetSeatMapAsync(id, ct);
}
