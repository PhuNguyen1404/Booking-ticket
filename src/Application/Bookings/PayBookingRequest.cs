using System.ComponentModel.DataAnnotations;

using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Bookings;

/// <summary>The outcome the simulated provider should give; a successful charge when omitted.</summary>
public sealed record PayBookingRequest([EnumDataType(typeof(PaymentOutcome))] PaymentOutcome? SimulateOutcome);
