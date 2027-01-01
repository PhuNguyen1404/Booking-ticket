using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Application.Bookings;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Tests.Bookings;

public sealed class BookingExpiryTests
{
    [Fact]
    public async Task ExpireOverdue_expires_old_bookings_and_frees_only_overdue_holds()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtime = await TestData.CreateShowtimeAsync(
            factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(1));
        var seats = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 3);
        var x = await HoldAsync(client, showtime.Id, seats[0], seats[1]);
        var y = await HoldAsync(client, showtime.Id, seats[2]);
        factory.Clock.Advance(TimeSpan.FromMinutes(11));
        var z = await HoldAsync(client, showtime.Id, seats[2]);

        var first = await ExpireAsync(factory);
        var second = await ExpireAsync(factory);

        Assert.Equal(2, first);
        Assert.Equal(0, second);

        var statuses = await factory.ExecuteDbAsync(db => db.Bookings.ToDictionaryAsync(b => b.Id, b => b.Status));
        Assert.Equal(BookingStatus.Expired, statuses[x]);
        Assert.Equal(BookingStatus.Expired, statuses[y]);
        Assert.Equal(BookingStatus.Pending, statuses[z]);

        var rows = await factory.ExecuteDbAsync(db => db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.ShowtimeId == showtime.Id && seats.Contains(s.SeatId))
            .ToDictionaryAsync(s => s.SeatId));
        Assert.All([rows[seats[0]], rows[seats[1]]], seat =>
        {
            Assert.Equal(SeatStatus.Available, seat.Status);
            Assert.Null(seat.BookingId);
            Assert.Null(seat.HeldUntil);
        });
        Assert.Equal(SeatStatus.Held, rows[seats[2]].Status);
        Assert.Equal(z, rows[seats[2]].BookingId);
        Assert.NotNull(rows[seats[2]].HeldUntil);
    }

    private static async Task<int> ExpireAsync(CinemaApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IBookingExpiryService>()
            .ExpireOverdueAsync(CancellationToken.None);
    }

    private static async Task<Guid> HoldAsync(HttpClient client, int showtimeId, params int[] seatIds)
    {
        var response = await client.PostAsJsonAsync("/api/bookings", new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("id").GetGuid();
    }
}
