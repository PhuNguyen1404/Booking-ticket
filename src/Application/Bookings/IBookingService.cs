using CinemaBooking.Application.Common;

namespace CinemaBooking.Application.Bookings;

public interface IBookingService
{
    /// <summary>Holds all the requested seats for the user, or none of them.</summary>
    Task<BookingDto> HoldAsync(int userId, HoldSeatsRequest request, CancellationToken ct);

    Task<BookingDto> GetAsync(int userId, Guid bookingId, CancellationToken ct);

    /// <summary>The user's bookings, newest first.</summary>
    Task<PagedResult<BookingSummaryDto>> ListMineAsync(int userId, int? page, int? pageSize, CancellationToken ct);
}
