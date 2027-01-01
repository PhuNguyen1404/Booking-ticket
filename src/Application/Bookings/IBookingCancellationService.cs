namespace CinemaBooking.Application.Bookings;

public interface IBookingCancellationService
{
    /// <summary>
    /// Cancels the user's held or paid booking and frees its seats; a paid booking is also refunded.
    /// Cancelling a cancelled booking returns it unchanged.
    /// </summary>
    Task<BookingDto> CancelAsync(int userId, Guid id, CancellationToken ct);
}
