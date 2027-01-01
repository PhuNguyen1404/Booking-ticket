using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Bookings;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public sealed class BookingCancellationsController(IBookingCancellationService cancellations) : ControllerBase
{
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(Guid id, CancellationToken ct) =>
        await cancellations.CancelAsync(User.GetUserId(), id, ct);
}
