using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Bookings;

public interface IBookingPaymentService
{
    Task<BookingDto> PayAsync(
        int userId,
        Guid bookingId,
        PaymentOutcome outcome,
        IReadOnlyList<ComboLineRequest> combos,
        CancellationToken ct);
}
