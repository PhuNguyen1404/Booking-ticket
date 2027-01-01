using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Entities;

public sealed class Payment
{
    public Guid Id { get; set; }

    public Guid BookingId { get; set; }

    public long AmountVnd { get; set; }

    public PaymentStatus Status { get; set; }

    public string? ProviderReference { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Booking Booking { get; set; } = null!;
}
