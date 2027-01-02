namespace CinemaBooking.Application.Combos;

public interface IComboQueries
{
    /// <summary>The combos on sale, cheapest first, at most 50.</summary>
    Task<IReadOnlyList<ComboDto>> ListAsync(CancellationToken ct);
}
