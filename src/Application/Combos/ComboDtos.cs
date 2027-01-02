namespace CinemaBooking.Application.Combos;

public sealed record ComboDto(int Id, string Name, string? Description, long PriceVnd, string? ImageUrl);
