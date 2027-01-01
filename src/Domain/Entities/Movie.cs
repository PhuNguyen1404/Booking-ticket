namespace CinemaBooking.Domain.Entities;

public sealed class Movie
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public string? OriginalTitle { get; set; }

    public int? ReleaseYear { get; set; }

    public string? Director { get; set; }

    public decimal? ImdbRating { get; set; }

    public MovieDescription? Description { get; set; }

    public required string Genre { get; set; }

    public int DurationMinutes { get; set; }

    public required string AgeRating { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<Showtime> Showtimes { get; set; } = [];

    public ICollection<MovieCastMember> Cast { get; set; } = [];
}
