using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Combos;

public sealed class ComboQueries(IAppDbContext db) : IComboQueries, IApplicationService
{
    private const int MaxCombos = 50;

    public async Task<IReadOnlyList<ComboDto>> ListAsync(CancellationToken ct) =>
        await db.Combos.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.PriceVnd)
            .ThenBy(c => c.Id)
            .Take(MaxCombos)
            .Select(c => new ComboDto(c.Id, c.Name, c.Description, c.PriceVnd, c.ImageUrl))
            .ToListAsync(ct);
}
