using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Api.Errors;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Infrastructure.Persistence.Migrations;
using CinemaBooking.Infrastructure.Persistence.Seed;
using CinemaBooking.Tests.Support;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace CinemaBooking.Tests.Admin;

public sealed class CatalogVisibilityTests
{
    private const string BookingsUrl = "/api/bookings";

    [Fact]
    public async Task Hidden_movie_is_absent_from_the_list_and_its_pages_return_not_found()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var showtime = await CreateShowtimeAsync(factory);
        await HideMovieAsync(factory, showtime.MovieId);

        var list = await ReadJsonAsync(await client.GetAsync("/api/movies?pageSize=50"));
        var detail = await client.GetAsync($"/api/movies/{showtime.MovieId}");
        var showtimes = await client.GetAsync($"/api/movies/{showtime.MovieId}/showtimes");

        Assert.DoesNotContain(showtime.MovieId, Ids(list.GetProperty("items")));
        Assert.Equal(TopMovies.All.Count - 1, list.GetProperty("totalCount").GetInt32());
        await AssertProblemAsync(detail, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(showtimes, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Hidden_showtime_is_not_listed_and_has_no_seat_map()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        var hidden = await CreateShowtimeAsync(factory);
        var visible = await CreateShowtimeAsync(factory, daysAhead: 6);
        await HideShowtimeAsync(factory, hidden.Id);

        var listed = Ids(await ReadJsonAsync(await client.GetAsync($"/api/movies/{hidden.MovieId}/showtimes")));
        var seats = await client.GetAsync($"/api/showtimes/{hidden.Id}/seats");
        var visibleSeats = await client.GetAsync($"/api/showtimes/{visible.Id}/seats");

        Assert.DoesNotContain(hidden.Id, listed);
        Assert.Contains(visible.Id, listed);
        await AssertProblemAsync(seats, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Equal(HttpStatusCode.OK, visibleSeats.StatusCode);
    }

    [Fact]
    public async Task Showtime_of_a_hidden_movie_has_no_seat_map()
    {
        using var factory = new CinemaApiFactory();
        var showtime = await CreateShowtimeAsync(factory);
        await HideMovieAsync(factory, showtime.MovieId);

        var response = await factory.CreateClient().GetAsync($"/api/showtimes/{showtime.Id}/seats");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Hold_on_a_showtime_that_is_not_public_is_refused_and_changes_no_seat(bool hideMovie)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 1);
        if (hideMovie)
        {
            await HideMovieAsync(factory, showtime.MovieId);
        }
        else
        {
            await HideShowtimeAsync(factory, showtime.Id);
        }

        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId = showtime.Id, seatIds });

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "SHOWTIME_CLOSED");
        Assert.False(await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .AnyAsync(s => s.ShowtimeId == showtime.Id && s.Status != SeatStatus.Available)));
        Assert.Equal(0, await factory.ExecuteDbAsync(db => db.Bookings.CountAsync()));
    }

    [Fact]
    public async Task Pending_booking_can_still_be_paid_after_its_showtime_and_movie_are_hidden()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var bookingId = await HoldAsync(factory, client, showtime.Id);
        await HideShowtimeAsync(factory, showtime.Id);
        await HideMovieAsync(factory, showtime.MovieId);

        var response = await client.PostAsJsonAsync($"{BookingsUrl}/{bookingId}/pay", new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Paid", (await ReadJsonAsync(response)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Seeded_movies_are_all_public()
    {
        using var factory = new CinemaApiFactory();

        var body = await ReadJsonAsync(await factory.CreateClient().GetAsync("/api/movies?pageSize=50"));

        Assert.Equal(TopMovies.All.Count, body.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public void Migration_keeps_existing_movies_and_showtimes_visible()
    {
        var columns = new AddCatalogVisibility().UpOperations.OfType<AddColumnOperation>().ToList();

        Assert.Equal(["Movies", "Showtimes"], columns.Select(c => c.Table).Order());
        Assert.All(columns, column =>
        {
            Assert.Equal("IsActive", column.Name);
            Assert.Equal(true, column.DefaultValue);
        });
    }

    [Fact]
    public async Task A_movie_inserted_as_hidden_stays_hidden()
    {
        using var factory = new CinemaApiFactory();

        var id = await factory.ExecuteDbAsync(async db =>
        {
            var movie = new Movie
            {
                Title = "Hidden from the start",
                Genre = "Drama",
                DurationMinutes = 90,
                AgeRating = "P",
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime,
                IsActive = false,
            };
            db.Movies.Add(movie);
            await db.SaveChangesAsync();

            return movie.Id;
        });

        Assert.False(await factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.Id == id).Select(m => m.IsActive).SingleAsync()));
    }

    [Fact]
    public async Task Deleting_a_booked_showtime_is_recognised_as_a_foreign_key_violation()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        await HoldAsync(factory, client, showtime.Id);

        var exception = await Record.ExceptionAsync(() => factory.ExecuteDbAsync(db =>
            db.Showtimes.Where(s => s.Id == showtime.Id).ExecuteDeleteAsync()));

        Assert.NotNull(exception);
        var classifier = new DbErrorClassifier();
        Assert.True(classifier.IsForeignKeyViolation(exception));
        Assert.True(classifier.IsForeignKeyViolation(new DbUpdateException("save failed", exception)));
        Assert.False(classifier.IsUniqueViolation(exception));
    }

    [Fact]
    public void A_plain_foreign_key_error_code_is_a_foreign_key_violation()
    {
        Assert.True(new DbErrorClassifier().IsForeignKeyViolation(new SqliteException("failed", 19, 787)));
    }

    [Theory]
    [InlineData(19, 2067)]
    [InlineData(19, 1555)]
    [InlineData(19, 1811)]
    [InlineData(5, 5)]
    public void Other_database_errors_are_not_foreign_key_violations(int errorCode, int extendedErrorCode)
    {
        var exception = new SqliteException("failed", errorCode, extendedErrorCode);

        Assert.False(new DbErrorClassifier().IsForeignKeyViolation(exception));
    }

    [Fact]
    public void Resource_in_use_is_a_conflict_that_is_not_retryable()
    {
        Assert.Equal(409, ErrorStatusMap.StatusFor(ErrorCodes.ResourceInUse));
        Assert.False(ErrorStatusMap.IsRetryable(ErrorCodes.ResourceInUse));
    }

    // Far enough from the seeded showtimes, which cover the next three days.
    private static Task<Showtime> CreateShowtimeAsync(CinemaApiFactory factory, int daysAhead = 5) =>
        TestData.CreateShowtimeAsync(factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(daysAhead));

    private static Task HideMovieAsync(CinemaApiFactory factory, int movieId) =>
        factory.ExecuteDbAsync(db => db.Movies
            .Where(m => m.Id == movieId)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.IsActive, false)));

    private static Task HideShowtimeAsync(CinemaApiFactory factory, int showtimeId) =>
        factory.ExecuteDbAsync(db => db.Showtimes
            .Where(s => s.Id == showtimeId)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.IsActive, false)));

    private static async Task<Guid> HoldAsync(CinemaApiFactory factory, HttpClient client, int showtimeId)
    {
        var seatIds = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);
        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static int[] Ids(JsonElement items) =>
        items.EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToArray();

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await ReadJsonAsync(response);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }
}
