using System.Net;
using System.Text.Json;

using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Api;

public sealed class SeatMapEndpointsTests
{
    [Fact]
    public async Task Seat_map_lists_every_seat_in_row_then_number_order_with_effective_status()
    {
        using var factory = new CinemaApiFactory();
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var showtime = await TestData.CreateShowtimeAsync(factory, now.AddDays(2));
        var seatCount = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.CountAsync(s => s.ShowtimeId == showtime.Id));

        var seatIds = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.Where(s => s.ShowtimeId == showtime.Id)
                .OrderBy(s => s.SeatId).Select(s => s.SeatId).Take(3).ToArrayAsync());
        await factory.ExecuteDbAsync(async db =>
        {
            var target = await db.ShowtimeSeats
                .Where(s => s.ShowtimeId == showtime.Id && seatIds.Contains(s.SeatId))
                .OrderBy(s => s.SeatId)
                .ToListAsync();
            target[0].Status = SeatStatus.Booked;
            target[1].Status = SeatStatus.Held;
            target[1].HeldUntil = now.AddMinutes(5);
            target[2].Status = SeatStatus.Held;
            target[2].HeldUntil = now.AddMinutes(-1);
            await db.SaveChangesAsync();
        });

        var response = await factory.CreateClient().GetAsync($"/api/showtimes/{showtime.Id}/seats");
        var body = await response.Content.ReadAsStringAsync();
        var map = Parse(body);
        var seats = map.GetProperty("seats").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(showtime.Id, map.GetProperty("showtimeId").GetInt32());
        Assert.Equal(seatCount, seats.Count);

        var order = seats.Select(s => (Row: s.GetProperty("row").GetString()!, Number: s.GetProperty("number").GetInt32()))
            .ToList();
        Assert.Equal(order.OrderBy(o => o.Row, StringComparer.Ordinal).ThenBy(o => o.Number), order);

        Assert.Equal("Booked", StatusOf(seats, seatIds[0]));
        Assert.Equal("Held", StatusOf(seats, seatIds[1]));
        Assert.Equal("Available", StatusOf(seats, seatIds[2]));

        Assert.DoesNotContain("bookingId", body);
    }

    [Fact]
    public async Task Seat_map_of_an_unknown_showtime_returns_not_found()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/showtimes/999999/seats");
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", problem.GetProperty("code").GetString());
        Assert.False(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    private static string? StatusOf(List<JsonElement> seats, int seatId) =>
        seats.Single(s => s.GetProperty("seatId").GetInt32() == seatId).GetProperty("status").GetString();

    private static JsonElement Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }
}
