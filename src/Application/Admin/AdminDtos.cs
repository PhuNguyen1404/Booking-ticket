using System.ComponentModel.DataAnnotations;

namespace CinemaBooking.Application.Admin;

// The attribute stays on the constructor parameter: MVC rejects validation metadata on record properties.
// Its bounds are doubles because the int overload overflows on a large long instead of rejecting it.
public sealed record CreateShowtimeRequest(
    int MovieId,
    int AuditoriumId,
    DateTimeOffset StartsAt,
    [Range(10_000d, 1_000_000d)] long BasePriceVnd);

public sealed record AuditoriumDto(int Id, string Name, int SeatCount);

public sealed record AdminShowtimeDto(
    int Id,
    int MovieId,
    int AuditoriumId,
    DateTime StartsAt,
    DateTime EndsAt,
    long BasePriceVnd,
    int SeatCount);
