using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Tests.Admin;

public sealed class AdminShowtimeManagementTests
{
    private const string ShowtimesUrl = "/api/admin/showtimes";
    private const string BookingsUrl = "/api/bookings";
    private const long NewPriceVnd = 100_000;

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(true, HttpStatusCode.Forbidden, "FORBIDDEN")]
    public async Task Management_endpoints_reject_callers_who_are_not_admins(
        bool signedIn, HttpStatusCode status, string code)
    {
        using var factory = new CinemaApiFactory();
        var client = signedIn
            ? await AuthHelper.CreateCustomerClientAsync(factory)
            : factory.CreateClient();
        var showtime = await CreateShowtimeAsync(factory);

        var list = await client.GetAsync(ShowtimesUrl);
        var update = await UpdateAsync(
            client, showtime.Id, showtime.MovieId, 2, Start(factory, days: 6), NewPriceVnd);
        var hide = await SetVisibilityAsync(client, showtime.Id, false);
        var delete = await client.DeleteAsync($"{ShowtimesUrl}/{showtime.Id}");

        await AssertProblemAsync(list, status, code);
        await AssertProblemAsync(update, status, code);
        await AssertProblemAsync(hide, status, code);
        await AssertProblemAsync(delete, status, code);
        await AssertUnchangedAsync(factory, showtime);
    }

    [Fact]
    public async Task List_filters_by_movie_includes_hidden_showtimes_and_orders_newest_first()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var earlier = await CreateShowtimeAsync(factory, days: 20);
        var later = await CreateShowtimeAsync(factory, days: 21);
        // Same start as the later one, in the other room: the higher id comes first.
        var laterTwin = await CreateShowtimeAsync(factory, days: 21, auditoriumId: 2);
        var otherMovieId = await factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.Id != earlier.MovieId).Select(m => m.Id).FirstAsync());
        var other = await CreateShowtimeAsync(factory, days: 30);
        await factory.ExecuteDbAsync(db => db.Showtimes
            .Where(s => s.Id == other.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.MovieId, otherMovieId)));
        (await SetVisibilityAsync(client, earlier.Id, false)).EnsureSuccessStatusCode();
        var expectedIds = await factory.ExecuteDbAsync(db => db.Showtimes
            .Where(s => s.MovieId == earlier.MovieId)
            .OrderByDescending(s => s.StartsAt)
            .ThenByDescending(s => s.Id)
            .Select(s => s.Id)
            .ToArrayAsync());
        var allCount = await factory.ExecuteDbAsync(db => db.Showtimes.CountAsync());

        var filtered = await ReadJsonAsync(
            await client.GetAsync($"{ShowtimesUrl}?movieId={earlier.MovieId}&pageSize=50"));
        var all = await ReadJsonAsync(await client.GetAsync(ShowtimesUrl));

        var ids = Ids(filtered);
        Assert.Equal(expectedIds, ids);
        Assert.Equal([laterTwin.Id, later.Id, earlier.Id], ids.Take(3));
        Assert.Equal(expectedIds.Length, filtered.GetProperty("totalCount").GetInt32());
        Assert.Equal(allCount, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(other.Id, Ids(all)[0]);
        Assert.Equal(20, all.GetProperty("pageSize").GetInt32());

        var hidden = filtered.GetProperty("items")[2];
        var movieTitle = await factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.Id == earlier.MovieId).Select(m => m.Title).SingleAsync());
        Assert.Equal(earlier.MovieId, hidden.GetProperty("movieId").GetInt32());
        Assert.Equal(movieTitle, hidden.GetProperty("movieTitle").GetString());
        Assert.Equal(1, hidden.GetProperty("auditoriumId").GetInt32());
        Assert.Equal("Phòng 1", hidden.GetProperty("auditoriumName").GetString());
        Assert.Equal(earlier.StartsAt, hidden.GetProperty("startsAt").GetDateTime());
        Assert.Equal(earlier.EndsAt, hidden.GetProperty("endsAt").GetDateTime());
        Assert.Equal(earlier.BasePriceVnd, hidden.GetProperty("basePriceVnd").GetInt64());
        Assert.False(hidden.GetProperty("isActive").GetBoolean());
        Assert.True(hidden.GetProperty("movieIsActive").GetBoolean());
        Assert.Equal(0, hidden.GetProperty("bookingCount").GetInt32());
        Assert.Equal(0, hidden.GetProperty("soldSeatCount").GetInt32());
    }

    [Fact]
    public async Task List_counts_all_bookings_but_only_paid_seats_and_reports_a_hidden_movie()
    {
        using var factory = new CinemaApiFactory();
        var admin = await AuthHelper.CreateAdminClientAsync(factory);
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory, days: 20);
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 5);
        var paid = await HoldAsync(customer, showtime.Id, seatIds[..2]);
        await PayAsync(customer, paid);
        var cancelled = await HoldAsync(customer, showtime.Id, seatIds[2..3]);
        await CancelAsync(customer, cancelled);
        await HoldAsync(customer, showtime.Id, seatIds[3..]);
        await factory.ExecuteDbAsync(db => db.Movies
            .Where(m => m.Id == showtime.MovieId)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.IsActive, false)));

        var body = await ReadJsonAsync(await admin.GetAsync($"{ShowtimesUrl}?movieId={showtime.MovieId}"));

        var item = body.GetProperty("items")[0];
        Assert.Equal(showtime.Id, item.GetProperty("id").GetInt32());
        Assert.Equal(3, item.GetProperty("bookingCount").GetInt32());
        Assert.Equal(2, item.GetProperty("soldSeatCount").GetInt32());
        Assert.True(item.GetProperty("isActive").GetBoolean());
        Assert.False(item.GetProperty("movieIsActive").GetBoolean());
    }

    [Fact]
    public async Task List_returns_the_requested_page()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        await CreateShowtimeAsync(factory, days: 21);
        var second = await CreateShowtimeAsync(factory, days: 20);

        var body = await ReadJsonAsync(await client.GetAsync($"{ShowtimesUrl}?page=2&pageSize=1"));

        Assert.Equal([second.Id], Ids(body));
        Assert.Equal(2, body.GetProperty("page").GetInt32());
        Assert.Equal(1, body.GetProperty("pageSize").GetInt32());
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=51", "pageSize")]
    public async Task List_with_invalid_paging_names_the_parameter(string query, string field)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);

        var response = await client.GetAsync($"{ShowtimesUrl}?{query}");

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Update_recomputes_the_end_time_and_regenerates_the_seats()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var movie = await factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.Id != showtime.MovieId).OrderBy(m => m.Id).FirstAsync());
        var startsAt = Start(factory, days: 8);

        var response = await UpdateAsync(client, showtime.Id, movie.Id, 2, startsAt, NewPriceVnd);
        var body = await ReadJsonAsync(response);

        var endsAt = startsAt.UtcDateTime.AddMinutes(movie.DurationMinutes + 15);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(showtime.Id, body.GetProperty("id").GetInt32());
        Assert.Equal(movie.Id, body.GetProperty("movieId").GetInt32());
        Assert.Equal(2, body.GetProperty("auditoriumId").GetInt32());
        Assert.Equal(startsAt.UtcDateTime, body.GetProperty("startsAt").GetDateTime());
        Assert.Equal(endsAt, body.GetProperty("endsAt").GetDateTime());
        Assert.Equal(NewPriceVnd, body.GetProperty("basePriceVnd").GetInt64());
        Assert.Equal(72, body.GetProperty("seatCount").GetInt32());

        var stored = await FindAsync(factory, showtime.Id);
        Assert.NotNull(stored);
        Assert.Equal(movie.Id, stored.MovieId);
        Assert.Equal(2, stored.AuditoriumId);
        Assert.Equal(startsAt.UtcDateTime, stored.StartsAt);
        Assert.Equal(endsAt, stored.EndsAt);
        Assert.Equal(NewPriceVnd, stored.BasePriceVnd);
        Assert.Equal(showtime.CreatedAt, stored.CreatedAt);

        var seats = await factory.ExecuteDbAsync(db => db.ShowtimeSeats
            .Where(s => s.ShowtimeId == showtime.Id)
            .Select(s => new { s.Status, s.PriceVnd, s.Seat.Type, s.Seat.AuditoriumId })
            .ToListAsync());
        Assert.Equal(72, seats.Count);
        Assert.All(seats, s => Assert.Equal(2, s.AuditoriumId));
        Assert.All(seats, s => Assert.Equal(SeatStatus.Available, s.Status));
        Assert.Contains(seats, s => s.Type == SeatType.Vip);
        Assert.All(seats, s => Assert.Equal(
            s.Type == SeatType.Vip ? NewPriceVnd + 20_000 : NewPriceVnd, s.PriceVnd));
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Paid)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task A_showtime_with_a_booking_in_any_status_cannot_be_updated_or_deleted(BookingStatus status)
    {
        using var factory = new CinemaApiFactory();
        var admin = await AuthHelper.CreateAdminClientAsync(factory);
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 1);
        var bookingId = await HoldAsync(customer, showtime.Id, seatIds);
        if (status == BookingStatus.Paid)
        {
            await PayAsync(customer, bookingId);
        }
        else if (status == BookingStatus.Cancelled)
        {
            await CancelAsync(customer, bookingId);
        }

        var update = await UpdateAsync(
            admin, showtime.Id, showtime.MovieId, 2, Start(factory, days: 8), NewPriceVnd);
        var delete = await admin.DeleteAsync($"{ShowtimesUrl}/{showtime.Id}");

        await AssertProblemAsync(update, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        await AssertProblemAsync(delete, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        await AssertUnchangedAsync(factory, showtime);
        Assert.Equal(status, await factory.ExecuteDbAsync(db =>
            db.Bookings.Where(b => b.Id == bookingId).Select(b => b.Status).SingleAsync()));
    }

    [Fact]
    public async Task A_foreign_key_that_blocks_the_delete_is_reported_as_in_use_and_keeps_the_seats()
    {
        using var factory = new CinemaApiFactory();
        var admin = await AuthHelper.CreateAdminClientAsync(factory);
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var booked = await CreateShowtimeAsync(factory);
        var target = await CreateShowtimeAsync(factory, days: 6);
        var seatIds = await TestData.SeatIdsAsync(factory, booked.Id, SeatType.Standard, 1);
        var bookingId = await HoldAsync(customer, booked.Id, seatIds);
        // A reference the booking check does not see, standing in for a booking that slips in after it.
        await factory.ExecuteDbAsync(db => db.BookingSeats
            .Where(s => s.BookingId == bookingId)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.ShowtimeId, target.Id)));

        var response = await admin.DeleteAsync($"{ShowtimesUrl}/{target.Id}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "RESOURCE_IN_USE");
        await AssertUnchangedAsync(factory, target);
    }

    [Fact]
    public async Task Update_ignores_the_showtime_itself_when_checking_for_overlap()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var startsAt = Start(factory, days: 5).AddMinutes(10);

        var response = await UpdateAsync(client, showtime.Id, showtime.MovieId, 1, startsAt, NewPriceVnd);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(startsAt.UtcDateTime, (await FindAsync(factory, showtime.Id))!.StartsAt);
        Assert.Equal(80, await SeatCountAsync(factory, showtime.Id));
    }

    [Fact]
    public async Task Update_onto_another_showtime_returns_showtime_overlap()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        await CreateShowtimeAsync(factory, days: 6);

        var response = await UpdateAsync(
            client, showtime.Id, showtime.MovieId, 1, Start(factory, days: 6).AddMinutes(10), NewPriceVnd);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "SHOWTIME_OVERLAP");
        await AssertUnchangedAsync(factory, showtime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public async Task Update_not_starting_in_the_future_names_starts_at(int minutesFromNow)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);

        var response = await UpdateAsync(
            client,
            showtime.Id,
            showtime.MovieId,
            1,
            factory.Clock.GetUtcNow().AddMinutes(minutesFromNow),
            NewPriceVnd);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("startsAt", out _));
        await AssertUnchangedAsync(factory, showtime);
    }

    [Fact]
    public async Task Update_with_a_price_out_of_range_names_base_price()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);

        var response = await UpdateAsync(
            client, showtime.Id, showtime.MovieId, 1, Start(factory, days: 8), 9_999);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.GetProperty("errors").TryGetProperty("basePriceVnd", out _));
        await AssertUnchangedAsync(factory, showtime);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Update_to_an_unknown_movie_or_auditorium_returns_not_found(
        bool unknownMovie, bool unknownAuditorium)
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);

        var response = await UpdateAsync(
            client,
            showtime.Id,
            unknownMovie ? 999_999 : showtime.MovieId,
            unknownAuditorium ? 999_999 : 1,
            Start(factory, days: 8),
            NewPriceVnd);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertUnchangedAsync(factory, showtime);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_and_update_take_the_duration_the_movie_has_when_the_showtime_is_written(bool update)
    {
        using var factory = new CinemaApiFactory();
        var hook = new BeforeTransactionHook();
        factory.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(hook)));
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var duration = await factory.ExecuteDbAsync(db =>
            db.Movies.Where(m => m.Id == showtime.MovieId).Select(m => m.DurationMinutes).SingleAsync());
        var startsAt = Start(factory, days: 8);
        // The duration changes after the checks and before the transaction that writes the showtime.
        hook.Arm(() => factory.ExecuteDbAsync(db => db.Movies
            .Where(m => m.Id == showtime.MovieId)
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.DurationMinutes, duration + 30))));

        var response = update
            ? await UpdateAsync(client, showtime.Id, showtime.MovieId, 1, startsAt, NewPriceVnd)
            : await client.PostAsJsonAsync(ShowtimesUrl, new
            {
                movieId = showtime.MovieId,
                auditoriumId = 2,
                startsAt,
                basePriceVnd = NewPriceVnd,
            });
        var body = await ReadJsonAsync(response);

        Assert.True(hook.Fired);
        Assert.True(response.IsSuccessStatusCode, body.ToString());
        var endsAt = startsAt.UtcDateTime.AddMinutes(duration + 30 + 15);
        Assert.Equal(endsAt, body.GetProperty("endsAt").GetDateTime());
        Assert.Equal(endsAt, (await FindAsync(factory, body.GetProperty("id").GetInt32()))!.EndsAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_and_update_for_a_movie_deleted_after_the_checks_return_not_found(bool update)
    {
        using var factory = new CinemaApiFactory();
        var hook = new BeforeTransactionHook();
        factory.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(hook)));
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var movieId = await factory.ExecuteDbAsync(async db =>
        {
            var movie = new Movie
            {
                Title = "Short-lived",
                Genre = "Drama",
                DurationMinutes = 90,
                AgeRating = "P",
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime,
            };
            db.Movies.Add(movie);
            await db.SaveChangesAsync();
            return movie.Id;
        });
        var showtimeCount = await factory.ExecuteDbAsync(db => db.Showtimes.CountAsync());
        hook.Arm(() => factory.ExecuteDbAsync(db => db.Movies.Where(m => m.Id == movieId).ExecuteDeleteAsync()));

        var response = update
            ? await UpdateAsync(client, showtime.Id, movieId, 1, Start(factory, days: 8), NewPriceVnd)
            : await client.PostAsJsonAsync(ShowtimesUrl, new
            {
                movieId,
                auditoriumId = 2,
                startsAt = Start(factory, days: 8),
                basePriceVnd = NewPriceVnd,
            });

        Assert.True(hook.Fired);
        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertUnchangedAsync(factory, showtime);
        Assert.Equal(showtimeCount, await factory.ExecuteDbAsync(db => db.Showtimes.CountAsync()));
    }

    [Fact]
    public async Task Changing_an_unknown_showtime_returns_not_found()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);

        var update = await UpdateAsync(
            client, 999_999, showtime.MovieId, 1, Start(factory, days: 8), NewPriceVnd);
        var hide = await SetVisibilityAsync(client, 999_999, false);
        var delete = await client.DeleteAsync($"{ShowtimesUrl}/999999");

        await AssertProblemAsync(update, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(hide, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(delete, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Delete_removes_the_showtime_and_only_its_seats()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var kept = await CreateShowtimeAsync(factory, days: 6);

        var response = await client.DeleteAsync($"{ShowtimesUrl}/{showtime.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await FindAsync(factory, showtime.Id));
        Assert.Equal(0, await SeatCountAsync(factory, showtime.Id));
        await AssertUnchangedAsync(factory, kept);
    }

    [Fact]
    public async Task Visibility_removes_the_showtime_from_the_public_list_but_not_from_the_admin_list()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);
        var publicUrl = $"/api/movies/{showtime.MovieId}/showtimes";

        var hide = await SetVisibilityAsync(client, showtime.Id, false);
        var hiddenPublic = await ReadJsonAsync(await client.GetAsync(publicUrl));
        var hiddenAdmin = await ReadJsonAsync(
            await client.GetAsync($"{ShowtimesUrl}?movieId={showtime.MovieId}&pageSize=50"));
        var show = await SetVisibilityAsync(client, showtime.Id, true);
        var shownPublic = await ReadJsonAsync(await client.GetAsync(publicUrl));

        Assert.Equal(HttpStatusCode.NoContent, hide.StatusCode);
        Assert.DoesNotContain(showtime.Id, hiddenPublic.EnumerateArray().Select(s => s.GetProperty("id").GetInt32()));
        Assert.Contains(showtime.Id, Ids(hiddenAdmin));
        Assert.Equal(HttpStatusCode.NoContent, show.StatusCode);
        Assert.Contains(showtime.Id, shownPublic.EnumerateArray().Select(s => s.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task Visibility_without_the_flag_is_rejected_and_keeps_the_showtime_visible()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateAdminClientAsync(factory);
        var showtime = await CreateShowtimeAsync(factory);

        var response = await client.PutAsJsonAsync($"{ShowtimesUrl}/{showtime.Id}/visibility", new { });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True((await FindAsync(factory, showtime.Id))!.IsActive);
    }

    // Far enough from the seeded showtimes, which cover the next three days.
    private static DateTimeOffset Start(CinemaApiFactory factory, int days) =>
        factory.Clock.GetUtcNow().AddDays(days);

    private static Task<Showtime> CreateShowtimeAsync(
        CinemaApiFactory factory, int days = 5, int auditoriumId = 1) =>
        TestData.CreateShowtimeAsync(factory, Start(factory, days).UtcDateTime, auditoriumId);

    private static Task<HttpResponseMessage> UpdateAsync(
        HttpClient client,
        int id,
        int movieId,
        int auditoriumId,
        DateTimeOffset startsAt,
        long basePriceVnd) =>
        client.PutAsJsonAsync($"{ShowtimesUrl}/{id}", new { movieId, auditoriumId, startsAt, basePriceVnd });

    private static Task<HttpResponseMessage> SetVisibilityAsync(HttpClient client, int id, bool isActive) =>
        client.PutAsJsonAsync($"{ShowtimesUrl}/{id}/visibility", new { isActive });

    private static async Task<Guid> HoldAsync(HttpClient client, int showtimeId, int[] seatIds)
    {
        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();

        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task PayAsync(HttpClient client, Guid bookingId) =>
        (await client.PostAsJsonAsync($"{BookingsUrl}/{bookingId}/pay", new { })).EnsureSuccessStatusCode();

    private static async Task CancelAsync(HttpClient client, Guid bookingId) =>
        (await client.PostAsync($"{BookingsUrl}/{bookingId}/cancel", null)).EnsureSuccessStatusCode();

    private static Task<Showtime?> FindAsync(CinemaApiFactory factory, int id) =>
        factory.ExecuteDbAsync(db => db.Showtimes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id));

    private static Task<int> SeatCountAsync(CinemaApiFactory factory, int showtimeId) =>
        factory.ExecuteDbAsync(db => db.ShowtimeSeats.CountAsync(s => s.ShowtimeId == showtimeId));

    /// <summary>The showtime is as <see cref="CreateShowtimeAsync"/> left it, with its 80 seats of room 1.</summary>
    private static async Task AssertUnchangedAsync(CinemaApiFactory factory, Showtime expected)
    {
        var stored = await FindAsync(factory, expected.Id);

        Assert.NotNull(stored);
        Assert.Equal(expected.MovieId, stored.MovieId);
        Assert.Equal(expected.AuditoriumId, stored.AuditoriumId);
        Assert.Equal(expected.StartsAt, stored.StartsAt);
        Assert.Equal(expected.EndsAt, stored.EndsAt);
        Assert.Equal(expected.BasePriceVnd, stored.BasePriceVnd);
        Assert.True(stored.IsActive);
        Assert.Equal(80, await SeatCountAsync(factory, expected.Id));
    }

    private static int[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToArray();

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

    /// <summary>Runs an action once, just before the next transaction begins.</summary>
    private sealed class BeforeTransactionHook : DbTransactionInterceptor
    {
        private Func<Task>? _action;

        public bool Fired { get; private set; }

        public void Arm(Func<Task> action) => _action = action;

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            // Taken first, so that a transaction the action itself starts does not run it again.
            var action = Interlocked.Exchange(ref _action, null);
            if (action is not null)
            {
                await action();
                Fired = true;
            }

            return result;
        }
    }
}
