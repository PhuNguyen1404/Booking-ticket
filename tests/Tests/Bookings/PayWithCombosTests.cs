using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Tests.Bookings;

public sealed class PayWithCombosTests
{
    private const string BookingsUrl = "/api/bookings";
    private const long SeatTotalVnd = 200_000;

    // Two of the first combo and one of the second.
    private const long AmountVnd = SeatTotalVnd + (2 * 50_000) + 70_000;

    [Fact]
    public async Task Pay_with_combos_charges_seats_plus_combos_and_saves_the_lines()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var charges = RecordCharges(gateway);
        var held = await HoldBookingAsync(factory);
        var zebra = await AddComboAsync(factory, "Zebra box", 50_000);
        var apple = await AddComboAsync(factory, "Apple box", 70_000);

        var response = await PayAsync(held, "Success", (zebra, 2), (apple, 1));
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([AmountVnd], charges);
        Assert.Equal(AmountVnd, body.GetProperty("totalVnd").GetInt64());
        (int, string, int, long)[] expected = [(apple, "Apple box", 1, 70_000), (zebra, "Zebra box", 2, 50_000)];
        Assert.Equal(expected, Combos(body));
        Assert.Equal(expected, Combos(await GetBookingAsync(held)));
        Assert.Equal(AmountVnd, (await BookingAsync(factory, held.Id)).TotalVnd);
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(AmountVnd, payment.AmountVnd);
        Assert.Equal(2, (await LinesAsync(factory, held.Id)).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pay_without_combos_charges_the_seats_only(bool emptyList)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var charges = RecordCharges(gateway);
        var held = await HoldBookingAsync(factory);
        object request = emptyList ? new { combos = Array.Empty<object>() } : new { };

        var response = await held.Client.PostAsJsonAsync(PayUrl(held.Id), request);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([SeatTotalVnd], charges);
        Assert.Equal(SeatTotalVnd, body.GetProperty("totalVnd").GetInt64());
        Assert.Empty(body.GetProperty("combos").EnumerateArray());
        Assert.Empty(await LinesAsync(factory, held.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Combo_that_is_not_on_sale_is_rejected_without_charging(bool hidden)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var onSale = await AddComboAsync(factory, "On sale", 50_000);
        var other = hidden ? await AddComboAsync(factory, "Hidden", 70_000, isActive: false) : 999_999;

        var response = await PayAsync(held, "Success", (onSale, 1), (other, 1));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "COMBO_UNAVAILABLE");
        Assert.Equal(0, gateway.ChargeCount);
        Assert.Empty(await PaymentsAsync(factory, held.Id));
        await AssertStillPendingAsync(factory, held.Id);
    }

    [Fact]
    public async Task Repeated_combo_is_rejected_on_the_combos_field()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Twice", 50_000);

        var response = await PayAsync(held, "Success", (combo, 1), (combo, 2));

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty("combos").EnumerateArray());
        Assert.Equal(0, gateway.ChargeCount);
        await AssertStillPendingAsync(factory, held.Id);
    }

    [Theory]
    [InlineData("""{"combos":[{"comboId":1,"quantity":0}]}""")]
    [InlineData("""{"combos":[{"comboId":1,"quantity":11}]}""")]
    [InlineData("""{"combos":[{"comboId":1}]}""")]
    [InlineData("""{"combos":[{"quantity":1}]}""")]
    [InlineData("""{"combos":[null]}""")]
    public async Task Invalid_combo_line_is_rejected_without_charging(string json)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);

        var response = await held.Client.PostAsync(
            PayUrl(held.Id), new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(0, gateway.ChargeCount);
        await AssertStillPendingAsync(factory, held.Id);
    }

    [Fact]
    public async Task More_than_ten_combo_lines_are_rejected_without_charging()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var lines = new List<(int, int)>();
        for (var i = 0; i < 11; i++)
        {
            lines.Add((await AddComboAsync(factory, $"Line {i}", 10_000), 1));
        }

        var response = await PayAsync(held, "Success", [.. lines]);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(0, gateway.ChargeCount);
        await AssertStillPendingAsync(factory, held.Id);
    }

    [Fact]
    public async Task Declined_payment_saves_no_lines_and_a_retry_saves_them_once()
    {
        using var factory = new CinemaApiFactory();
        var held = await HoldBookingAsync(factory);
        var first = await AddComboAsync(factory, "First", 50_000);
        var second = await AddComboAsync(factory, "Second", 70_000);

        var declined = await PayAsync(held, "Declined", (first, 2), (second, 1));

        await AssertProblemAsync(declined, HttpStatusCode.PaymentRequired, "PAYMENT_DECLINED");
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Declined, payment.Status);
        Assert.Equal(AmountVnd, payment.AmountVnd);
        Assert.Empty(await LinesAsync(factory, held.Id));
        await AssertStillPendingAsync(factory, held.Id);

        var retried = await PayAsync(held, "Success", (first, 2), (second, 1));

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(
            [(first, 2), (second, 1)],
            (await LinesAsync(factory, held.Id)).OrderBy(l => l.ComboId).Select(l => (l.ComboId, l.Quantity)));
        Assert.Equal(AmountVnd, (await BookingAsync(factory, held.Id)).TotalVnd);
    }

    [Fact]
    public async Task Cancelling_a_paid_booking_refunds_the_seats_and_the_combos()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = RecordRefunds(gateway);
        var held = await HoldBookingAsync(factory);
        var first = await AddComboAsync(factory, "First", 50_000);
        var second = await AddComboAsync(factory, "Second", 70_000);
        (await PayAsync(held, "Success", (first, 2), (second, 1))).EnsureSuccessStatusCode();

        var response = await held.Client.PostAsync($"{BookingsUrl}/{held.Id}/cancel", content: null);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Refunded", body.GetProperty("refundStatus").GetString());
        Assert.Equal([AmountVnd], refunds);
        Assert.Equal(2, body.GetProperty("combos").GetArrayLength());
    }

    [Fact]
    public async Task Later_price_change_does_not_change_a_paid_booking()
    {
        using var factory = new CinemaApiFactory();
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Steady", 50_000);
        (await PayAsync(held, "Success", (combo, 2))).EnsureSuccessStatusCode();

        await SetPriceAsync(factory, combo, 90_000);
        var body = await GetBookingAsync(held);

        Assert.Equal(SeatTotalVnd + 100_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal([(combo, "Steady", 2, 50_000L)], Combos(body));
    }

    [Fact]
    public async Task Price_change_during_the_charge_keeps_the_charged_price()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Moving", 50_000);
        gateway.OnCharge = async (_, _, _, _) =>
        {
            await SetPriceAsync(factory, combo, 90_000);
            return new PaymentResult(true, "ref-price", null);
        };

        var response = await PayAsync(held, "Success", (combo, 1));
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SeatTotalVnd + 50_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal([(combo, "Moving", 1, 50_000L)], Combos(body));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Paying_a_paid_booking_again_ignores_the_new_combos(bool unknownCombo)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var held = await HoldBookingAsync(factory);
        var bought = await AddComboAsync(factory, "Bought", 50_000);
        var other = unknownCombo ? 999_999 : await AddComboAsync(factory, "Other", 70_000);
        (await PayAsync(held, "Success", (bought, 1))).EnsureSuccessStatusCode();

        var response = await PayAsync(held, "Success", (other, 3));
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, gateway.ChargeCount);
        Assert.Equal(SeatTotalVnd + 50_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal([(bought, "Bought", 1, 50_000L)], Combos(body));
    }

    [Fact]
    public async Task Parallel_payment_that_loses_adds_no_lines_and_refunds_its_own_amount()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = RecordRefunds(gateway);
        var held = await HoldBookingAsync(factory);
        var winner = await AddComboAsync(factory, "Winner", 50_000);
        var loser = await AddComboAsync(factory, "Loser", 70_000);
        var calls = 0;
        gateway.OnCharge = async (_, _, _, _) =>
        {
            if (Interlocked.Increment(ref calls) > 1)
            {
                return new PaymentResult(true, "ref-winner", null);
            }

            (await PayAsync(held, "Success", (winner, 1))).EnsureSuccessStatusCode();
            return new PaymentResult(true, "ref-loser", null);
        };

        var response = await PayAsync(held, "Success", (loser, 1));
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([(winner, "Winner", 1, 50_000L)], Combos(body));
        Assert.Equal(SeatTotalVnd + 50_000, body.GetProperty("totalVnd").GetInt64());
        Assert.Equal([SeatTotalVnd + 70_000], refunds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Combo_withdrawn_during_the_charge_is_refunded(bool deleted)
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = RecordRefunds(gateway);
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Leaving", 50_000);
        gateway.OnCharge = async (_, _, _, _) =>
        {
            await factory.ExecuteDbAsync(db =>
            {
                var target = db.Combos.Where(c => c.Id == combo);
                return deleted
                    ? target.ExecuteDeleteAsync()
                    : target.ExecuteUpdateAsync(x => x.SetProperty(c => c.IsActive, false));
            });
            return new PaymentResult(true, "ref-gone", null);
        };

        var response = await PayAsync(held, "Success", (combo, 1));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "COMBO_UNAVAILABLE");
        Assert.Equal([SeatTotalVnd + 50_000], refunds);
        var payment = Assert.Single(await PaymentsAsync(factory, held.Id));
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(SeatTotalVnd + 50_000, payment.AmountVnd);
        Assert.Empty(await LinesAsync(factory, held.Id));
        await AssertStillPendingAsync(factory, held.Id);
    }

    [Fact]
    public async Task Total_changed_during_the_charge_is_not_committed()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = RecordRefunds(gateway);
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Late", 50_000);
        gateway.OnCharge = async (_, _, _, _) =>
        {
            await factory.ExecuteDbAsync(db => db.Bookings
                .Where(b => b.Id == held.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(b => b.TotalVnd, 300_000L)));
            return new PaymentResult(true, "ref-changed", null);
        };

        var response = await PayAsync(held, "Success", (combo, 1));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "BOOKING_NOT_PENDING");
        Assert.Equal([SeatTotalVnd + 50_000], refunds);
        Assert.Empty(await LinesAsync(factory, held.Id));
        var booking = await BookingAsync(factory, held.Id);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(300_000, booking.TotalVnd);
    }

    [Fact]
    public async Task Failure_to_save_the_lines_rolls_back_and_refunds_the_full_amount()
    {
        using var factory = new CinemaApiFactory();
        var gateway = ScriptedPaymentGateway.Install(factory);
        var refunds = RecordRefunds(gateway);
        var held = await HoldBookingAsync(factory);
        var combo = await AddComboAsync(factory, "Broken", 50_000);
        await factory.ExecuteDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER fail_combo BEFORE INSERT ON BookingCombos BEGIN SELECT RAISE(ABORT, 'boom'); END"));

        var response = await PayAsync(held, "Success", (combo, 1));

        await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal([SeatTotalVnd + 50_000], refunds);
        Assert.Equal(PaymentStatus.Refunded, Assert.Single(await PaymentsAsync(factory, held.Id)).Status);
        await AssertStillPendingAsync(factory, held.Id);
    }

    private sealed record HeldBooking(HttpClient Client, Guid Id);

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

        return new HeldBooking(client, (await ReadJsonAsync(response)).GetProperty("id").GetGuid());
    }

    private static Task<int> AddComboAsync(
        CinemaApiFactory factory, string name, long priceVnd, bool isActive = true) =>
        factory.ExecuteDbAsync(async db =>
        {
            var now = factory.Clock.GetUtcNow().UtcDateTime;
            var combo = new Combo
            {
                Name = name,
                PriceVnd = priceVnd,
                IsActive = isActive,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Combos.Add(combo);
            await db.SaveChangesAsync();

            return combo.Id;
        });

    private static Task SetPriceAsync(CinemaApiFactory factory, int comboId, long priceVnd) =>
        factory.ExecuteDbAsync(db => db.Combos
            .Where(c => c.Id == comboId)
            .ExecuteUpdateAsync(x => x.SetProperty(c => c.PriceVnd, priceVnd)));

    private static ConcurrentQueue<long> RecordCharges(ScriptedPaymentGateway gateway)
    {
        var amounts = new ConcurrentQueue<long>();
        gateway.OnCharge = (_, amount, _, _) =>
        {
            amounts.Enqueue(amount);
            return Task.FromResult(new PaymentResult(true, "ref-paid", null));
        };

        return amounts;
    }

    private static ConcurrentQueue<long> RecordRefunds(ScriptedPaymentGateway gateway)
    {
        var amounts = new ConcurrentQueue<long>();
        gateway.OnRefund = (reference, amount, _) =>
        {
            amounts.Enqueue(amount);
            return Task.FromResult(new PaymentResult(true, reference, null));
        };

        return amounts;
    }

    private static string PayUrl(Guid bookingId) => $"{BookingsUrl}/{bookingId}/pay";

    private static Task<HttpResponseMessage> PayAsync(
        HeldBooking held, string outcome, params (int ComboId, int Quantity)[] lines) =>
        held.Client.PostAsJsonAsync(PayUrl(held.Id), new
        {
            simulateOutcome = outcome,
            combos = lines.Select(l => new { comboId = l.ComboId, quantity = l.Quantity }),
        });

    private static async Task<JsonElement> GetBookingAsync(HeldBooking held) =>
        await held.Client.GetFromJsonAsync<JsonElement>($"{BookingsUrl}/{held.Id}");

    private static (int, string, int, long)[] Combos(JsonElement booking) =>
    [
        .. booking.GetProperty("combos").EnumerateArray().Select(c => (
            c.GetProperty("comboId").GetInt32(),
            c.GetProperty("name").GetString()!,
            c.GetProperty("quantity").GetInt32(),
            c.GetProperty("unitPriceVnd").GetInt64())),
    ];

    private static Task<List<Payment>> PaymentsAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.Payments.Where(p => p.BookingId == bookingId).ToListAsync());

    private static Task<List<BookingCombo>> LinesAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.BookingCombos.Where(l => l.BookingId == bookingId).ToListAsync());

    private static Task<Booking> BookingAsync(CinemaApiFactory factory, Guid bookingId) =>
        factory.ExecuteDbAsync(db => db.Bookings.SingleAsync(b => b.Id == bookingId));

    private static async Task AssertStillPendingAsync(CinemaApiFactory factory, Guid bookingId)
    {
        var booking = await BookingAsync(factory, bookingId);

        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(SeatTotalVnd, booking.TotalVnd);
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
