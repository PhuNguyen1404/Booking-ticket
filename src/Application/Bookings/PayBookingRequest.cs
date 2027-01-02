using System.ComponentModel.DataAnnotations;

using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Bookings;

// The attributes stay on the constructor parameters: MVC rejects validation metadata on record properties.

/// <summary>
/// <c>SimulateOutcome</c> is what the simulated provider should give; a successful charge when omitted.
/// <c>Combos</c> are bought together with the seats; none when omitted.
/// </summary>
public sealed record PayBookingRequest(
    [EnumDataType(typeof(PaymentOutcome))] PaymentOutcome? SimulateOutcome,
    [MaxLength(10)] IReadOnlyList<ComboLineRequest>? Combos);

// ComboId is nullable so that [Required] can see a missing value; an int would silently become 0.
public sealed record ComboLineRequest(
    [Required] int? ComboId,
    [Range(1, 10)] int Quantity);
