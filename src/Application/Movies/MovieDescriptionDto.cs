using CinemaBooking.Domain.Entities;

namespace CinemaBooking.Application.Movies;

public sealed record MovieDescriptionDto(
    string Tagline,
    string Synopsis,
    IReadOnlyList<string> Themes,
    IReadOnlyList<string> Highlights)
{
    // The one mapping from the stored JSON to the API shape; the list and the detail queries both call it
    // in their final projection, so EF still reads everything in one query and maps in memory.
    public static MovieDescriptionDto? From(MovieDescription? description) =>
        description is null
            ? null
            : new MovieDescriptionDto(
                description.Tagline,
                description.Synopsis,
                [.. description.Themes],
                [.. description.Highlights]);
}
