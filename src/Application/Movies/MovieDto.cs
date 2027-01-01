namespace CinemaBooking.Application.Movies;

public sealed record MovieDto(
    int Id,
    string Title,
    MovieDescriptionDto? Description,
    string Genre,
    int DurationMinutes,
    string AgeRating,
    string? OriginalTitle,
    int? ReleaseYear,
    decimal? ImdbRating);
