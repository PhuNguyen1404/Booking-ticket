namespace CinemaBooking.Domain.Entities;

public sealed class BookingSeat
{
    public Guid BookingId { get; set; }

    public int SeatId { get; set; }

    public int ShowtimeId { get; set; }

    public long PriceVnd { get; set; }

    public Booking Booking { get; set; } = null!;

    public Seat Seat { get; set; } = null!;
}
