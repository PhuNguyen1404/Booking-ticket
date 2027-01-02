using System.ComponentModel.DataAnnotations;

using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Bookings;

// The attributes stay on the constructor parameters: MVC rejects validation metadata on record properties.
// ShowtimeId is nullable so that [Required] can see a missing value; an int would silently become 0.
public sealed record HoldSeatsRequest(
    [Required] int? ShowtimeId,
    [Required] int[] SeatIds);

/// <summary>Status is the effective status at the time of the request.</summary>
public sealed record BookingDto(
    Guid Id,
    int ShowtimeId,
    string MovieTitle,
    string AuditoriumName,
    DateTime StartsAt,
    BookingStatus Status,
    DateTime ExpiresAt,
    long TotalVnd,
    DateTime CreatedAt,
    DateTime? PaidAt,
    DateTime? CancelledAt,
    string? RefundStatus,
    IReadOnlyList<BookingSeatDto> Seats,
    IReadOnlyList<BookingComboDto> Combos);

public sealed record BookingSeatDto(int SeatId, string Row, int Number, long PriceVnd);

/// <summary><c>UnitPriceVnd</c> is the price that was charged, not the current price of the combo.</summary>
public sealed record BookingComboDto(int ComboId, string Name, int Quantity, long UnitPriceVnd);

/// <summary>Status is the effective status at the time of the request.</summary>
public sealed record BookingSummaryDto(
    Guid Id,
    string MovieTitle,
    DateTime StartsAt,
    BookingStatus Status,
    long TotalVnd,
    int SeatCount,
    DateTime CreatedAt);
