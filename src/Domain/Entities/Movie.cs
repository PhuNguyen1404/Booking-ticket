namespace CinemaBooking.Domain.Entities;

public sealed class Movie
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public string? Description { get; set; }

    public required string Genre { get; set; }

    public int DurationMinutes { get; set; }

    public required string AgeRating { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<Showtime> Showtimes { get; set; } = [];
}
