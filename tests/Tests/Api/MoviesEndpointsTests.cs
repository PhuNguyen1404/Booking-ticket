using System.Net;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Infrastructure.Persistence.Seed;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Api;

public sealed class MoviesEndpointsTests
{
    [Fact]
    public async Task List_returns_the_requested_page_in_title_then_id_order()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var expectedIds = await factory.ExecuteDbAsync(db =>
            db.Movies.OrderBy(m => m.Title).ThenBy(m => m.Id).Select(m => m.Id).ToArrayAsync());

        var first = await client.GetAsync("/api/movies?page=1&pageSize=2");
        var firstBody = Parse(await first.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(expectedIds.Take(2), Ids(firstBody));
        Assert.Equal(TopMovies.All.Count, firstBody.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, firstBody.GetProperty("page").GetInt32());
        Assert.Equal(2, firstBody.GetProperty("pageSize").GetInt32());

        var second = await client.GetAsync("/api/movies?page=2&pageSize=2");
        var secondBody = Parse(await second.Content.ReadAsStringAsync());

        Assert.Equal(expectedIds.Skip(2).Take(2), Ids(secondBody));
        Assert.Equal(TopMovies.All.Count, secondBody.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task List_items_carry_the_original_title_year_rating_and_structured_description()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/movies?pageSize=2");
        var items = Parse(await response.Content.ReadAsStringAsync()).GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, items.Count);
        Assert.All(items, item =>
        {
            var seed = Assert.Single(TopMovies.All, m => m.Title == item.GetProperty("title").GetString());
            Assert.Equal(seed.OriginalTitle, item.GetProperty("originalTitle").GetString());
            Assert.Equal(seed.ReleaseYear, item.GetProperty("releaseYear").GetInt32());
            Assert.Equal(seed.ImdbRating, item.GetProperty("imdbRating").GetDecimal());

            var description = item.GetProperty("description");
            Assert.Equal(seed.Description.Tagline, description.GetProperty("tagline").GetString());
            Assert.Equal(seed.Description.Synopsis, description.GetProperty("synopsis").GetString());
            Assert.Equal(seed.Description.Themes, Strings(description.GetProperty("themes")));
            Assert.Equal(seed.Description.Highlights, Strings(description.GetProperty("highlights")));
        });
    }

    [Theory]
    [InlineData("/api/movies?pageSize=51", "pageSize")]
    [InlineData("/api/movies?page=0", "page")]
    public async Task List_rejects_out_of_range_paging_with_validation_problem(string url, string field)
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync(url);
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_FAILED", problem.GetProperty("code").GetString());
        Assert.False(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Showtimes_contain_only_those_starting_within_the_next_14_days_in_start_order()
    {
        using var factory = new CinemaApiFactory();
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var movieId = await factory.ExecuteDbAsync(db => db.Movies.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync());

        // Auditorium 2 keeps these apart from the seeded showtimes of auditorium 1.
        var past = await TestData.CreateShowtimeAsync(factory, now.AddHours(-1), auditoriumId: 2);
        var inWindow = await TestData.CreateShowtimeAsync(factory, now.AddDays(2), auditoriumId: 2);
        var lastDay = await TestData.CreateShowtimeAsync(factory, now.AddDays(14), auditoriumId: 2);
        var tooLate = await TestData.CreateShowtimeAsync(factory, now.AddDays(15), auditoriumId: 2);
        // Another movie with a showtime inside the window, whatever the seed holds.
        await factory.ExecuteDbAsync(async db =>
        {
            var other = new Movie
            {
                Title = "Another movie",
                Genre = "Drama",
                DurationMinutes = 90,
                AgeRating = "P",
                CreatedAt = now,
            };
            db.Showtimes.Add(new Showtime
            {
                Movie = other,
                AuditoriumId = 2,
                StartsAt = now.AddDays(3),
                EndsAt = now.AddDays(3).AddMinutes(105),
                BasePriceVnd = 90_000,
                CreatedAt = now,
            });
            await db.SaveChangesAsync();
        });
        var otherMoviesShowtimes = await factory.ExecuteDbAsync(db => db.Showtimes.CountAsync(
            s => s.MovieId != movieId && s.StartsAt > now && s.StartsAt <= now.AddDays(14)));
        Assert.True(otherMoviesShowtimes > 0);

        var response = await factory.CreateClient().GetAsync($"/api/movies/{movieId}/showtimes");
        var items = Parse(await response.Content.ReadAsStringAsync()).EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(items, i => Assert.Equal(movieId, i.GetProperty("movieId").GetInt32()));
        var ids = items.Select(i => i.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(inWindow.Id, ids);
        Assert.Contains(lastDay.Id, ids);
        Assert.DoesNotContain(past.Id, ids);
        Assert.DoesNotContain(tooLate.Id, ids);

        var startsAt = items.Select(i => i.GetProperty("startsAt").GetDateTime()).ToList();
        Assert.All(startsAt, s => Assert.True(s > now && s <= now.AddDays(14)));
        Assert.Equal(startsAt.Order(), startsAt);
    }

    [Fact]
    public async Task Showtimes_of_an_unknown_movie_return_not_found()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/movies/999999/showtimes");
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", problem.GetProperty("code").GetString());
        Assert.False(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    private static JsonElement Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static string[] Strings(JsonElement array) =>
        array.EnumerateArray().Select(i => i.GetString()!).ToArray();

    private static int[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToArray();
}
