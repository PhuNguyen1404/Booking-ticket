using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Admin;

public sealed class AdminDashboardTests
{
    private const string SalesUrl = "/api/admin/dashboard/movie-sales";

    private static readonly DateTime From = new(2029, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2029, 12, 11, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Report_counts_only_bookings_paid_inside_the_range()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movies = await MovieIdsAsync(factory, 2);
        var combo = await FirstComboIdAsync(factory);
        var inside = From.AddDays(1);

        // The start belongs to the range, the end does not.
        await AddBookingAsync(factory, movies[0], From, [90_000, 120_000], combo: (combo, 2, 50_000));
        await AddBookingAsync(factory, movies[0], To.AddSeconds(-1), [100_000], combo: (combo, 3, 40_000));
        await AddBookingAsync(factory, movies[0], From.AddSeconds(-1), [500_000], combo: (combo, 1, 900_000));
        await AddBookingAsync(factory, movies[0], To, [500_000], combo: (combo, 1, 900_000));
        foreach (var status in new[] { BookingStatus.Pending, BookingStatus.Cancelled, BookingStatus.Expired })
        {
            // A PaidAt inside the range, so that only the status can exclude them.
            await AddBookingAsync(factory, movies[0], inside, [500_000], status, (combo, 1, 900_000));
            await AddBookingAsync(factory, movies[1], inside, [500_000], status);
        }

        var report = await ReportAsync(client, From, To);

        Assert.Equal((3, 2, 310_000L, 220_000L), Totals(report));
        var movie = Assert.Single(report.GetProperty("movies").EnumerateArray());
        Assert.Equal(movies[0], movie.GetProperty("movieId").GetInt32());
        Assert.Equal(await TitleAsync(factory, movies[0]), movie.GetProperty("title").GetString());
        Assert.True(movie.GetProperty("isActive").GetBoolean());
        Assert.Equal((3, 2, 310_000L, 220_000L), Totals(movie));
    }

    [Fact]
    public async Task Movies_are_ordered_by_tickets_then_ticket_revenue_then_id()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movies = await MovieIdsAsync(factory, 4);
        var paidAt = From.AddDays(1);

        await AddBookingAsync(factory, movies[0], paidAt, [90_000]);
        await AddBookingAsync(factory, movies[1], paidAt, [90_000]);
        await AddBookingAsync(factory, movies[2], paidAt, [100_000]);
        await AddBookingAsync(factory, movies[3], paidAt, [10_000, 10_000]);

        var report = await ReportAsync(client, From, To);

        Assert.Equal([movies[3], movies[2], movies[0], movies[1]], MovieIds(report));
    }

    [Fact]
    public async Task List_stops_at_one_hundred_movies_while_totals_cover_all()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movies = await factory.ExecuteDbAsync(async db =>
        {
            var added = Enumerable.Range(1, 101)
                .Select(i => new Movie
                {
                    Title = $"Report movie {i}",
                    Genre = "Drama",
                    DurationMinutes = 100,
                    AgeRating = "P",
                    CreatedAt = factory.Clock.GetUtcNow().UtcDateTime,
                })
                .ToList();
            db.Movies.AddRange(added);
            await db.SaveChangesAsync();

            return added.Select(m => m.Id).Order().ToList();
        });
        var combo = await FirstComboIdAsync(factory);
        foreach (var movie in movies)
        {
            await AddBookingAsync(factory, movie, From.AddDays(1), [90_000], combo: (combo, 1, 10_000));
        }

        var report = await ReportAsync(client, From, To);

        // All tie, so the highest id is the one left out.
        Assert.Equal(movies.Take(100), MovieIds(report));
        Assert.Equal((101, 101, 9_090_000L, 1_010_000L), Totals(report));
    }

    [Fact]
    public async Task Report_without_a_range_covers_the_thirty_days_before_now()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movie = (await MovieIdsAsync(factory, 1))[0];
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        await AddBookingAsync(factory, movie, now.AddDays(-30), [90_000]);
        await AddBookingAsync(factory, movie, now.AddDays(-30).AddSeconds(-1), [90_000]);
        await AddBookingAsync(factory, movie, now.AddSeconds(-1), [90_000]);
        await AddBookingAsync(factory, movie, now, [90_000]);

        var report = await client.GetFromJsonAsync<JsonElement>(SalesUrl);

        AssertRange(report, now.AddDays(-30), now);
        Assert.Equal((2, 2, 180_000L, 0L), Totals(report));
    }

    [Fact]
    public async Task A_single_bound_fills_in_the_other_one()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        var onlyFrom = await client.GetFromJsonAsync<JsonElement>($"{SalesUrl}?from={Iso(From)}");
        var onlyTo = await client.GetFromJsonAsync<JsonElement>($"{SalesUrl}?to={Iso(To)}");

        AssertRange(onlyFrom, From, now);
        AssertRange(onlyTo, To.AddDays(-30), To);
        Assert.Equal((0, 0, 0L, 0L), Totals(onlyTo));
        Assert.Empty(onlyTo.GetProperty("movies").EnumerateArray());
    }

    [Fact]
    public async Task Bounds_with_an_offset_are_applied_and_returned_in_utc()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movie = (await MovieIdsAsync(factory, 1))[0];
        await AddBookingAsync(factory, movie, From.AddHours(-7), [90_000]);
        await AddBookingAsync(factory, movie, To.AddHours(-7), [120_000]);

        var report = await client.GetFromJsonAsync<JsonElement>(
            $"{SalesUrl}?from={Escape("2029-12-01T00:00:00+07:00")}&to={Escape("2029-12-11T00:00:00+07:00")}");

        AssertRange(report, From.AddHours(-7), To.AddHours(-7));
        Assert.Equal((1, 1, 90_000L, 0L), Totals(report));
    }

    [Theory]
    [InlineData("from=2029-12-01T00:00:00Z&to=2029-12-01T00:00:00Z", "from")]
    [InlineData("from=2029-12-02T00:00:00Z&to=2029-12-01T00:00:00Z", "from")]
    // Later than now, which is the default end.
    [InlineData("from=2030-02-01T00:00:00Z", "from")]
    [InlineData("to=0001-01-01T00:00:00Z", "from")]
    [InlineData("from=2028-01-01T00:00:00Z&to=2029-01-01T00:00:01Z", "to")]
    [InlineData("from=2028-01-01T00:00:00Z", "to")]
    public async Task Invalid_range_is_rejected_on_the_field(string query, string field)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.GetAsync($"{SalesUrl}?{query}");

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(field).EnumerateArray());
    }

    [Theory]
    // 2028 is a leap year: exactly 366 days.
    [InlineData("from=2028-01-01T00:00:00Z&to=2029-01-01T00:00:00Z")]
    [InlineData("to=0001-01-10T00:00:00Z")]
    public async Task Range_at_the_limit_is_accepted(string query)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.GetAsync($"{SalesUrl}?{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Hidden_movie_stays_in_the_report_as_inactive()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var movie = (await MovieIdsAsync(factory, 1))[0];
        await AddBookingAsync(factory, movie, From.AddDays(1), [90_000]);
        await factory.ExecuteDbAsync(db => db.Movies
            .Where(m => m.Id == movie)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.IsActive, false)));

        var report = await ReportAsync(client, From, To);

        var row = Assert.Single(report.GetProperty("movies").EnumerateArray());
        Assert.Equal(movie, row.GetProperty("movieId").GetInt32());
        Assert.False(row.GetProperty("isActive").GetBoolean());
        Assert.Equal((1, 1, 90_000L, 0L), Totals(row));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(true, HttpStatusCode.Forbidden, "FORBIDDEN")]
    public async Task Report_rejects_callers_who_are_not_admins(bool signedIn, HttpStatusCode status, string code)
    {
        using var factory = new CinemaApiFactory();
        var client = signedIn
            ? await AuthHelper.CreateCustomerClientAsync(factory)
            : factory.CreateClient();

        var response = await client.GetAsync(SalesUrl);

        await AssertProblemAsync(response, status, code);
    }

    [Fact]
    public async Task Combo_paid_with_the_ticket_shows_up_as_combo_revenue_of_the_movie()
    {
        using var factory = new CinemaApiFactory();
        var admin = await AuthHelper.CreateAdminClientAsync(factory);
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var created = await admin.PostAsJsonAsync(
            "/api/admin/combos", new { name = "Report combo", priceVnd = 55_000 });
        created.EnsureSuccessStatusCode();
        var comboId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var showtime = await TestData.CreateShowtimeAsync(factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(5));
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 2);
        var held = await customer.PostAsJsonAsync("/api/bookings", new { showtimeId = showtime.Id, seatIds });
        held.EnsureSuccessStatusCode();
        var bookingId = (await held.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var paid = await customer.PostAsJsonAsync(
            $"/api/bookings/{bookingId}/pay",
            new { simulateOutcome = "Success", combos = new[] { new { comboId, quantity = 2 } } });
        paid.EnsureSuccessStatusCode();
        // The end of the range is exclusive, so the report is read after the moment of payment.
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var report = await admin.GetFromJsonAsync<JsonElement>(SalesUrl);

        var row = Assert.Single(report.GetProperty("movies").EnumerateArray());
        Assert.Equal(showtime.MovieId, row.GetProperty("movieId").GetInt32());
        Assert.Equal((2, 1, 180_000L, 110_000L), Totals(row));
        Assert.Equal((2, 1, 180_000L, 110_000L), Totals(report));
    }

    // A booking with one seat per price, written directly so that the test controls when it was paid.
    private static Task AddBookingAsync(
        CinemaApiFactory factory,
        int movieId,
        DateTime paidAt,
        long[] seatPrices,
        BookingStatus status = BookingStatus.Paid,
        (int Id, int Quantity, long UnitPriceVnd)? combo = null) =>
        factory.ExecuteDbAsync(async db =>
        {
            var seats = await db.Seats
                .Where(s => s.AuditoriumId == 1)
                .OrderBy(s => s.Id)
                .Take(seatPrices.Length)
                .ToListAsync();
            var showtime = new Showtime
            {
                MovieId = movieId,
                AuditoriumId = 1,
                StartsAt = paidAt.AddDays(1),
                EndsAt = paidAt.AddDays(1).AddHours(2),
                BasePriceVnd = 90_000,
                CreatedAt = paidAt,
            };
            db.Showtimes.Add(showtime);
            await db.SaveChangesAsync();

            var booking = new Booking
            {
                Id = Guid.NewGuid(),
                UserId = (await db.Users.OrderBy(u => u.Id).FirstAsync()).Id,
                ShowtimeId = showtime.Id,
                Status = status,
                TotalVnd = seatPrices.Sum(),
                ExpiresAt = paidAt,
                CreatedAt = paidAt,
                UpdatedAt = paidAt,
                PaidAt = paidAt,
            };
            db.Bookings.Add(booking);
            db.BookingSeats.AddRange(seatPrices.Select((price, i) => new BookingSeat
            {
                BookingId = booking.Id,
                SeatId = seats[i].Id,
                ShowtimeId = showtime.Id,
                PriceVnd = price,
            }));
            if (combo is { } line)
            {
                db.BookingCombos.Add(new BookingCombo
                {
                    BookingId = booking.Id,
                    ComboId = line.Id,
                    Quantity = line.Quantity,
                    UnitPriceVnd = line.UnitPriceVnd,
                });
            }

            await db.SaveChangesAsync();
        });

    private static Task<int[]> MovieIdsAsync(CinemaApiFactory factory, int count) =>
        factory.ExecuteDbAsync(db => db.Movies.OrderBy(m => m.Id).Select(m => m.Id).Take(count).ToArrayAsync());

    private static Task<string> TitleAsync(CinemaApiFactory factory, int movieId) =>
        factory.ExecuteDbAsync(db => db.Movies.Where(m => m.Id == movieId).Select(m => m.Title).SingleAsync());

    private static Task<int> FirstComboIdAsync(CinemaApiFactory factory) =>
        factory.ExecuteDbAsync(db => db.Combos.OrderBy(c => c.Id).Select(c => c.Id).FirstAsync());

    private static string Escape(string value) => Uri.EscapeDataString(value);

    private static string Iso(DateTime utc) => Escape(utc.ToString("O"));

    private static Task<JsonElement> ReportAsync(HttpClient client, DateTime from, DateTime to) =>
        client.GetFromJsonAsync<JsonElement>($"{SalesUrl}?from={Iso(from)}&to={Iso(to)}");

    private static void AssertRange(JsonElement report, DateTime from, DateTime to)
    {
        Assert.EndsWith("Z", report.GetProperty("from").GetString());
        Assert.EndsWith("Z", report.GetProperty("to").GetString());
        Assert.Equal(from, report.GetProperty("from").GetDateTime());
        Assert.Equal(to, report.GetProperty("to").GetDateTime());
    }

    // Reads the figures of one movie row, or those under "totals" of a whole report.
    private static (int, int, long, long) Totals(JsonElement element)
    {
        var figures = element.TryGetProperty("totals", out var totals) ? totals : element;

        return (
            figures.GetProperty("tickets").GetInt32(),
            figures.GetProperty("bookings").GetInt32(),
            figures.GetProperty("ticketRevenueVnd").GetInt64(),
            figures.GetProperty("comboRevenueVnd").GetInt64());
    }

    private static int[] MovieIds(JsonElement report) =>
        [.. report.GetProperty("movies").EnumerateArray().Select(m => m.GetProperty("movieId").GetInt32())];

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());

        return problem;
    }
}
