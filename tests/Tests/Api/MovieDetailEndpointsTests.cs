using System.Data.Common;
using System.Net;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Infrastructure.Persistence.Seed;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Tests.Api;

public sealed class MovieDetailEndpointsTests
{
    private const string Shawshank = "The Shawshank Redemption";

    [Fact]
    public async Task Detail_returns_every_field_of_a_seeded_movie()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var id = await SeededIdAsync(factory, Shawshank);
        var seed = Assert.Single(TopMovies.All, m => m.OriginalTitle == Shawshank);

        var response = await client.GetAsync($"/api/movies/{id}");
        var movie = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, movie.GetProperty("id").GetInt32());
        Assert.Equal(seed.Title, movie.GetProperty("title").GetString());
        Assert.Equal(Shawshank, movie.GetProperty("originalTitle").GetString());
        Assert.Equal(seed.ReleaseYear, movie.GetProperty("releaseYear").GetInt32());
        Assert.Equal(seed.Genre, movie.GetProperty("genre").GetString());
        Assert.Equal(seed.DurationMinutes, movie.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(seed.AgeRating, movie.GetProperty("ageRating").GetString());
        Assert.Equal(seed.Director, movie.GetProperty("director").GetString());
        Assert.Equal(9.3m, movie.GetProperty("imdbRating").GetDecimal());

        var description = movie.GetProperty("description");
        Assert.Equal(seed.Description.Tagline, description.GetProperty("tagline").GetString());
        Assert.Equal(seed.Description.Synopsis, description.GetProperty("synopsis").GetString());
        Assert.Equal(seed.Description.Themes, Strings(description.GetProperty("themes")));
        Assert.Equal(seed.Description.Highlights, Strings(description.GetProperty("highlights")));

        var cast = movie.GetProperty("cast").EnumerateArray().ToList();
        Assert.Equal("Tim Robbins", cast[0].GetProperty("actorName").GetString());
        Assert.Equal("Andy Dufresne", cast[0].GetProperty("characterName").GetString());
        Assert.Equal(
            seed.Cast.Select(c => (c.ActorName, c.CharacterName, c.CharacterDescription)),
            cast.Select(c => (
                c.GetProperty("actorName").GetString()!,
                c.GetProperty("characterName").GetString()!,
                c.GetProperty("characterDescription").GetString()!)));
    }

    [Fact]
    public async Task Detail_orders_the_cast_by_billing_order_not_by_insertion()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var movie = NewMovie(factory);
        await factory.ExecuteDbAsync(async db =>
        {
            db.Movies.Add(movie);
            // Saved one at a time so that the ids run against the billing order.
            foreach (var order in new[] { 3, 1, 2 })
            {
                movie.Cast.Add(new MovieCastMember
                {
                    ActorName = $"Actor {order}",
                    CharacterName = $"Character {order}",
                    CharacterDescription = "Description",
                    BillingOrder = order,
                });
                await db.SaveChangesAsync();
            }
        });

        var response = await client.GetAsync($"/api/movies/{movie.Id}");
        var body = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            ["Actor 1", "Actor 2", "Actor 3"],
            body.GetProperty("cast").EnumerateArray().Select(c => c.GetProperty("actorName").GetString()));
    }

    [Fact]
    public async Task Detail_of_an_unknown_movie_returns_not_found()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/movies/999999");
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", problem.GetProperty("code").GetString());
        Assert.False(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Movie_with_only_required_fields_has_null_details_and_an_empty_cast()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var movie = NewMovie(factory);
        await factory.ExecuteDbAsync(async db =>
        {
            db.Movies.Add(movie);
            await db.SaveChangesAsync();
        });

        var response = await client.GetAsync($"/api/movies/{movie.Id}");
        var body = Parse(await response.Content.ReadAsStringAsync());
        var list = Parse(await client.GetStringAsync("/api/movies?pageSize=50"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string[] optional = ["description", "originalTitle", "releaseYear", "director", "imdbRating"];
        Assert.All(optional, name => Assert.Equal(JsonValueKind.Null, body.GetProperty(name).ValueKind));
        Assert.Empty(body.GetProperty("cast").EnumerateArray());

        var item = Assert.Single(
            list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetInt32() == movie.Id);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("description").ValueKind);
    }

    [Fact]
    public async Task Detail_loads_the_movie_and_its_cast_with_a_single_command()
    {
        using var factory = new CinemaApiFactory();
        var counter = new CommandCounter();
        factory.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(counter)));
        var client = factory.CreateClient();
        var id = await SeededIdAsync(factory, Shawshank);
        counter.Reset();

        var response = await client.GetAsync($"/api/movies/{id}");
        var body = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(body.GetProperty("cast").GetArrayLength() > 1);
        Assert.Equal(1, counter.Count);
    }

    private static Task<int> SeededIdAsync(CinemaApiFactory factory, string originalTitle) =>
        factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.OriginalTitle == originalTitle).Select(m => m.Id).SingleAsync());

    private static Movie NewMovie(CinemaApiFactory factory) =>
        new()
        {
            Title = "Bare movie",
            Genre = "Drama",
            DurationMinutes = 90,
            AgeRating = "P",
            CreatedAt = factory.Clock.GetUtcNow().UtcDateTime,
        };

    private static JsonElement Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static string[] Strings(JsonElement array) =>
        array.EnumerateArray().Select(i => i.GetString()!).ToArray();

    private sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public int Count => _count;

        public void Reset() => _count = 0;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            return ValueTask.FromResult(result);
        }
    }
}
