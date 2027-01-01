using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Admin;

public sealed class AdminShowtimeTests
{
    private const string ShowtimesUrl = "/api/admin/showtimes";
    private const string AuditoriumsUrl = "/api/admin/auditoriums";
    private const long BasePriceVnd = 90_000;

    [Fact]
    public async Task Create_returns_the_showtime_with_one_available_priced_seat_per_auditorium_seat()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, duration) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var seatRowsBefore = await factory.ExecuteDbAsync(db => db.Seats.CountAsync());
        var startsAt = FutureStart(factory);

        var response = await CreateAsync(client, movieId, auditoriumId, startsAt);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = body.GetProperty("id").GetInt32();
        Assert.Equal(movieId, body.GetProperty("movieId").GetInt32());
        Assert.Equal(auditoriumId, body.GetProperty("auditoriumId").GetInt32());
        Assert.EndsWith("Z", body.GetProperty("startsAt").GetString());
        Assert.Equal(startsAt.UtcDateTime, body.GetProperty("startsAt").GetDateTime());
        Assert.Equal(startsAt.UtcDateTime.AddMinutes(duration + 15), body.GetProperty("endsAt").GetDateTime());
        Assert.Equal(BasePriceVnd, body.GetProperty("basePriceVnd").GetInt64());
        Assert.Equal(80, body.GetProperty("seatCount").GetInt32());

        var seats = await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .Where(s => s.ShowtimeId == id)
            .Select(s => new { s.Status, s.PriceVnd, s.Seat.Type, s.Seat.AuditoriumId })
            .ToListAsync());
        Assert.Equal(80, seats.Count);
        Assert.All(seats, s => Assert.Equal(SeatStatus.Available, s.Status));
        Assert.All(seats, s => Assert.Equal(auditoriumId, s.AuditoriumId));
        Assert.Equal(20, seats.Count(s => s.Type == SeatType.Vip));
        Assert.All(seats, s => Assert.Equal(s.Type == SeatType.Vip ? 110_000 : BasePriceVnd, s.PriceVnd));
        Assert.Equal(seatRowsBefore, await factory.ExecuteDbAsync(db => db.Seats.CountAsync()));
    }

    [Fact]
    public async Task Create_converts_an_offset_start_time_to_utc()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var startsAt = FutureStart(factory).ToOffset(TimeSpan.FromHours(7));

        var response = await CreateAsync(client, movieId, auditoriumId, startsAt);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = body.GetProperty("id").GetInt32();
        var stored = await factory.ExecuteDbAsync(db => db.Showtimes.SingleAsync(s => s.Id == id));
        Assert.Equal(startsAt.UtcDateTime, stored.StartsAt);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(true, HttpStatusCode.Forbidden, "FORBIDDEN")]
    public async Task Both_endpoints_reject_callers_who_are_not_admins(
        bool signedIn, HttpStatusCode status, string code)
    {
        using var factory = new CinemaApiFactory();
        var client = signedIn
            ? await AuthHelper.CreateCustomerClientAsync(factory)
            : factory.CreateClient();
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var showtimesBefore = await ShowtimeCountAsync(factory);

        var list = await client.GetAsync(AuditoriumsUrl);
        var create = await CreateAsync(client, movieId, auditoriumId, FutureStart(factory));

        await AssertProblemAsync(list, status, code);
        await AssertProblemAsync(create, status, code);
        Assert.Equal(showtimesBefore, await ShowtimeCountAsync(factory));
    }

    [Theory]
    // The new start is the existing showtime's end or start, shifted by the given minutes.
    [InlineData(true, -1)]
    [InlineData(false, 0)]
    [InlineData(false, -60)]
    public async Task Create_overlapping_another_showtime_in_the_auditorium_returns_showtime_overlap(
        bool fromEnd, int minutes)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, duration) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var first = FutureStart(factory);
        (await CreateAsync(client, movieId, auditoriumId, first)).EnsureSuccessStatusCode();
        var showtimesBefore = await ShowtimeCountAsync(factory);
        var seatsBefore = await factory.ExecuteDbAsync(db => db.ShowtimeSeats.CountAsync());
        var anchor = fromEnd ? first.AddMinutes(duration + 15) : first;

        var response = await CreateAsync(client, movieId, auditoriumId, anchor.AddMinutes(minutes));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "SHOWTIME_OVERLAP");
        Assert.Equal(showtimesBefore, await ShowtimeCountAsync(factory));
        Assert.Equal(seatsBefore, await factory.ExecuteDbAsync(db => db.ShowtimeSeats.CountAsync()));
    }

    [Fact]
    public async Task Create_touching_another_showtime_or_in_another_auditorium_succeeds()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, duration) = await FirstMovieAsync(factory);
        var firstRoom = await AuditoriumIdAsync(factory, "Phòng 1");
        var secondRoom = await AuditoriumIdAsync(factory, "Phòng 2");
        var start = FutureStart(factory);
        var length = TimeSpan.FromMinutes(duration + 15);
        (await CreateAsync(client, movieId, firstRoom, start)).EnsureSuccessStatusCode();

        var atEnd = await CreateAsync(client, movieId, firstRoom, start + length);
        var endingAtStart = await CreateAsync(client, movieId, firstRoom, start - length);
        var otherRoom = await CreateAsync(client, movieId, secondRoom, start);

        Assert.Equal(HttpStatusCode.Created, atEnd.StatusCode);
        Assert.Equal(HttpStatusCode.Created, endingAtStart.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherRoom.StatusCode);
        Assert.Equal(72, (await ReadJsonAsync(otherRoom)).GetProperty("seatCount").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public async Task Create_not_starting_in_the_future_names_starts_at(int minutesFromNow)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var showtimesBefore = await ShowtimeCountAsync(factory);

        var response = await CreateAsync(
            client, movieId, auditoriumId, factory.Clock.GetUtcNow().AddMinutes(minutesFromNow));

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("startsAt", out _));
        Assert.Equal(showtimesBefore, await ShowtimeCountAsync(factory));
    }

    [Fact]
    public async Task Create_ending_beyond_the_last_representable_date_names_starts_at()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");

        var response = await CreateAsync(
            client, movieId, auditoriumId, new DateTimeOffset(9999, 12, 31, 23, 0, 0, TimeSpan.Zero));

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("startsAt", out _));
    }

    [Theory]
    [InlineData(5_000)]
    [InlineData(9_999)]
    [InlineData(1_000_001)]
    [InlineData(2_000_000)]
    [InlineData(3_000_000_000)]
    public async Task Create_with_a_price_out_of_range_names_base_price(long basePriceVnd)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var showtimesBefore = await ShowtimeCountAsync(factory);

        var response = await CreateAsync(client, movieId, auditoriumId, FutureStart(factory), basePriceVnd);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("basePriceVnd", out _));
        Assert.Equal(showtimesBefore, await ShowtimeCountAsync(factory));
    }

    [Theory]
    [InlineData(10_000)]
    [InlineData(1_000_000)]
    public async Task Create_accepts_the_price_limits(long basePriceVnd)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");

        var response = await CreateAsync(client, movieId, auditoriumId, FutureStart(factory), basePriceVnd);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Create_for_an_unknown_movie_or_auditorium_returns_not_found(
        bool unknownMovie, bool unknownAuditorium)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var (movieId, _) = await FirstMovieAsync(factory);
        var auditoriumId = await AuditoriumIdAsync(factory, "Phòng 1");
        var showtimesBefore = await ShowtimeCountAsync(factory);

        var response = await CreateAsync(
            client,
            unknownMovie ? 999_999 : movieId,
            unknownAuditorium ? 999_999 : auditoriumId,
            FutureStart(factory));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Equal(showtimesBefore, await ShowtimeCountAsync(factory));
    }

    [Fact]
    public async Task Auditoriums_are_listed_by_name_with_their_seat_counts()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        // Sorts before the seeded names although it is inserted last.
        await factory.ExecuteDbAsync(async db =>
        {
            db.Auditoriums.Add(new() { Name = "IMAX", CreatedAt = factory.Clock.GetUtcNow().UtcDateTime });
            await db.SaveChangesAsync();
        });

        var response = await client.GetAsync(AuditoriumsUrl);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            [("IMAX", 0), ("Phòng 1", 80), ("Phòng 2", 72)],
            body.EnumerateArray()
                .Select(a => (a.GetProperty("name").GetString()!, a.GetProperty("seatCount").GetInt32())));
        Assert.Equal(
            await AuditoriumIdAsync(factory, "Phòng 1"),
            body[1].GetProperty("id").GetInt32());
    }

    // Far enough from the seeded showtimes, which cover the next three days.
    private static DateTimeOffset FutureStart(CinemaApiFactory factory) =>
        factory.Clock.GetUtcNow().AddDays(20);

    private static Task<HttpResponseMessage> CreateAsync(
        HttpClient client,
        int movieId,
        int auditoriumId,
        DateTimeOffset startsAt,
        long basePriceVnd = BasePriceVnd) =>
        client.PostAsJsonAsync(ShowtimesUrl, new { movieId, auditoriumId, startsAt, basePriceVnd });

    private static Task<(int Id, int DurationMinutes)> FirstMovieAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(async db =>
        {
            var movie = await db.Movies.OrderBy(m => m.Id).FirstAsync();
            return (movie.Id, movie.DurationMinutes);
        });

    private static Task<int> AuditoriumIdAsync(CinemaApiFactory factory, string name) =>
        factory.ExecuteDbAsync(db => db.Auditoriums.Where(a => a.Name == name).Select(a => a.Id).SingleAsync());

    private static Task<int> ShowtimeCountAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(db => db.Showtimes.CountAsync());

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
