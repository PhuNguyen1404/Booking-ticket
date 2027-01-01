using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Rules;

public static class ShowtimeRules
{
    public const int CleaningMinutes = 15;

    public static DateTime EndsAt(DateTime startsAt, int durationMinutes) =>
        startsAt.AddMinutes(durationMinutes + CleaningMinutes);

    /// <summary>Builds one available seat per auditorium seat. Navigations are set so this works before ids exist.</summary>
    public static List<ShowtimeSeat> CreateSeats(Showtime showtime, IEnumerable<Seat> seats) =>
        seats.Select(seat => new ShowtimeSeat
        {
            Showtime = showtime,
            ShowtimeId = showtime.Id,
            Seat = seat,
            SeatId = seat.Id,
            PriceVnd = PricingRules.PriceFor(seat.Type, showtime.BasePriceVnd),
            Status = SeatStatus.Available,
        }).ToList();
}
