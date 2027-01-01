namespace CinemaBooking.Application.Movies;

public sealed record MovieDto(
    int Id,
    string Title,
    string? Description,
    string Genre,
    int DurationMinutes,
    string AgeRating);
