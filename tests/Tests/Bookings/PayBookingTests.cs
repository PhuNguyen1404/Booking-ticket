using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CinemaBooking.Tests.Bookings;

public sealed class PayBookingTests
{
    private const string BookingsUrl = "/api/bookings";
    private const long TotalVnd = 200_000;

    [Fact]
    public async Task Pay_marks_the_booking_paid_and_books_the_seats()
    {
        using var factory = new CinemaApiFactory();
        var held = await HoldBookingAsync(factory);
        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        // An empty body means a successful charge.
        var response = await held.Client.PostAsJsonAsync(PayUrl(held.Id), new { });
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Paid", body.GetProperty("status").GetString());
        Assert.Equal(now, body.GetProperty("paidAt").GetDateTime());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("refundStatus").ValueKind);
        await AssertSeatsAsync(factory, held.Id, SeatStatus.Booked, heldUntil: null);
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(TotalVnd, payment.AmountVnd);
        Assert.NotNull(payment.ProviderReference);
    }

    [Fact]
    public async Task Declined_payment_keeps_the_hold_and_can_be_tried_again()
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var held = await HoldBookingAsync(factory);

        var declined = await PayAsync(held.Client, held.Id, "Declined");

        await AssertProblemAsync(declined, HttpStatusCode.PaymentRequired, "PAYMENT_DECLINED");
        await AssertStillPendingAsync(factory, held);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Information
            && e.Message.Contains(held.Id.ToString())
            && e.Message.Contains("card_declined"));
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Declined, payment.Status);
        Assert.Equal(TotalVnd, payment.AmountVnd);

        var retried = await PayAsync(held.Client, held.Id, "Success");

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal("Paid", (await ReadJsonAsync(retried)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Pay_after_the_hold_expired_does_not_charge()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_EXPIRED");
        Assert.Equal(0, gateway.ChargeCount);
        Assert.Empty(await PaymentsAsync(factory, held.Id));
    }

    [Fact]
    public async Task Hold_lost_during_the_charge_is_refunded()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var other = await AuthHelper.CreateCustomerClientAsync(factory);
        MoveToJustBeforeExpiry(factory, held);
        gateway.OnCharge = async (_, _, _, _) =>
        {
            LetTheHoldLapse(factory);
            var taken = await other.PostAsJsonAsync(
                BookingsUrl, new { showtimeId = held.ShowtimeId, seatIds = held.SeatIds });
            Assert.Equal(HttpStatusCode.Created, taken.StatusCode);

            return new PaymentResult(true, "ref-late", null);
        };

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_EXPIRED");
        Assert.Equal(1, gateway.RefundCount);
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal("ref-late", payment.ProviderReference);
        var booking = await BookingAsync(factory, held.Id);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Null(booking.PaidAt);
        Assert.False(await factory.ExecuteDbAsync(db => db.ShowtimeSeats.AnyAsync(s => s.Status == SeatStatus.Booked)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Refund_that_fails_is_recorded_as_pending(bool gatewayThrows)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        MoveToJustBeforeExpiry(factory, held);
        gateway.OnCharge = (_, _, _, _) =>
        {
            LetTheHoldLapse(factory);
            return Task.FromResult(new PaymentResult(true, "ref-stuck", null));
        };
        gateway.OnRefund = (_, _, _) => gatewayThrows
            ? throw new TimeoutException()
            : Task.FromResult(new PaymentResult(false, null, "refund_rejected"));

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_EXPIRED");
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.RefundPending, payment.Status);
        Assert.Equal("ref-stuck", payment.ProviderReference);
    }

    [Fact]
    public async Task Refund_that_does_not_answer_times_out_and_is_recorded_as_pending()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        MoveToJustBeforeExpiry(factory, held);
        gateway.OnCharge = (_, _, _, _) =>
        {
            LetTheHoldLapse(factory);
            return Task.FromResult(new PaymentResult(true, "ref-silent", null));
        };
        var refundCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gateway.OnRefund = (_, _, _) =>
        {
            refundCalled.SetResult();
            return new TaskCompletionSource<PaymentResult>().Task;
        };

        var pending = PayAsync(held.Client, held.Id, "Success");
        await refundCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        factory.Clock.Advance(TimeSpan.FromSeconds(10));
        var response = await pending.WaitAsync(TimeSpan.FromSeconds(5));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_EXPIRED");
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.RefundPending, payment.Status);
        Assert.Equal("ref-silent", payment.ProviderReference);
    }

    [Fact]
    public async Task Booking_cancelled_during_the_charge_is_refunded()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        gateway.OnCharge = async (_, _, _, _) =>
        {
            await SetStatusAsync(factory, held.Id, BookingStatus.Cancelled);
            return new PaymentResult(true, "ref-cancelled", null);
        };

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_NOT_PENDING");
        Assert.Equal(1, gateway.RefundCount);
        Assert.Equal(PaymentStatus.Refunded, Assert.Single(await PaymentsAsync(factory, held.Id)).Status);
        Assert.Equal(BookingStatus.Cancelled, (await BookingAsync(factory, held.Id)).Status);
    }

    [Fact]
    public async Task Failure_to_save_a_successful_charge_refunds_it()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        await factory.ExecuteDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER fail_paying BEFORE UPDATE ON Bookings BEGIN SELECT RAISE(ABORT, 'boom'); END"));

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal(1, gateway.RefundCount);
        Assert.Equal(PaymentStatus.Refunded, Assert.Single(await PaymentsAsync(factory, held.Id)).Status);
        await AssertStillPendingAsync(factory, held);
    }

    [Fact]
    public async Task Paying_a_paid_booking_again_does_not_charge()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        (await PayAsync(held.Client, held.Id, "Success")).EnsureSuccessStatusCode();
        factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await PayAsync(held.Client, held.Id, "Success");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Paid", (await ReadJsonAsync(response)).GetProperty("status").GetString());
        Assert.Equal(1, gateway.ChargeCount);
        Assert.Equal(PaymentStatus.Succeeded, Assert.Single(await PaymentsAsync(factory, held.Id)).Status);
    }

    [Fact]
    public async Task Parallel_payment_that_loses_is_refunded_and_returns_the_paid_booking()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var calls = 0;
        gateway.OnCharge = async (_, _, _, _) =>
        {
            if (Interlocked.Increment(ref calls) > 1)
            {
                return new PaymentResult(true, "ref-winner", null);
            }

            // The second request runs from start to end while the first one is still charging. The clock
            // stands still, so both payments carry the same time and their order cannot decide anything.
            (await PayAsync(held.Client, held.Id, "Success")).EnsureSuccessStatusCode();

            return new PaymentResult(true, "ref-loser", null);
        };

        var response = await PayAsync(held.Client, held.Id, "Success");
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Paid", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("refundStatus").ValueKind);
        Assert.Equal(1, gateway.RefundCount);
        var payments = await PaymentsAsync(factory, held.Id);
        Assert.Equal(
            [("ref-loser", PaymentStatus.Refunded), ("ref-winner", PaymentStatus.Succeeded)],
            payments.OrderBy(p => p.ProviderReference).Select(p => (p.ProviderReference!, p.Status)));
    }

    [Theory]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public async Task Pay_for_a_closed_booking_returns_not_pending(BookingStatus status)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        await SetStatusAsync(factory, held.Id, status);

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_NOT_PENDING");
        Assert.Equal(0, gateway.ChargeCount);
    }

    [Fact]
    public async Task Pay_for_a_booking_of_someone_else_returns_not_found()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var other = await AuthHelper.CreateCustomerClientAsync(factory);

        var response = await PayAsync(other, held.Id, "Success");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Equal(0, gateway.ChargeCount);
        await AssertStillPendingAsync(factory, held);
    }

    [Fact]
    public async Task Pay_with_an_unknown_outcome_is_rejected_without_charging()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);

        var response = await held.Client.PostAsJsonAsync(PayUrl(held.Id), new { simulateOutcome = 7 });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(0, gateway.ChargeCount);
    }

    [Fact]
    public async Task Gateway_error_returns_a_retryable_provider_error()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        gateway.OnCharge = (_, _, _, _) => throw new TimeoutException();

        var response = await PayAsync(held.Client, held.Id, "Success");

        await AssertProviderErrorAsync(factory, held, response);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gateway_that_exceeds_the_timeout_returns_a_retryable_provider_error(bool honoursToken)
    {
        using var factory = new CinemaApiFactory();
        var logs = RecordingLoggerProvider.Install(factory);
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var chargeCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gateway.OnCharge = async (_, _, _, ct) =>
        {
            chargeCalled.SetResult();
            // A provider that ignores its token never answers at all.
            await Task.Delay(Timeout.Infinite, honoursToken ? ct : CancellationToken.None);
            return new PaymentResult(true, "never", null);
        };

        var pending = PayAsync(held.Client, held.Id, "Success");
        await chargeCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        factory.Clock.Advance(TimeSpan.FromSeconds(10));
        var response = await pending.WaitAsync(TimeSpan.FromSeconds(5));

        await AssertProviderErrorAsync(factory, held, response);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning
            && e.Message.Contains(held.Id.ToString())
            && e.Message.Contains("10000 ms"));
    }

    private sealed record HeldBooking(HttpClient Client, Guid Id, int ShowtimeId, int[] SeatIds, DateTime ExpiresAt);

    // One standard and one VIP seat, far enough from the seeded showtimes.
    private static async Task<HeldBooking> HoldBookingAsync(CinemaApiFactory factory)
    {
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var showtimeId = (await TestData.CreateShowtimeAsync(
            factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(5))).Id;
        int[] seatIds =
        [
            .. await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1),
            .. await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Vip, 1),
        ];
        var response = await client.PostAsJsonAsync(BookingsUrl, new { showtimeId, seatIds });
        response.EnsureSuccessStatusCode();
        var body = await ReadJsonAsync(response);

        return new HeldBooking(
            client,
            body.GetProperty("id").GetGuid(),
            showtimeId,
            seatIds,
            body.GetProperty("expiresAt").GetDateTime());
    }

    /// <summary>With <see cref="LetTheHoldLapse"/>: the hold runs out during a charge that stays within the timeout.</summary>
    private static void MoveToJustBeforeExpiry(CinemaApiFactory factory, HeldBooking held) =>
        factory.Clock.SetUtcNow(new DateTimeOffset(held.ExpiresAt.AddSeconds(-3)));

    private static void LetTheHoldLapse(CinemaApiFactory factory) =>
        factory.Clock.Advance(TimeSpan.FromSeconds(4));

    private static string PayUrl(Guid bookingId) => $"{BookingsUrl}/{bookingId}/pay";

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, Guid bookingId, string outcome) =>
        client.PostAsJsonAsync(PayUrl(bookingId), new { simulateOutcome = outcome });

    private static Task<List<Payment>> PaymentsAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.Payments.Where(p => p.BookingId == bookingId).ToListAsync());

    private static Task<Booking> BookingAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.Bookings.SingleAsync(b => b.Id == bookingId));

    private static Task SetStatusAsync(CinemaApiFactory factory, Guid bookingId, BookingStatus status) =>
        factory.ExecuteDbAsync(db => db.Bookings
            .Where(b => b.Id == bookingId)
            .ExecuteUpdateAsync(x => x.SetProperty(b => b.Status, status)));

    private static async Task AssertSeatsAsync(
        CinemaApiFactory factory, Guid bookingId, SeatStatus status, DateTime? heldUntil)
    {
        var seats = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.Where(s => s.BookingId == bookingId).ToListAsync());

        Assert.Equal(2, seats.Count);
        Assert.All(seats, s =>
        {
            Assert.Equal(status, s.Status);
            Assert.Equal(heldUntil, s.HeldUntil);
        });
    }

    private static async Task AssertStillPendingAsync(CinemaApiFactory factory, HeldBooking held)
    {
        var booking = await BookingAsync(factory, held.Id);

        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Null(booking.PaidAt);
        await AssertSeatsAsync(factory, held.Id, SeatStatus.Held, held.ExpiresAt);
    }

    private static async Task AssertProviderErrorAsync(
        CinemaApiFactory factory, HeldBooking held, HttpResponseMessage response)
    {
        var problem = await AssertProblemAsync(response, HttpStatusCode.BadGateway, "PAYMENT_PROVIDER_ERROR");

        Assert.True(problem.GetProperty("retryable").GetBoolean());
        await AssertStillPendingAsync(factory, held);
        Assert.Empty(await PaymentsAsync(factory, held.Id));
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
