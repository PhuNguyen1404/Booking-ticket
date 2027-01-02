using System.Data;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Application.Movies;
using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Admin;

public sealed class AdminMovieService(IAppDbContext db, TimeProvider timeProvider, IDbErrorClassifier dbErrors)
    : IAdminMovieService, IApplicationService
{
    private const int MaxListItemLength = 200;

    public async Task<PagedResult<AdminMovieListItemDto>> ListAsync(int? page, int? pageSize, CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = Paging.Normalize(page, pageSize);

        var movies = db.Movies.AsNoTracking();
        var totalCount = await movies.CountAsync(ct);

        // A page beyond the int range of Skip holds no rows, so it is answered without querying.
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<AdminMovieListItemDto>([], normalizedPage, normalizedPageSize, totalCount);
        }

        var items = await movies
            .OrderBy(m => m.Title)
            .ThenBy(m => m.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .Select(m => new AdminMovieListItemDto(
                m.Id,
                m.Title,
                m.Genre,
                m.DurationMinutes,
                m.AgeRating,
                m.ReleaseYear,
                m.IsActive,
                m.Showtimes.Count,
                db.Bookings.Count(b => b.Showtime.MovieId == m.Id)))
            .ToListAsync(ct);

        return new PagedResult<AdminMovieListItemDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<AdminMovieDetailDto> GetAsync(int movieId, CancellationToken ct)
    {
        var movie = await db.Movies.AsNoTracking()
            .Where(m => m.Id == movieId)
            .Select(m => new AdminMovieDetailDto(
                m.Id,
                m.Title,
                m.OriginalTitle,
                m.ReleaseYear,
                m.Director,
                m.ImdbRating,
                m.Genre,
                m.DurationMinutes,
                m.AgeRating,
                m.IsActive,
                MovieDescriptionDto.From(m.Description),
                m.Cast
                    .OrderBy(c => c.BillingOrder)
                    .Select(c => new AdminCastMemberDto(c.ActorName, c.CharacterName, c.CharacterDescription))
                    .ToList(),
                m.Showtimes.Count,
                db.Bookings.Count(b => b.Showtime.MovieId == m.Id)))
            .FirstOrDefaultAsync(ct);

        return movie ?? throw MovieNotFound();
    }

    public async Task<AdminMovieDetailDto> CreateAsync(SaveMovieRequest request, CancellationToken ct)
    {
        var input = Normalize(request);
        var movie = new Movie
        {
            Title = input.Title,
            Genre = input.Genre,
            AgeRating = input.AgeRating,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
            IsActive = true,
        };
        Apply(movie, input);
        foreach (var member in NewCast(input))
        {
            movie.Cast.Add(member);
        }

        db.Movies.Add(movie);
        await db.SaveChangesAsync(ct);

        return await GetAsync(movie.Id, ct);
    }

    public async Task<AdminMovieDetailDto> UpdateAsync(
        int movieId, SaveMovieRequest request, CancellationToken ct)
    {
        var input = Normalize(request);

        var failure = await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();

                // Serializable, so that no showtime can appear between the duration check and the save.
                await using var transaction =
                    await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                // Failures are returned and thrown outside, so that the retry strategy never sees them.
                var movie = await db.Movies.FirstOrDefaultAsync(m => m.Id == movieId, token);
                if (movie is null)
                {
                    return MovieNotFound();
                }

                if (movie.DurationMinutes != input.DurationMinutes
                    && await db.Showtimes.AnyAsync(s => s.MovieId == movieId, token))
                {
                    return new AppException(
                        ErrorCodes.ResourceInUse, "The duration cannot change while the movie has showtimes.");
                }

                // The old rows go first, so that the new ones never collide on (MovieId, BillingOrder).
                await db.MovieCastMembers.Where(c => c.MovieId == movieId).ExecuteDeleteAsync(token);

                Apply(movie, input);
                foreach (var member in NewCast(input))
                {
                    member.MovieId = movieId;
                    db.MovieCastMembers.Add(member);
                }

                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);

                return null;
            },
            ct);

        return failure is null ? await GetAsync(movieId, ct) : throw failure;
    }

    public async Task SetVisibilityAsync(int movieId, bool isActive, CancellationToken ct)
    {
        var updated = await db.Movies
            .Where(m => m.Id == movieId)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.IsActive, isActive), ct);
        if (updated == 0)
        {
            throw MovieNotFound();
        }
    }

    public async Task DeleteAsync(int movieId, CancellationToken ct)
    {
        AppException? failure;
        try
        {
            failure = await db.Database.CreateExecutionStrategy().ExecuteAsync(
                async token =>
                {
                    db.ChangeTracker.Clear();

                    // Serializable, so that no booking can appear between the check and the deletes.
                    await using var transaction =
                        await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

                    if (!await db.Movies.AnyAsync(m => m.Id == movieId, token))
                    {
                        return MovieNotFound();
                    }

                    if (await db.Bookings.AnyAsync(b => b.Showtime.MovieId == movieId, token))
                    {
                        return MovieInUse();
                    }

                    // Children before parents: every foreign key is Restrict.
                    await db.ShowtimeSeats.Where(s => s.Showtime.MovieId == movieId).ExecuteDeleteAsync(token);
                    await db.Showtimes.Where(s => s.MovieId == movieId).ExecuteDeleteAsync(token);
                    await db.MovieCastMembers.Where(c => c.MovieId == movieId).ExecuteDeleteAsync(token);
                    await db.Movies.Where(m => m.Id == movieId).ExecuteDeleteAsync(token);

                    await transaction.CommitAsync(token);

                    return null;
                },
                ct);
        }
        catch (Exception ex) when (dbErrors.IsForeignKeyViolation(ex))
        {
            // ExecuteDelete throws the provider's exception, not a DbUpdateException.
            throw MovieInUse();
        }

        if (failure is not null)
        {
            throw failure;
        }
    }

    private static MovieInput Normalize(SaveMovieRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var title = Required(request.Title, "title", "Title", errors);
        var genre = Required(request.Genre, "genre", "Genre", errors);
        var ageRating = Required(request.AgeRating, "ageRating", "AgeRating", errors);

        if (request.DurationMinutes is null)
        {
            errors["durationMinutes"] = ["DurationMinutes is required."];
        }

        if (request.ImdbRating is { } rating && rating * 10 % 1 != 0)
        {
            errors["imdbRating"] = ["ImdbRating can have at most one decimal place."];
        }

        MovieDescription? description = null;
        if (request.Description is { } source)
        {
            var themes = TrimItems(source.Themes);
            var highlights = TrimItems(source.Highlights);
            if (themes.Concat(highlights).Any(item => item.Length > MaxListItemLength))
            {
                errors["description"] =
                    [$"Each theme and highlight can be at most {MaxListItemLength} characters."];
            }

            // The stored texts are not nullable, so a missing one is kept empty.
            description = new MovieDescription
            {
                Tagline = Optional(source.Tagline) ?? "",
                Synopsis = Optional(source.Synopsis) ?? "",
                Themes = themes,
                Highlights = highlights,
            };
        }

        var cast = new List<AdminCastMemberDto>();
        foreach (var member in request.Cast ?? [])
        {
            var actorName = Optional(member?.ActorName);
            var characterName = Optional(member?.CharacterName);
            if (actorName is null || characterName is null)
            {
                errors["cast"] = ["Every cast member needs an actor name and a character name."];
                break;
            }

            cast.Add(new AdminCastMemberDto(
                actorName, characterName, Optional(member!.CharacterDescription) ?? ""));
        }

        if (errors.Count > 0)
        {
            throw Invalid(errors);
        }

        return new MovieInput(
            title,
            Optional(request.OriginalTitle),
            request.ReleaseYear,
            Optional(request.Director),
            request.ImdbRating,
            genre,
            request.DurationMinutes!.Value,
            ageRating,
            description,
            cast);
    }

    private static string Required(
        string? value, string field, string name, Dictionary<string, string[]> errors)
    {
        var trimmed = Optional(value);
        if (trimmed is null)
        {
            errors[field] = [$"{name} is required."];
        }

        return trimmed ?? "";
    }

    private static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<string> TrimItems(IReadOnlyList<string>? items) =>
        [.. (items ?? []).Select(Optional).OfType<string>()];

    // The description and the cast are built anew on each call: a retried transaction must not reuse
    // entities that a failed attempt already tracked.
    private static void Apply(Movie movie, MovieInput input)
    {
        movie.Title = input.Title;
        movie.OriginalTitle = input.OriginalTitle;
        movie.ReleaseYear = input.ReleaseYear;
        movie.Director = input.Director;
        movie.ImdbRating = input.ImdbRating;
        movie.Genre = input.Genre;
        movie.DurationMinutes = input.DurationMinutes;
        movie.AgeRating = input.AgeRating;
        movie.Description = input.Description is { } description
            ? new MovieDescription
            {
                Tagline = description.Tagline,
                Synopsis = description.Synopsis,
                Themes = [.. description.Themes],
                Highlights = [.. description.Highlights],
            }
            : null;
    }

    private static IEnumerable<MovieCastMember> NewCast(MovieInput input) =>
        input.Cast.Select((c, index) => new MovieCastMember
        {
            ActorName = c.ActorName,
            CharacterName = c.CharacterName,
            CharacterDescription = c.CharacterDescription,
            BillingOrder = index + 1,
        });

    private static AppException MovieNotFound() => new(ErrorCodes.NotFound, "Movie not found.");

    private static AppException MovieInUse() =>
        new(ErrorCodes.ResourceInUse, "The movie has bookings and cannot be deleted.");

    private static AppException Invalid(Dictionary<string, string[]> errors) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.") { FieldErrors = errors };

    /// <summary>A request after trimming, with everything required known to be there.</summary>
    private sealed record MovieInput(
        string Title,
        string? OriginalTitle,
        int? ReleaseYear,
        string? Director,
        decimal? ImdbRating,
        string Genre,
        int DurationMinutes,
        string AgeRating,
        MovieDescription? Description,
        IReadOnlyList<AdminCastMemberDto> Cast);
}
