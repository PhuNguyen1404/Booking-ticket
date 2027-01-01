using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Bookings;
using CinemaBooking.Application.Common;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public sealed class BookingsController(IBookingService bookings) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<BookingDto>> Hold(HoldSeatsRequest request, CancellationToken ct)
    {
        var booking = await bookings.HoldAsync(User.GetUserId(), request, ct);

        return CreatedAtAction(nameof(Get), new { id = booking.Id }, booking);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BookingDto>> Get(Guid id, CancellationToken ct) =>
        await bookings.GetAsync(User.GetUserId(), id, ct);

    [HttpGet("mine")]
    public async Task<ActionResult<PagedResult<BookingSummaryDto>>> Mine(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct) =>
        await bookings.ListMineAsync(User.GetUserId(), page, pageSize, ct);
}
