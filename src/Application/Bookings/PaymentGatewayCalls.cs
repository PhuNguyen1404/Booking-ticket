using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Bookings;

/// <summary>
/// The one way the bookings call the payment provider: every call ends after
/// <see cref="BookingOptions.PaymentTimeoutSeconds"/> on the injected clock, also when the provider ignores
/// its token (<c>WaitAsync</c>).
/// </summary>
internal static class PaymentGatewayCalls
{
    /// <summary>Linked to the request: no money has moved yet, so a client that leaves may stop the charge.</summary>
    internal static async Task<PaymentResult> ChargeWithTimeoutAsync(
        this IPaymentGateway gateway,
        Guid bookingId,
        long amountVnd,
        PaymentOutcome outcome,
        TimeProvider timeProvider,
        BookingOptions options,
        CancellationToken ct)
    {
        using var deadline = new CancellationTokenSource(PaymentTimeout(options), timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);

        return await gateway.ChargeAsync(bookingId, amountVnd, outcome, linked.Token).WaitAsync(linked.Token);
    }

    /// <summary>
    /// Not linked to any request: a refund gives back money that has already been taken, so it has to go on
    /// even if the client is gone.
    /// </summary>
    internal static async Task<PaymentResult> RefundWithTimeoutAsync(
        this IPaymentGateway gateway,
        string providerReference,
        long amountVnd,
        TimeProvider timeProvider,
        BookingOptions options)
    {
        using var deadline = new CancellationTokenSource(PaymentTimeout(options), timeProvider);

        return await gateway.RefundAsync(providerReference, amountVnd, deadline.Token).WaitAsync(deadline.Token);
    }

    private static TimeSpan PaymentTimeout(BookingOptions options) =>
        TimeSpan.FromSeconds(options.PaymentTimeoutSeconds);
}
