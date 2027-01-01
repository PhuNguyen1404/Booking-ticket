namespace CinemaBooking.Application.Showtimes;

public interface IShowtimeQueries
{
    Task<SeatMapDto> GetSeatMapAsync(int showtimeId, CancellationToken ct);
}
