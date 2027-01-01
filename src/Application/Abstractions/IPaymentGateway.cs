using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Abstractions;

/// <summary>The payment provider. It is never called inside a database transaction.</summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(Guid bookingId, long amountVnd, PaymentOutcome simulate, CancellationToken ct);

    Task<PaymentResult> RefundAsync(string providerReference, long amountVnd, CancellationToken ct);
}

public sealed record PaymentResult(bool Succeeded, string? ProviderReference, string? FailureReason);
