using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Bookings;

public sealed class BookingReadTests
{
    private const string BookingsUrl = "/api/bookings";
    private const string MineUrl = "/api/bookings/mine";

    [Fact]
    public async Task Get_returns_the_owners_booking_with_its_seats_and_effective_status()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 2);
        var id = await HoldAsync(client, showtime.Id, ids[1], ids[0]);
        var (movieTitle, auditoriumName) = await factory.ExecuteDbAsync(async db =>
        {
            var names = await db.Showtimes
                .Where(s => s.Id == showtime.Id)
                .Select(s => new { s.Movie.Title, s.Auditorium.Name })
                .SingleAsync();
            return (names.Title, names.Name);
        });

        var response = await client.GetAsync($"{BookingsUrl}/{id}");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, body.GetProperty("id").GetGuid());
        Assert.Equal(movieTitle, body.GetProperty("movieTitle").GetString());
        Assert.Equal(auditoriumName, body.GetProperty("auditoriumName").GetString());
        Assert.Equal(showtime.StartsAt, body.GetProperty("startsAt").GetDateTime());
        Assert.EndsWith("Z", body.GetProperty("expiresAt").GetString());
        Assert.Equal("Pending", body.GetProperty("status").GetString());
        Assert.Equal(180_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("paidAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("refundStatus").ValueKind);
        Assert.Equal(
            [(ids[0], "A", 1), (ids[1], "A", 2)],
            body.GetProperty("seats").EnumerateArray().Select(s => (
                s.GetProperty("seatId").GetInt32(),
                s.GetProperty("row").GetString()!,
                s.GetProperty("number").GetInt32())));

        factory.Clock.Advance(TimeSpan.FromMinutes(11));
        var later = await client.GetFromJsonAsync<JsonElement>($"{BookingsUrl}/{id}");

        Assert.Equal("Expired", later.GetProperty("status").GetString());
    }

    // Payments are listed oldest first; each one is a minute later than the one before.
    [Theory]
    // A parallel payment that lost was refunded after the winning one: the booking itself owes nothing.
    [InlineData(BookingStatus.Paid, new[] { PaymentStatus.Succeeded, PaymentStatus.Refunded }, null)]
    // The charge of a hold that lapsed was given back while the booking stayed open.
    [InlineData(BookingStatus.Pending, new[] { PaymentStatus.Declined, PaymentStatus.Refunded }, null)]
    // A refund still owed outweighs one already made, whichever is newer.
    [InlineData(BookingStatus.Cancelled, new[] { PaymentStatus.RefundPending, PaymentStatus.Refunded }, "Pending")]
    [InlineData(BookingStatus.Cancelled, new[] { PaymentStatus.Refunded, PaymentStatus.RefundPending }, "Pending")]
    [InlineData(BookingStatus.Cancelled, new[] { PaymentStatus.Declined, PaymentStatus.Refunded }, "Refunded")]
    [InlineData(BookingStatus.Cancelled, new[] { PaymentStatus.Declined }, null)]
    public async Task Get_reports_a_refund_status_only_for_a_cancelled_booking(
        BookingStatus status, PaymentStatus[] payments, string? expected)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 1);
        var id = await HoldAsync(client, showtime.Id, ids);
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        await factory.ExecuteDbAsync(async db =>
        {
            await db.Bookings
                .Where(b => b.Id == id)
                .ExecuteUpdateAsync(x => x.SetProperty(b => b.Status, status));
            db.Payments.AddRange(payments.Select((p, i) => NewPayment(id, p, now.AddMinutes(i))));
            await db.SaveChangesAsync();
        });

        var body = await client.GetFromJsonAsync<JsonElement>($"{BookingsUrl}/{id}");

        Assert.Equal(status.ToString(), body.GetProperty("status").GetString());
        Assert.Equal(expected, body.GetProperty("refundStatus").GetString());
    }

    [Fact]
    public async Task Get_hides_bookings_of_other_users_and_unknown_ids()
    {
        using var factory = new CinemaApiFactory();
        var owner = await AuthHelper.CreateCustomerClientAsync(factory);
        var other = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await ShowtimeAsync(factory);
        var ids = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 1);
        var id = await HoldAsync(owner, showtime.Id, ids);

        var foreign = await other.GetAsync($"{BookingsUrl}/{id}");
        var unknown = await owner.GetAsync($"{BookingsUrl}/{Guid.NewGuid()}");
        var anonymous = await factory.CreateClient().GetAsync($"{BookingsUrl}/{id}");

        await AssertProblemAsync(foreign, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Mine_pages_only_the_callers_bookings_newest_first()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var other = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await ShowtimeAsync(factory);
        var seats = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 5);
        var oldest = await HoldAsync(client, showtime.Id, seats[0], seats[1]);
        factory.Clock.Advance(TimeSpan.FromMinutes(6));
        var middle = await HoldAsync(client, showtime.Id, seats[2]);
        factory.Clock.Advance(TimeSpan.FromMinutes(6));
        var newest = await HoldAsync(client, showtime.Id, seats[3]);
        await HoldAsync(other, showtime.Id, seats[4]);

        var firstPage = await client.GetFromJsonAsync<JsonElement>($"{MineUrl}?pageSize=2");
        var secondPage = await client.GetFromJsonAsync<JsonElement>($"{MineUrl}?page=2&pageSize=2");

        Assert.Equal(1, firstPage.GetProperty("page").GetInt32());
        Assert.Equal(2, firstPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, firstPage.GetProperty("totalCount").GetInt32());
        Assert.Equal([newest, middle], Ids(firstPage));
        Assert.Equal([oldest], Ids(secondPage));

        // Held 12 minutes ago, so its 10 minute hold has run out.
        var last = secondPage.GetProperty("items")[0];
        Assert.Equal("Expired", last.GetProperty("status").GetString());
        Assert.Equal("Pending", firstPage.GetProperty("items")[0].GetProperty("status").GetString());
        Assert.Equal(2, last.GetProperty("seatCount").GetInt32());
        Assert.Equal(180_000, last.GetProperty("totalVnd").GetInt64());
        Assert.Equal(showtime.StartsAt, last.GetProperty("startsAt").GetDateTime());
        Assert.False(string.IsNullOrEmpty(last.GetProperty("movieTitle").GetString()));
    }

    [Fact]
    public async Task Mine_rejects_invalid_paging_and_anonymous_callers()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);

        var tooLarge = await client.GetAsync($"{MineUrl}?pageSize=51");
        var anonymous = await factory.CreateClient().GetAsync(MineUrl);

        await AssertProblemAsync(tooLarge, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    private static Task<Showtime> ShowtimeAsync(CinemaApiFactory factory) =>
        TestData.CreateShowtimeAsync(factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(5));

    private static async Task<Guid> HoldAsync(HttpClient client, int showtimeId, params int[] seatIds)
    {
        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Payment NewPayment(Guid bookingId, PaymentStatus status, DateTime createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            BookingId = bookingId,
            AmountVnd = 90_000,
            Status = status,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };

    private static Guid[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(b => b.GetProperty("id").GetGuid()).ToArray();

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }
}
