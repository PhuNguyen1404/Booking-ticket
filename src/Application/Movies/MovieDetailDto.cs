namespace CinemaBooking.Application.Movies;

public sealed record MovieDetailDto(
    int Id,
    string Title,
    string? OriginalTitle,
    int? ReleaseYear,
    MovieDescriptionDto? Description,
    string Genre,
    int DurationMinutes,
    string AgeRating,
    string? Director,
    decimal? ImdbRating,
    IReadOnlyList<CastMemberDto> Cast);

public sealed record CastMemberDto(
    string ActorName,
    string CharacterName,
    string CharacterDescription);
