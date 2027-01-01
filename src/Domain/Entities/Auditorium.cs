namespace CinemaBooking.Domain.Entities;

public sealed class Auditorium
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<Seat> Seats { get; set; } = [];
}
