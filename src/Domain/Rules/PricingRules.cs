using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Domain.Rules;

public static class PricingRules
{
    public const long VipSurchargeVnd = 20_000;

    public static long PriceFor(SeatType type, long basePriceVnd) =>
        type == SeatType.Vip ? basePriceVnd + VipSurchargeVnd : basePriceVnd;
}
