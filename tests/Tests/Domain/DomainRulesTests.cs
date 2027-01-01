using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Domain.Rules;

namespace CinemaBooking.Tests.Domain;

public sealed class DomainRulesTests
{
    private static readonly DateTime Now = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(BookingStatus.Pending, -1, BookingStatus.Expired)]
    [InlineData(BookingStatus.Pending, 0, BookingStatus.Pending)]
    [InlineData(BookingStatus.Pending, 1, BookingStatus.Pending)]
    [InlineData(BookingStatus.Paid, -3600, BookingStatus.Paid)]
    [InlineData(BookingStatus.Cancelled, -3600, BookingStatus.Cancelled)]
    public void Booking_effective_status_expires_only_overdue_pending_bookings(
        BookingStatus status, int expiresInSeconds, BookingStatus expected)
    {
        var booking = new Booking { Status = status, ExpiresAt = Now.AddSeconds(expiresInSeconds) };

        Assert.Equal(expected, booking.EffectiveStatus(Now));
    }

    [Theory]
    [InlineData(SeatStatus.Held, -1, SeatStatus.Available)]
    [InlineData(SeatStatus.Held, 0, SeatStatus.Held)]
    [InlineData(SeatStatus.Held, 1, SeatStatus.Held)]
    [InlineData(SeatStatus.Booked, -1, SeatStatus.Booked)]
    public void Seat_effective_status_releases_only_overdue_holds(
        SeatStatus status, int heldForSeconds, SeatStatus expected)
    {
        var seat = new ShowtimeSeat { Status = status, HeldUntil = Now.AddSeconds(heldForSeconds) };

        Assert.Equal(expected, seat.EffectiveStatus(Now));
    }

    [Theory]
    [InlineData(SeatType.Standard, 90_000)]
    [InlineData(SeatType.Vip, 110_000)]
    public void Price_adds_the_surcharge_to_vip_seats_only(SeatType type, long expected)
    {
        Assert.Equal(expected, PricingRules.PriceFor(type, 90_000));
    }
}
