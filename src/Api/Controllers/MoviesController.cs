using CinemaBooking.Application.Common;
using CinemaBooking.Application.Movies;

using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/movies")]
public sealed class MoviesController(IMovieQueries movies) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MovieDto>>> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct) =>
        await movies.ListAsync(page, pageSize, ct);

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct) =>
        Ok(await movies.GetAsync(id, ct));

    [HttpGet("{id:int}/showtimes")]
    public async Task<IActionResult> ListShowtimes(int id, CancellationToken ct) =>
        Ok(await movies.ListShowtimesAsync(id, ct));
}
