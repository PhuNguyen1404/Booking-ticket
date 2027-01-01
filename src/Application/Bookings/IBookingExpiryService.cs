namespace CinemaBooking.Application.Bookings;

public interface IBookingExpiryService
{
    /// <summary>Expires overdue pending bookings and frees overdue holds; returns the number of bookings expired.</summary>
    Task<int> ExpireOverdueAsync(CancellationToken ct);
}
