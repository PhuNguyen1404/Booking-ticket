using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Bookings;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CinemaBooking.Tests.Bookings;

public sealed class CancelBookingTests
{
    private const string BookingsUrl = "/api/bookings";
    private const string ProviderReference = "FAKE-paid";

    [Fact]
    public async Task Cancelling_a_held_booking_frees_its_seats()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, showtimeId, seatIds) = await HoldAsync(factory, client, TimeSpan.FromDays(1));

        var response = await CancelAsync(client, id);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, body.GetProperty("cancelledAt").GetDateTime());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("refundStatus").ValueKind);
        await AssertSeatsFreeAsync(factory, showtimeId, seatIds);
        Assert.Equal(0, gateway.RefundCount);
    }

    [Theory]
    [InlineData(120)]
    [InlineData(30)]
    public async Task Cancelling_a_paid_booking_before_the_cutoff_refunds_it(int minutesBeforeStart)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = new ConcurrentQueue<(string Reference, long AmountVnd)>();
        gateway.OnRefund = (reference, amount, _) =>
        {
            refunds.Enqueue((reference, amount));
            return Task.FromResult(new PaymentResult(true, reference, null));
        };
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, showtimeId, seatIds) = await PaidAsync(factory, client, TimeSpan.FromMinutes(minutesBeforeStart));

        var response = await CancelAsync(client, id);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal("Refunded", body.GetProperty("refundStatus").GetString());
        await AssertSeatsFreeAsync(factory, showtimeId, seatIds);
        Assert.Equal(PaymentStatus.Refunded, await PaymentStatusAsync(factory, id));
        Assert.Equal(1, gateway.RefundCount);
        Assert.Equal([(ProviderReference, 180_000L)], refunds);
    }

    [Fact]
    public async Task Cancelling_a_paid_booking_after_the_cutoff_changes_nothing()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, showtimeId, seatIds) = await PaidAsync(factory, client, TimeSpan.FromMinutes(29));

        var response = await CancelAsync(client, id);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "CANCEL_WINDOW_CLOSED");
        var booking = await BookingAsync(factory, id);
        Assert.Equal(BookingStatus.Paid, booking.Status);
        Assert.Null(booking.CancelledAt);
        Assert.All(await SeatsAsync(factory, showtimeId, seatIds), seat =>
        {
            Assert.Equal(SeatStatus.Booked, seat.Status);
            Assert.Equal(id, seat.BookingId);
        });
        Assert.Equal(PaymentStatus.Succeeded, await PaymentStatusAsync(factory, id));
        Assert.Equal(0, gateway.RefundCount);
    }

    [Fact]
    public async Task Cancelling_twice_returns_the_cancelled_booking_and_refunds_once()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await PaidAsync(factory, client, TimeSpan.FromHours(2));

        var first = await CancelAsync(client, id);
        var second = await CancelAsync(client, id);
        var body = await second.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal(1, gateway.RefundCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_refund_still_cancels_and_stays_pending(bool gatewayThrows)
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var gateway = ScriptedPaymentGateway.Install(factory);
        gateway.OnRefund = (_, _, _) => gatewayThrows
            ? throw new HttpRequestException("provider down")
            : Task.FromResult(new PaymentResult(false, null, "refund_failed"));
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, showtimeId, seatIds) = await PaidAsync(factory, client, TimeSpan.FromHours(2));

        var response = await CancelAsync(client, id);

        await AssertRefundPendingAsync(factory, response, id, logs);
        await AssertSeatsFreeAsync(factory, showtimeId, seatIds);
    }

    [Fact]
    public async Task A_refund_that_does_not_answer_times_out_and_stays_pending()
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var gateway = ScriptedPaymentGateway.Install(factory);
        var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gateway.OnRefund = (_, _, _) =>
        {
            called.SetResult();
            return new TaskCompletionSource<PaymentResult>().Task;
        };
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await PaidAsync(factory, client, TimeSpan.FromHours(2));

        var pending = CancelAsync(client, id);
        await called.Task.WaitAsync(TimeSpan.FromSeconds(5));
        factory.Clock.Advance(TimeSpan.FromSeconds(11));
        var response = await pending.WaitAsync(TimeSpan.FromSeconds(5));

        await AssertRefundPendingAsync(factory, response, id, logs);
    }

    [Fact]
    public async Task A_client_that_leaves_after_the_cancellation_does_not_stop_the_refund()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        using var request = new CancellationTokenSource();
        gateway.OnRefund = (reference, _, ct) =>
        {
            // The client goes away once the cancellation is committed; the provider honours its token.
            request.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(new PaymentResult(true, reference, null));
        };
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await PaidAsync(factory, client, TimeSpan.FromHours(2));
        var userId = await factory.ExecuteDbAsync(db => db.Bookings
            .Where(b => b.Id == id)
            .Select(b => b.UserId)
            .SingleAsync());

        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IBookingCancellationService>();
        // Nobody reads the answer to a request that is gone; what was recorded is what matters.
        var error = await Record.ExceptionAsync(() => service.CancelAsync(userId, id, request.Token));

        Assert.True(error is null or OperationCanceledException, $"Unexpected {error}");
        Assert.Equal(1, gateway.RefundCount);
        Assert.Equal(PaymentStatus.Refunded, await PaymentStatusAsync(factory, id));
        Assert.Equal(BookingStatus.Cancelled, (await BookingAsync(factory, id)).Status);
    }

    [Fact]
    public async Task A_payment_without_a_provider_reference_is_not_refunded_and_stays_pending()
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var gateway = ScriptedPaymentGateway.Install(factory);
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await PaidAsync(factory, client, TimeSpan.FromHours(2), providerReference: null);
        var paymentId = await factory.ExecuteDbAsync(db => db.Payments
            .Where(p => p.BookingId == id)
            .Select(p => p.Id)
            .SingleAsync());

        var response = await CancelAsync(client, id);

        await AssertRefundPendingAsync(factory, response, id, logs);
        Assert.Equal(0, gateway.RefundCount);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning
            && e.Message.Contains(id.ToString())
            && e.Message.Contains(paymentId.ToString()));
    }

    [Fact]
    public async Task A_refund_that_cannot_be_recorded_still_answers_the_cancellation()
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var gateway = ScriptedPaymentGateway.Install(factory);
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, showtimeId, seatIds) = await PaidAsync(factory, client, TimeSpan.FromHours(2));
        await factory.ExecuteDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER fail_refunded BEFORE UPDATE ON Payments WHEN NEW.Status = 'Refunded' "
            + "BEGIN SELECT RAISE(ABORT, 'boom'); END"));

        var response = await CancelAsync(client, id);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal("Pending", body.GetProperty("refundStatus").GetString());
        Assert.Equal(1, gateway.RefundCount);
        Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(factory, id));
        await AssertSeatsFreeAsync(factory, showtimeId, seatIds);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(id.ToString()));
    }

    [Fact]
    public async Task Cancelling_an_expired_hold_is_rejected()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await HoldAsync(factory, client, TimeSpan.FromDays(1));
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await CancelAsync(client, id);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_EXPIRED");
        Assert.Equal(BookingStatus.Pending, (await BookingAsync(factory, id)).Status);
    }

    [Fact]
    public async Task Only_the_owner_can_cancel_a_booking()
    {
        using var factory = new CinemaApiFactory();
        var owner = await AuthHelper.CreateCustomerClientAsync(factory);
        var other = await AuthHelper.CreateCustomerClientAsync(factory);
        var (id, _, _) = await HoldAsync(factory, owner, TimeSpan.FromDays(1));

        var foreign = await CancelAsync(other, id);
        var anonymous = await CancelAsync(factory.CreateClient(), id);

        await AssertProblemAsync(foreign, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        Assert.Equal(BookingStatus.Pending, (await BookingAsync(factory, id)).Status);
    }

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid id) =>
        client.PostAsync($"{BookingsUrl}/{id}/cancel", null);

    /// <summary>Holds two standard seats (180,000 VND) of a new showtime starting after <paramref name="startsIn"/>.</summary>
    private static async Task<(Guid Id, int ShowtimeId, int[] SeatIds)> HoldAsync(
        CinemaApiFactory factory, HttpClient client, TimeSpan startsIn)
    {
        var showtime = await TestData.CreateShowtimeAsync(
            factory, factory.Clock.GetUtcNow().UtcDateTime.Add(startsIn));
        var seatIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Standard, 2);

        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId = showtime.Id, seatIds });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return (body.GetProperty("id").GetGuid(), showtime.Id, seatIds);
    }

    /// <summary>A held booking put into the state a successful payment leaves, without going through payment.</summary>
    private static async Task<(Guid Id, int ShowtimeId, int[] SeatIds)> PaidAsync(
        CinemaApiFactory factory, HttpClient client, TimeSpan startsIn, string? providerReference = ProviderReference)
    {
        var held = await HoldAsync(factory, client, startsIn);
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        await factory.ExecuteDbAsync(async db =>
        {
            var booking = await db.Bookings.SingleAsync(b => b.Id == held.Id);
            booking.Status = BookingStatus.Paid;
            booking.PaidAt = now;

            foreach (var seat in await db.ShowtimeSeats.Where(s => s.BookingId == held.Id).ToListAsync())
            {
                seat.Status = SeatStatus.Booked;
                seat.HeldUntil = null;
            }

            db.Payments.Add(new Payment
            {
                Id = Guid.CreateVersion7(),
                BookingId = held.Id,
                AmountVnd = booking.TotalVnd,
                Status = PaymentStatus.Succeeded,
                ProviderReference = providerReference,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync();
        });

        return held;
    }

    private static Task<Booking> BookingAsync(CinemaApiFactory factory, Guid id) =>
        factory.ExecuteDbAsync(db => db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id));

    private static Task<List<ShowtimeSeat>> SeatsAsync(CinemaApiFactory factory, int showtimeId, int[] seatIds) =>
        factory.ExecuteDbAsync(db => db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.ShowtimeId == showtimeId && seatIds.Contains(s.SeatId))
            .ToListAsync());

    private static Task<PaymentStatus> PaymentStatusAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.Payments
            .Where(p => p.BookingId == bookingId)
            .Select(p => p.Status)
            .SingleAsync());

    private static async Task AssertSeatsFreeAsync(CinemaApiFactory factory, int showtimeId, int[] seatIds)
    {
        var seats = await SeatsAsync(factory, showtimeId, seatIds);

        Assert.Equal(seatIds.Length, seats.Count);
        Assert.All(seats, seat =>
        {
            Assert.Equal(SeatStatus.Available, seat.Status);
            Assert.Null(seat.BookingId);
            Assert.Null(seat.HeldUntil);
        });
    }

    private static async Task AssertRefundPendingAsync(
        CinemaApiFactory factory, HttpResponseMessage response, Guid id, RecordingLoggerProvider logs)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal("Pending", body.GetProperty("refundStatus").GetString());
        Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(factory, id));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(id.ToString()));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, body.GetProperty("code").GetString());
    }
}
