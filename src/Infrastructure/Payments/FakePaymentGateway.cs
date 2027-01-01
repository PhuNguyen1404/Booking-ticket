using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Infrastructure.Payments;

/// <summary>Stands in for a real provider: the caller chooses the outcome of a charge, refunds always succeed.</summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public Task<PaymentResult> ChargeAsync(
        Guid bookingId, long amountVnd, PaymentOutcome simulate, CancellationToken ct) =>
        Task.FromResult(simulate == PaymentOutcome.Success
            ? new PaymentResult(true, "FAKE-" + Guid.NewGuid().ToString("N"), null)
            : new PaymentResult(false, null, "card_declined"));

    public Task<PaymentResult> RefundAsync(string providerReference, long amountVnd, CancellationToken ct) =>
        Task.FromResult(new PaymentResult(true, providerReference, null));
}
