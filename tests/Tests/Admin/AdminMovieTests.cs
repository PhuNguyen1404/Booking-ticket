using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence.Seed;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Admin;

public sealed class AdminMovieTests
{
    private const string MoviesUrl = "/api/admin/movies";
    private const int UnknownId = 999_999;

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(true, HttpStatusCode.Forbidden, "FORBIDDEN")]
    public async Task Every_endpoint_rejects_callers_who_are_not_admins(
        bool signedIn, HttpStatusCode status, string code)
    {
        using var factory = new CinemaApiFactory();
        var client = signedIn
            ? await AuthHelper.CreateCustomerClientAsync(factory)
            : factory.CreateClient();
        var id = (await FirstMovieAsync(factory)).Id;
        var before = await CatalogAsync(factory);

        HttpResponseMessage[] responses =
        [
            await client.GetAsync(MoviesUrl),
            await client.GetAsync($"{MoviesUrl}/{id}"),
            await client.PostAsJsonAsync(MoviesUrl, ValidMovie()),
            await client.PutAsJsonAsync($"{MoviesUrl}/{id}", ValidMovie()),
            await client.PutAsJsonAsync($"{MoviesUrl}/{id}/visibility", new { isActive = false }),
            await client.DeleteAsync($"{MoviesUrl}/{id}"),
        ];

        foreach (var response in responses)
        {
            await AssertProblemAsync(response, status, code);
        }

        Assert.Equal(before, await CatalogAsync(factory));
        Assert.True((await factory.ExecuteDbAsync(db => db.Movies.SingleAsync(m => m.Id == id))).IsActive);
    }

    [Fact]
    public async Task Create_returns_the_trimmed_movie_which_customers_then_see()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var body = ValidMovie();
        body["title"] = "  Aurora  ";
        body["originalTitle"] = "   ";
        body["director"] = " Jane Doe ";
        body["description"] = new JsonObject
        {
            ["tagline"] = " Light in the north ",
            ["themes"] = new JsonArray(" hope ", "  "),
            ["highlights"] = new JsonArray("score"),
        };
        body["cast"] = new JsonArray(CastMember(" Ann ", " Nova "), CastMember("Ben", "Orion", " Guide "));

        var response = await client.PostAsJsonAsync(MoviesUrl, body);
        var created = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal("Aurora", created.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("originalTitle").ValueKind);
        Assert.Equal("Jane Doe", created.GetProperty("director").GetString());
        Assert.Equal(8.5m, created.GetProperty("imdbRating").GetDecimal());
        Assert.True(created.GetProperty("isActive").GetBoolean());
        Assert.Equal(0, created.GetProperty("showtimeCount").GetInt32());
        Assert.Equal(0, created.GetProperty("bookingCount").GetInt32());
        var description = created.GetProperty("description");
        Assert.Equal("Light in the north", description.GetProperty("tagline").GetString());
        Assert.Equal("", description.GetProperty("synopsis").GetString());
        Assert.Equal(["hope"], Strings(description.GetProperty("themes")));
        Assert.Equal(["score"], Strings(description.GetProperty("highlights")));
        Assert.Equal([("Ann", "Nova", ""), ("Ben", "Orion", "Guide")], Cast(created));

        var stored = await factory.ExecuteDbAsync(db =>
            db.Movies.Include(m => m.Cast).SingleAsync(m => m.Id == id));
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, stored.CreatedAt);
        Assert.Equal([1, 2], stored.Cast.Select(c => c.BillingOrder).Order());

        var publicList = await ReadJsonAsync(await factory.CreateClient().GetAsync("/api/movies?pageSize=50"));
        Assert.Contains(
            id, publicList.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task Create_without_description_or_cast_stores_neither()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            MoviesUrl, new { title = "Bare", genre = "Drama", durationMinutes = 90, ageRating = "P" });
        var created = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("description").ValueKind);
        Assert.Equal(0, created.GetProperty("cast").GetArrayLength());
    }

    public static TheoryData<string, string, string> InvalidFields => new()
    {
        { "title", "\"\"", "title" },
        { "title", "\"   \"", "title" },
        { "genre", "\"  \"", "genre" },
        { "durationMinutes", "0", "durationMinutes" },
        { "durationMinutes", "601", "durationMinutes" },
        { "durationMinutes", "null", "durationMinutes" },
        { "imdbRating", "-0.1", "imdbRating" },
        { "imdbRating", "10.1", "imdbRating" },
        { "imdbRating", "7.25", "imdbRating" },
        { "releaseYear", "1887", "releaseYear" },
        { "releaseYear", "2101", "releaseYear" },
        { "cast", $"[{string.Join(',', Enumerable.Repeat("{\"actorName\":\"A\",\"characterName\":\"B\"}", 31))}]", "cast" },
        { "cast", "[null]", "cast" },
        { "description", $"{{\"themes\":[\"{new string('x', 201)}\"]}}", "description" },
        { "description", $"{{\"highlights\":[\"{new string('x', 201)}\"]}}", "description" },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Create_with_an_invalid_value_names_the_field_and_stores_nothing(
        string property, string json, string field)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var before = await CatalogAsync(factory);
        var body = ValidMovie();
        body[property] = JsonNode.Parse(json);

        var response = await client.PostAsJsonAsync(MoviesUrl, body);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        Assert.Equal(before, await CatalogAsync(factory));
    }

    [Theory]
    [InlineData(1, 0, 1888)]
    [InlineData(600, 10, 2100)]
    public async Task Create_accepts_the_limits(int durationMinutes, int imdbRating, int releaseYear)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var body = ValidMovie(durationMinutes);
        body["imdbRating"] = imdbRating;
        body["releaseYear"] = releaseYear;
        body["cast"] = new JsonArray(
            Enumerable.Range(1, 30).Select(i => (JsonNode)CastMember($"Actor {i}", $"Role {i}")).ToArray());

        var response = await client.PostAsJsonAsync(MoviesUrl, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Update_replaces_every_field_and_the_whole_cast_in_the_given_order()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movie = await FirstMovieAsync(factory);
        // A seeded movie has showtimes, so the duration stays as it is.
        var body = ValidMovie(movie.DurationMinutes);
        body["title"] = "Renamed";
        body["description"] = new JsonObject { ["synopsis"] = "New synopsis" };
        body["cast"] = new JsonArray(CastMember("Zed", "Last"), CastMember("Amy", "First"));

        var response = await client.PutAsJsonAsync($"{MoviesUrl}/{movie.Id}", body);
        var updated = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Renamed", updated.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("originalTitle").ValueKind);
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("director").ValueKind);
        Assert.Equal("New synopsis", updated.GetProperty("description").GetProperty("synopsis").GetString());
        Assert.Equal(0, updated.GetProperty("description").GetProperty("themes").GetArrayLength());
        Assert.Equal([("Zed", "Last", ""), ("Amy", "First", "")], Cast(updated));

        var stored = await factory.ExecuteDbAsync(db =>
            db.Movies.Include(m => m.Cast).SingleAsync(m => m.Id == movie.Id));
        Assert.Equal(movie.CreatedAt, stored.CreatedAt);
        Assert.Equal(
            [("Zed", 1), ("Amy", 2)],
            stored.Cast.OrderBy(c => c.BillingOrder).Select(c => (c.ActorName, c.BillingOrder)));
    }

    [Fact]
    public async Task Update_with_a_new_title_and_one_cast_member_is_what_customers_then_see()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var body = ValidMovie();
        body["cast"] = new JsonArray(CastMember("Ann", "Nova"), CastMember("Ben", "Orion"), CastMember("Cy", "Vega"));
        var created = await client.PostAsJsonAsync(MoviesUrl, body);
        created.EnsureSuccessStatusCode();
        var id = (await ReadJsonAsync(created)).GetProperty("id").GetInt32();
        body["title"] = "Renamed";
        body["cast"] = new JsonArray(CastMember("Dee", "Lyra", "Pilot"));

        var response = await client.PutAsJsonAsync($"{MoviesUrl}/{id}", body);
        var publicDetail = await factory.CreateClient().GetAsync($"/api/movies/{id}");
        var detail = await ReadJsonAsync(publicDetail);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
        Assert.Equal("Renamed", detail.GetProperty("title").GetString());
        Assert.Equal([("Dee", "Lyra", "Pilot")], Cast(detail));
        Assert.Equal(1, await factory.ExecuteDbAsync(db => db.MovieCastMembers.CountAsync(c => c.MovieId == id)));
    }

    [Fact]
    public async Task Update_can_clear_the_description_and_change_the_duration_of_a_movie_without_showtimes()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = await CreateMovieAsync(client);
        var body = ValidMovie(durationMinutes: 150);
        body["description"] = null;
        body["cast"] = null;

        var response = await client.PutAsJsonAsync($"{MoviesUrl}/{id}", body);
        var updated = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(150, updated.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("description").ValueKind);
        Assert.Equal(0, updated.GetProperty("cast").GetArrayLength());
    }

    [Fact]
    public async Task Update_changing_the_duration_of_a_movie_with_showtimes_is_refused_and_saves_nothing()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movie = await FirstMovieAsync(factory);
        var before = await (await client.GetAsync($"{MoviesUrl}/{movie.Id}")).Content.ReadAsStringAsync();

        var response = await client.PutAsJsonAsync(
            $"{MoviesUrl}/{movie.Id}", ValidMovie(movie.DurationMinutes + 1));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        var after = await (await client.GetAsync($"{MoviesUrl}/{movie.Id}")).Content.ReadAsStringAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Unknown_movie_returns_not_found_on_every_endpoint_that_takes_an_id()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var url = $"{MoviesUrl}/{UnknownId}";
        var before = await CatalogAsync(factory);

        HttpResponseMessage[] responses =
        [
            await client.GetAsync(url),
            await client.PutAsJsonAsync(url, ValidMovie()),
            await client.PutAsJsonAsync($"{url}/visibility", new { isActive = false }),
            await client.DeleteAsync(url),
        ];

        foreach (var response in responses)
        {
            await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        }

        Assert.Equal(before, await CatalogAsync(factory));
    }

    [Fact]
    public async Task Delete_removes_the_movie_with_its_cast_showtimes_and_seats()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var before = await CatalogAsync(factory);
        var id = await CreateMovieAsync(client);
        await CreateShowtimeAsync(factory, client, id);

        var response = await client.DeleteAsync($"{MoviesUrl}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // Only what belonged to the deleted movie is gone.
        Assert.Equal(before, await CatalogAsync(factory));
        Assert.False(await factory.ExecuteDbAsync(db => db.Movies.AnyAsync(m => m.Id == id)));
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Paid)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public async Task Delete_of_a_movie_with_a_booking_in_any_status_is_refused_and_deletes_nothing(
        BookingStatus status)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = await CreateMovieAsync(client);
        var showtimeId = await CreateShowtimeAsync(factory, client, id);
        var bookingId = await HoldAsync(factory, showtimeId);
        await factory.ExecuteDbAsync(db => db.Bookings
            .Where(b => b.Id == bookingId)
            .ExecuteUpdateAsync(x => x.SetProperty(b => b.Status, status)));
        var before = await CatalogAsync(factory);

        var response = await client.DeleteAsync($"{MoviesUrl}/{id}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        Assert.Equal(before, await CatalogAsync(factory));
    }

    [Fact]
    public async Task Delete_blocked_by_a_foreign_key_is_refused_and_rolls_back_what_it_had_deleted()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = await CreateMovieAsync(client);
        var showtimeId = await CreateShowtimeAsync(factory, client, id);
        var otherShowtimeId = await CreateShowtimeAsync(factory, client, (await FirstMovieAsync(factory)).Id, 25);
        var bookingId = await HoldAsync(factory, otherShowtimeId);
        // A row the booking check does not see, standing in for a booking that slips in after it.
        await factory.ExecuteDbAsync(async db =>
        {
            var taken = await db.BookingSeats.Select(s => s.SeatId).ToListAsync();
            var seatId = await db.Seats.Where(s => !taken.Contains(s.Id)).Select(s => s.Id).FirstAsync();
            db.BookingSeats.Add(new BookingSeat
            {
                BookingId = bookingId,
                SeatId = seatId,
                ShowtimeId = showtimeId,
                PriceVnd = 90_000,
            });
            await db.SaveChangesAsync();
        });
        var before = await CatalogAsync(factory);

        var response = await client.DeleteAsync($"{MoviesUrl}/{id}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        Assert.Equal(before, await CatalogAsync(factory));
    }

    [Fact]
    public async Task Visibility_hides_and_shows_the_movie()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = (await FirstMovieAsync(factory)).Id;

        var hide = await client.PutAsJsonAsync($"{MoviesUrl}/{id}/visibility", new { isActive = false });
        var whileHidden = await factory.CreateClient().GetAsync($"/api/movies/{id}");
        var show = await client.PutAsJsonAsync($"{MoviesUrl}/{id}/visibility", new { isActive = true });
        var afterShown = await factory.CreateClient().GetAsync($"/api/movies/{id}");

        Assert.Equal(HttpStatusCode.NoContent, hide.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, whileHidden.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, show.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterShown.StatusCode);
    }

    [Fact]
    public async Task Visibility_without_the_flag_names_is_active_and_changes_nothing()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var id = (await FirstMovieAsync(factory)).Id;

        var response = await client.PutAsJsonAsync($"{MoviesUrl}/{id}/visibility", new { });

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("isActive", out _));
        Assert.True((await FirstMovieAsync(factory)).IsActive);
    }

    [Fact]
    public async Task List_includes_hidden_movies_with_their_showtime_and_booking_counts()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        // Sorts before the seeded titles.
        var body = ValidMovie();
        body["title"] = "000 Hidden";
        var id = (await ReadJsonAsync(await client.PostAsJsonAsync(MoviesUrl, body))).GetProperty("id").GetInt32();
        var showtimeId = await CreateShowtimeAsync(factory, client, id);
        await CreateShowtimeAsync(factory, client, id, 25);
        await HoldAsync(factory, showtimeId);
        (await client.PutAsJsonAsync($"{MoviesUrl}/{id}/visibility", new { isActive = false }))
            .EnsureSuccessStatusCode();

        var response = await client.GetAsync($"{MoviesUrl}?pageSize=50");
        var list = await ReadJsonAsync(response);
        var detail = await ReadJsonAsync(await client.GetAsync($"{MoviesUrl}/{id}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TopMovies.All.Count + 1, list.GetProperty("totalCount").GetInt32());
        var first = list.GetProperty("items")[0];
        Assert.Equal(id, first.GetProperty("id").GetInt32());
        Assert.False(first.GetProperty("isActive").GetBoolean());
        Assert.Equal(2, first.GetProperty("showtimeCount").GetInt32());
        Assert.Equal(1, first.GetProperty("bookingCount").GetInt32());
        Assert.False(detail.GetProperty("isActive").GetBoolean());
        Assert.Equal(2, detail.GetProperty("showtimeCount").GetInt32());
        Assert.Equal(1, detail.GetProperty("bookingCount").GetInt32());
    }

    [Fact]
    public async Task List_is_paged_in_title_order()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var expected = await factory.ExecuteDbAsync(db =>
            db.Movies.OrderBy(m => m.Title).ThenBy(m => m.Id).Select(m => m.Id).Skip(2).Take(2).ToListAsync());

        var page = await ReadJsonAsync(await client.GetAsync($"{MoviesUrl}?page=2&pageSize=2"));

        Assert.Equal(expected, page.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("id").GetInt32()));
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        Assert.Equal(2, page.GetProperty("pageSize").GetInt32());
    }

    [Theory]
    [InlineData("pageSize=51", "pageSize")]
    [InlineData("page=0", "page")]
    public async Task List_with_invalid_paging_names_the_parameter(string query, string field)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.GetAsync($"{MoviesUrl}?{query}");

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    private static JsonObject ValidMovie(int durationMinutes = 100) => new()
    {
        ["title"] = "New movie",
        ["genre"] = "Drama",
        ["durationMinutes"] = durationMinutes,
        ["ageRating"] = "T13",
        ["releaseYear"] = 2030,
        ["imdbRating"] = 8.5,
    };

    private static JsonObject CastMember(string actorName, string characterName, string? description = null) => new()
    {
        ["actorName"] = actorName,
        ["characterName"] = characterName,
        ["characterDescription"] = description,
    };

    private static async Task<int> CreateMovieAsync(HttpClient client)
    {
        var body = ValidMovie();
        body["cast"] = new JsonArray(CastMember("Ann", "Nova"));
        var response = await client.PostAsJsonAsync(MoviesUrl, body);
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetInt32();
    }

    // Far enough from the seeded showtimes, which cover the next three days.
    private static async Task<int> CreateShowtimeAsync(
        CinemaApiFactory factory, HttpClient client, int movieId, int daysAhead = 20)
    {
        var auditoriumId = await factory.ExecuteDbAsync(db =>
            db.Auditoriums.Where(a => a.Name == "Phòng 1").Select(a => a.Id).SingleAsync());
        var response = await client.PostAsJsonAsync("/api/admin/showtimes", new
        {
            movieId,
            auditoriumId,
            startsAt = factory.Clock.GetUtcNow().AddDays(daysAhead),
            basePriceVnd = 90_000,
        });
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetInt32();
    }

    private static async Task<Guid> HoldAsync(CinemaApiFactory factory, int showtimeId)
    {
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var seatIds = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);
        var response = await customer.PostAsJsonAsync("/api/bookings", new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static Task<Movie> FirstMovieAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(db => db.Movies.AsNoTracking().OrderBy(m => m.Id).FirstAsync());

    private static Task<(int Movies, int Cast, int Showtimes, int Seats)> CatalogAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(async db => (
            await db.Movies.CountAsync(),
            await db.MovieCastMembers.CountAsync(),
            await db.Showtimes.CountAsync(),
            await db.ShowtimeSeats.CountAsync()));

    private static string[] Strings(JsonElement array) =>
        array.EnumerateArray().Select(i => i.GetString()!).ToArray();

    private static (string, string, string)[] Cast(JsonElement movie) =>
        movie.GetProperty("cast").EnumerateArray()
            .Select(c => (
                c.GetProperty("actorName").GetString()!,
                c.GetProperty("characterName").GetString()!,
                c.GetProperty("characterDescription").GetString()!))
            .ToArray();

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await ReadJsonAsync(response);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());

        return problem;
    }
}
