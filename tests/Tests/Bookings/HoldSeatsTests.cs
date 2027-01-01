using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Bookings;

public sealed class HoldSeatsTests
{
    private const string BookingsUrl = "/api/bookings";

    [Fact]
    public async Task Hold_creates_a_pending_booking_and_holds_the_seats()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var standard = (await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1))[0];
        var vip = (await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Vip, 1))[0];
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        // VIP first, so that the response order cannot come from the request order.
        var response = await HoldAsync(client, showtimeId, vip, standard);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/bookings/{id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal("Pending", body.GetProperty("status").GetString());
        Assert.Equal(showtimeId, body.GetProperty("showtimeId").GetInt32());
        Assert.Equal(now.AddMinutes(10), body.GetProperty("expiresAt").GetDateTime());
        Assert.Equal(now, body.GetProperty("createdAt").GetDateTime());
        Assert.Equal(200_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal(
            [(standard, 90_000L), (vip, 110_000L)],
            body.GetProperty("seats").EnumerateArray()
                .Select(s => (s.GetProperty("seatId").GetInt32(), s.GetProperty("priceVnd").GetInt64())));

        var seats = await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .Where(s => s.ShowtimeId == showtimeId && (s.SeatId == standard || s.SeatId == vip))
            .ToListAsync());
        Assert.All(seats, s =>
        {
            Assert.Equal(SeatStatus.Held, s.Status);
            Assert.Equal(id, s.BookingId);
            Assert.Equal(now.AddMinutes(10), s.HeldUntil);
        });
        var lines = await factory.ExecuteDbAsync(db => db.BookingSeats.Where(s => s.BookingId == id).ToListAsync());
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal(showtimeId, l.ShowtimeId));
        Assert.Equal(200_000, lines.Sum(l => l.PriceVnd));
    }

    [Fact]
    public async Task Hold_accepts_the_largest_allowed_number_of_seats()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 8);

        var response = await HoldAsync(client, showtimeId, ids);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(8, (await ReadJsonAsync(response)).GetProperty("seats").GetArrayLength());
    }

    [Theory]
    [InlineData("none")]
    [InlineData("null")]
    [InlineData("tooMany")]
    [InlineData("duplicate")]
    [InlineData("otherAuditorium")]
    public async Task Hold_with_invalid_seat_ids_names_seat_ids_and_changes_nothing(string scenario)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var free = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 9);
        var foreign = await factory.ExecuteDbAsync(db => db.Seats
            .Where(s => s.AuditoriumId != 1)
            .Select(s => s.Id)
            .FirstAsync());
        int[]? ids = scenario switch
        {
            "none" => [],
            "null" => null,
            "tooMany" => free,
            "duplicate" => [free[0], free[0]],
            _ => [free[0], foreign],
        };

        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds = ids });

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("seatIds", out _));
        await AssertNothingHeldAsync(factory, showtimeId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Hold_without_a_showtime_names_showtime_id_and_changes_nothing(bool sendNull)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);

        var response = sendNull
            ? await client.PostAsJsonAsync(BookingsUrl, new { showtimeId = (int?)null, seatIds = ids })
            : await client.PostAsJsonAsync(BookingsUrl, new { seatIds = ids });

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("showtimeId", out _));
        await AssertNothingHeldAsync(factory, showtimeId);
    }

    [Fact]
    public async Task Hold_of_taken_seats_lists_them_and_leaves_the_others_untouched()
    {
        using var factory = new CinemaApiFactory();
        var first = await AuthHelper.CreateCustomerClientAsync(factory);
        var second = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 3);
        var (held, booked, free) = (ids[0], ids[1], ids[2]);
        (await HoldAsync(first, showtimeId, held)).EnsureSuccessStatusCode();
        await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .Where(s => s.ShowtimeId == showtimeId && s.SeatId == booked)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SeatStatus.Booked)));

        var response = await HoldAsync(second, showtimeId, free, booked, held);

        var problem = await AssertProblemAsync(response, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
        Assert.True(problem.GetProperty("retryable").GetBoolean());
        Assert.Equal(
            new[] { held, booked }.Order(),
            problem.GetProperty("unavailableSeatIds").EnumerateArray().Select(e => e.GetInt32()));
        var freeSeat = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.SingleAsync(s => s.ShowtimeId == showtimeId && s.SeatId == free));
        Assert.Equal(SeatStatus.Available, freeSeat.Status);
        Assert.Null(freeSeat.BookingId);
        Assert.Null(freeSeat.HeldUntil);
        Assert.Equal(1, await factory.ExecuteDbAsync(db => db.Bookings.CountAsync()));
        Assert.Equal(1, await factory.ExecuteDbAsync(db => db.BookingSeats.CountAsync()));
    }

    [Fact]
    public async Task Hold_takes_over_an_expired_hold_and_the_old_booking_reads_expired()
    {
        using var factory = new CinemaApiFactory();
        var first = await AuthHelper.CreateCustomerClientAsync(factory);
        var second = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);
        var oldId = (await ReadJsonAsync(await HoldAsync(first, showtimeId, ids))).GetProperty("id").GetGuid();
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await HoldAsync(second, showtimeId, ids);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var newId = (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
        var seat = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.SingleAsync(s => s.ShowtimeId == showtimeId && s.SeatId == ids[0]));
        Assert.Equal(newId, seat.BookingId);
        var old = await first.GetFromJsonAsync<JsonElement>($"{BookingsUrl}/{oldId}");
        Assert.Equal("Expired", old.GetProperty("status").GetString());
        Assert.Equal(1, old.GetProperty("seats").GetArrayLength());
    }

    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    public async Task Hold_for_a_started_showtime_returns_showtime_closed(int minutesLater)
    {
        using var factory = new CinemaApiFactory();
        var showtimeId = (await TestData.CreateShowtimeAsync(
            factory, factory.Clock.GetUtcNow().UtcDateTime.AddHours(1))).Id;
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);
        factory.Clock.Advance(TimeSpan.FromMinutes(minutesLater));
        // Signed in after the clock moved, so that the token has not expired.
        var client = await AuthHelper.CreateCustomerClientAsync(factory);

        var response = await HoldAsync(client, showtimeId, ids);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "SHOWTIME_CLOSED");
        await AssertNothingHeldAsync(factory, showtimeId);
    }

    [Fact]
    public async Task Hold_for_an_unknown_showtime_returns_not_found()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);

        var response = await HoldAsync(client, 999_999, 1);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Hold_without_signing_in_returns_unauthorized()
    {
        using var factory = new CinemaApiFactory();
        var showtimeId = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);

        var response = await HoldAsync(factory.CreateClient(), showtimeId, ids);

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await AssertNothingHeldAsync(factory, showtimeId);
    }

    // Far enough from the seeded showtimes, which cover the next three days.
    private static async Task<int> ShowtimeAsync(CinemaApiFactory factory) =>
        (await TestData.CreateShowtimeAsync(factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(5))).Id;

    private static Task<HttpResponseMessage> HoldAsync(HttpClient client, int showtimeId, params int[] seatIds) =>
        client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds });

    private static async Task AssertNothingHeldAsync(CinemaApiFactory factory, int showtimeId)
    {
        Assert.False(await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .AnyAsync(s => s.ShowtimeId == showtimeId && s.Status != SeatStatus.Available)));
        Assert.Equal(0, await factory.ExecuteDbAsync(db => db.Bookings.CountAsync()));
    }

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
