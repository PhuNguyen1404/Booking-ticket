using System.ComponentModel.DataAnnotations;

namespace CinemaBooking.Application.Admin;

// The attributes stay on the constructor parameters: MVC rejects validation metadata on record properties.
// The price bounds are doubles because the int overload overflows on a large long instead of rejecting it.
public sealed record SaveComboRequest(
    [Required][StringLength(100, MinimumLength = 1)] string Name,
    [StringLength(500)] string? Description,
    [Range(1_000d, 5_000_000d)] long PriceVnd,
    [StringLength(500)] string? ImageUrl);

/// <summary><c>SoldQuantity</c> adds up the quantities of every booking that took the combo.</summary>
public sealed record AdminComboDto(
    int Id,
    string Name,
    string? Description,
    long PriceVnd,
    string? ImageUrl,
    bool IsActive,
    int SoldQuantity);
