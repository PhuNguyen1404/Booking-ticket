using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Payments;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaBooking.Tests.Support;

/// <summary>A gateway whose answers a test can script; unscripted calls behave like the fake gateway.</summary>
public sealed class ScriptedPaymentGateway : IPaymentGateway
{
    private readonly FakePaymentGateway _fallback = new();
    private int _chargeCount;
    private int _refundCount;

    public Func<Guid, long, PaymentOutcome, CancellationToken, Task<PaymentResult>>? OnCharge { get; set; }

    public Func<string, long, CancellationToken, Task<PaymentResult>>? OnRefund { get; set; }

    public int ChargeCount => Volatile.Read(ref _chargeCount);

    public int RefundCount => Volatile.Read(ref _refundCount);

    /// <summary>Makes the application use the returned gateway; call before the host is created.</summary>
    public static ScriptedPaymentGateway Install(CinemaApiFactory f)
    {
        var gateway = new ScriptedPaymentGateway();
        f.ConfigureServices(services =>
        {
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(gateway);
        });

        return gateway;
    }

    public Task<PaymentResult> ChargeAsync(
        Guid bookingId, long amountVnd, PaymentOutcome simulate, CancellationToken ct)
    {
        Interlocked.Increment(ref _chargeCount);

        return OnCharge?.Invoke(bookingId, amountVnd, simulate, ct)
            ?? _fallback.ChargeAsync(bookingId, amountVnd, simulate, ct);
    }

    public Task<PaymentResult> RefundAsync(string providerReference, long amountVnd, CancellationToken ct)
    {
        Interlocked.Increment(ref _refundCount);

        return OnRefund?.Invoke(providerReference, amountVnd, ct)
            ?? _fallback.RefundAsync(providerReference, amountVnd, ct);
    }
}
