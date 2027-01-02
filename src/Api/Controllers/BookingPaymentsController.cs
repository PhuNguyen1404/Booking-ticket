using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Bookings;
using CinemaBooking.Domain.Enums;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public sealed class BookingPaymentsController(IBookingPaymentService payments) : ControllerBase
{
    [HttpPost("{id:guid}/pay")]
    public async Task<ActionResult<BookingDto>> Pay(Guid id, PayBookingRequest request, CancellationToken ct) =>
        await payments.PayAsync(
            User.GetUserId(), id, request.SimulateOutcome ?? PaymentOutcome.Success, request.Combos ?? [], ct);
}
