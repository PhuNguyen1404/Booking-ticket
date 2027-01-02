using CinemaBooking.Application.Combos;

using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/combos")]
public sealed class CombosController(IComboQueries combos) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await combos.ListAsync(ct));
}
