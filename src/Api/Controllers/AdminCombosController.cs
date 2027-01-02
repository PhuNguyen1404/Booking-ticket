using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Admin;
using CinemaBooking.Application.Common;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/admin/combos")]
[Authorize(Policy = AuthPolicies.Admin)]
public sealed class AdminCombosController(IAdminComboService combos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminComboDto>>> List(
        int? page,
        int? pageSize,
        CancellationToken ct) =>
        await combos.ListAsync(page, pageSize, ct);

    [HttpPost]
    public async Task<ActionResult<AdminComboDto>> Create(SaveComboRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await combos.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminComboDto>> Update(
        int id,
        SaveComboRequest request,
        CancellationToken ct) =>
        await combos.UpdateAsync(id, request, ct);

    [HttpPut("{id:int}/visibility")]
    public async Task<IActionResult> SetVisibility(int id, VisibilityRequest request, CancellationToken ct)
    {
        await combos.SetVisibilityAsync(id, request.IsActive!.Value, ct);

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await combos.DeleteAsync(id, ct);

        return NoContent();
    }
}
