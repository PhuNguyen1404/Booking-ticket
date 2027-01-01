namespace CinemaBooking.Domain.Entities;

public sealed class Showtime
{
    public int Id { get; set; }

    public int MovieId { get; set; }

    public int AuditoriumId { get; set; }

    public DateTime StartsAt { get; set; }

    public DateTime EndsAt { get; set; }

    public long BasePriceVnd { get; set; }

    public DateTime CreatedAt { get; set; }

    public Movie Movie { get; set; } = null!;

    public Auditorium Auditorium { get; set; } = null!;

    public ICollection<ShowtimeSeat> Seats { get; set; } = [];
}
