using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Entities;

public sealed class ShowtimeSeat
{
    public int ShowtimeId { get; set; }

    public int SeatId { get; set; }

    public long PriceVnd { get; set; }

    public SeatStatus Status { get; set; }

    public Guid? BookingId { get; set; }

    public DateTime? HeldUntil { get; set; }

    public Showtime Showtime { get; set; } = null!;

    public Seat Seat { get; set; } = null!;

    public Booking? Booking { get; set; }

    /// <summary>A hold that has run out counts as available, even before it is released in the database.</summary>
    public SeatStatus EffectiveStatus(DateTime utcNow) =>
        Status == SeatStatus.Held && HeldUntil < utcNow ? SeatStatus.Available : Status;
}
