using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Entities;

public sealed class Seat
{
    public int Id { get; set; }

    public int AuditoriumId { get; set; }

    public required string Row { get; set; }

    public int Number { get; set; }

    public SeatType Type { get; set; }
}
