using System.Net;
using System.Text.Json;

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
        Assert.Equal(expectedIds[..2], Ids(firstBody));
        Assert.Equal(4, firstBody.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, firstBody.GetProperty("page").GetInt32());
        Assert.Equal(2, firstBody.GetProperty("pageSize").GetInt32());

        var second = await client.GetAsync("/api/movies?page=2&pageSize=2");
        var secondBody = Parse(await second.Content.ReadAsStringAsync());

        Assert.Equal(expectedIds[2..], Ids(secondBody));
        Assert.Equal(4, secondBody.GetProperty("totalCount").GetInt32());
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
        // The seed rotates movies, so other movies have showtimes inside the window too.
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

    private static int[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToArray();
}
