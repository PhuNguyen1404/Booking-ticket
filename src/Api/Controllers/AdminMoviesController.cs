using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Admin;
using CinemaBooking.Application.Common;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/admin/movies")]
[Authorize(Policy = AuthPolicies.Admin)]
public sealed class AdminMoviesController(IAdminMovieService movies) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminMovieListItemDto>>> List(
        int? page,
        int? pageSize,
        CancellationToken ct) =>
        await movies.ListAsync(page, pageSize, ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AdminMovieDetailDto>> Get(int id, CancellationToken ct) =>
        await movies.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<AdminMovieDetailDto>> Create(SaveMovieRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await movies.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminMovieDetailDto>> Update(
        int id,
        SaveMovieRequest request,
        CancellationToken ct) =>
        await movies.UpdateAsync(id, request, ct);

    [HttpPut("{id:int}/visibility")]
    public async Task<IActionResult> SetVisibility(int id, VisibilityRequest request, CancellationToken ct)
    {
        await movies.SetVisibilityAsync(id, request.IsActive!.Value, ct);

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await movies.DeleteAsync(id, ct);

        return NoContent();
    }
}
