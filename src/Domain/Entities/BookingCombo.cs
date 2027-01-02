namespace CinemaBooking.Domain.Entities;

public sealed class BookingCombo
{
    public Guid BookingId { get; set; }

    public int ComboId { get; set; }

    public int Quantity { get; set; }

    /// <summary>The combo price at the moment it was charged.</summary>
    public long UnitPriceVnd { get; set; }

    public Booking Booking { get; set; } = null!;

    public Combo Combo { get; set; } = null!;
}
