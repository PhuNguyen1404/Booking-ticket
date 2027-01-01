namespace CinemaBooking.Domain.Entities;

public sealed class MovieDescription
{
    public string Tagline { get; set; } = "";

    public string Synopsis { get; set; } = "";

    public List<string> Themes { get; set; } = [];

    public List<string> Highlights { get; set; } = [];
}
