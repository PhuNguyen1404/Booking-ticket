using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Showtimes;

public sealed record ShowtimeDto(
    int Id,
    int MovieId,
    int AuditoriumId,
    string AuditoriumName,
    DateTime StartsAt,
    DateTime EndsAt,
    long BasePriceVnd);

public sealed record SeatMapDto(
    int ShowtimeId,
    string MovieTitle,
    string AuditoriumName,
    DateTime StartsAt,
    IReadOnlyList<SeatDto> Seats);

/// <summary>Status is the effective status at the time of the request; it never carries a booking id.</summary>
public sealed record SeatDto(
    int SeatId,
    string Row,
    int Number,
    SeatType Type,
    long PriceVnd,
    SeatStatus Status);
