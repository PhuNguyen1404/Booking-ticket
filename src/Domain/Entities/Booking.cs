using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Entities;

public sealed class Booking
{
    public Guid Id { get; set; }

    public int UserId { get; set; }

    public int ShowtimeId { get; set; }

    public BookingStatus Status { get; set; }

    public long TotalVnd { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public User User { get; set; } = null!;

    public Showtime Showtime { get; set; } = null!;

    public ICollection<BookingSeat> Seats { get; set; } = [];

    public ICollection<Payment> Payments { get; set; } = [];

    public ICollection<BookingCombo> Combos { get; set; } = [];

    /// <summary>A pending booking past its deadline counts as expired, even before it is updated in the database.</summary>
    public BookingStatus EffectiveStatus(DateTime utcNow) =>
        Status == BookingStatus.Pending && ExpiresAt < utcNow ? BookingStatus.Expired : Status;
}
