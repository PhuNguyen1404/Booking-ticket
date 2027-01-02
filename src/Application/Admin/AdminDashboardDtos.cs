namespace CinemaBooking.Application.Admin;

/// <summary>Paid bookings whose payment falls in <c>[From, To)</c>; both are UTC.</summary>
public sealed record MovieSalesReportDto(
    DateTime From,
    DateTime To,
    MovieSalesTotalsDto Totals,
    IReadOnlyList<MovieSalesDto> Movies);

/// <summary>Covers every booking in the range, including those of movies left out of the list.</summary>
public sealed record MovieSalesTotalsDto(int Tickets, int Bookings, long TicketRevenueVnd, long ComboRevenueVnd);

public sealed record MovieSalesDto(
    int MovieId,
    string Title,
    bool IsActive,
    int Tickets,
    int Bookings,
    long TicketRevenueVnd,
    long ComboRevenueVnd);
