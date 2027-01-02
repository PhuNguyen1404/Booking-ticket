using System.ComponentModel.DataAnnotations;

using CinemaBooking.Application.Movies;

namespace CinemaBooking.Application.Admin;

// The attributes stay on the constructor parameters: MVC rejects validation metadata on record properties.
// IsActive is deliberately absent: only the visibility endpoint changes it.
public sealed record SaveMovieRequest(
    [Required][StringLength(200)] string? Title,
    [StringLength(200)] string? OriginalTitle,
    [Range(1888, 2100)] int? ReleaseYear,
    [StringLength(200)] string? Director,
    [Range(0d, 10d)] decimal? ImdbRating,
    [Required][StringLength(50)] string? Genre,
    [Required][Range(1, 600)] int? DurationMinutes,
    [Required][StringLength(10)] string? AgeRating,
    SaveMovieDescription? Description,
    [MaxLength(30)] IReadOnlyList<SaveCastMember>? Cast);

public sealed record SaveMovieDescription(
    [StringLength(200)] string? Tagline,
    [StringLength(2000)] string? Synopsis,
    [MaxLength(10)] IReadOnlyList<string>? Themes,
    [MaxLength(10)] IReadOnlyList<string>? Highlights);

public sealed record SaveCastMember(
    [Required][StringLength(100)] string? ActorName,
    [Required][StringLength(150)] string? CharacterName,
    [StringLength(500)] string? CharacterDescription);

public sealed record AdminMovieListItemDto(
    int Id,
    string Title,
    string Genre,
    int DurationMinutes,
    string AgeRating,
    int? ReleaseYear,
    bool IsActive,
    int ShowtimeCount,
    int BookingCount);

public sealed record AdminMovieDetailDto(
    int Id,
    string Title,
    string? OriginalTitle,
    int? ReleaseYear,
    string? Director,
    decimal? ImdbRating,
    string Genre,
    int DurationMinutes,
    string AgeRating,
    bool IsActive,
    MovieDescriptionDto? Description,
    IReadOnlyList<AdminCastMemberDto> Cast,
    int ShowtimeCount,
    int BookingCount);

public sealed record AdminCastMemberDto(string ActorName, string CharacterName, string CharacterDescription);
