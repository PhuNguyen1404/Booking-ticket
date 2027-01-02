using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Application.Admin;

public sealed class AdminComboService(IAppDbContext db, TimeProvider timeProvider, IDbErrorClassifier dbErrors)
    : IAdminComboService, IApplicationService
{
    public async Task<PagedResult<AdminComboDto>> ListAsync(int? page, int? pageSize, CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = Paging.Normalize(page, pageSize);

        var totalCount = await db.Combos.CountAsync(ct);

        // A page beyond the int range of Skip holds no rows, so it is answered without querying.
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<AdminComboDto>([], normalizedPage, normalizedPageSize, totalCount);
        }

        var items = await Project(db.Combos.AsNoTracking()
                .OrderBy(c => c.Name)
                .ThenBy(c => c.Id)
                .Skip((int)skip)
                .Take(normalizedPageSize))
            .ToListAsync(ct);

        return new PagedResult<AdminComboDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<AdminComboDto> CreateAsync(SaveComboRequest request, CancellationToken ct)
    {
        var input = Normalize(request);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var combo = new Combo { Name = input.Name, CreatedAt = now, IsActive = true };
        Apply(combo, input, now);

        db.Combos.Add(combo);
        await SaveAsync(ct);

        return await GetAsync(combo.Id, ct);
    }

    public async Task<AdminComboDto> UpdateAsync(int comboId, SaveComboRequest request, CancellationToken ct)
    {
        var input = Normalize(request);
        var combo = await db.Combos.FirstOrDefaultAsync(c => c.Id == comboId, ct) ?? throw ComboNotFound();
        Apply(combo, input, timeProvider.GetUtcNow().UtcDateTime);

        try
        {
            await SaveAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The combo was deleted after it had been read.
            throw ComboNotFound();
        }

        return await GetAsync(comboId, ct);
    }

    public async Task SetVisibilityAsync(int comboId, bool isActive, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var updated = await db.Combos
            .Where(c => c.Id == comboId)
            .ExecuteUpdateAsync(
                x => x.SetProperty(c => c.IsActive, isActive).SetProperty(c => c.UpdatedAt, now), ct);
        if (updated == 0)
        {
            throw ComboNotFound();
        }
    }

    public async Task DeleteAsync(int comboId, CancellationToken ct)
    {
        int deleted;
        try
        {
            deleted = await db.Combos
                .Where(c => c.Id == comboId && !db.BookingCombos.Any(x => x.ComboId == comboId))
                .ExecuteDeleteAsync(ct);
        }
        catch (Exception ex) when (dbErrors.IsForeignKeyViolation(ex))
        {
            // The combo was sold between the condition and the delete.
            throw ComboInUse();
        }

        if (deleted == 0)
        {
            throw await db.Combos.AnyAsync(c => c.Id == comboId, ct) ? ComboInUse() : ComboNotFound();
        }
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            // No lookup first: only the unique index can decide between two concurrent saves of a name.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (dbErrors.IsUniqueViolation(ex))
        {
            throw Invalid(new() { ["name"] = ["A combo with this name already exists."] });
        }
    }

    private async Task<AdminComboDto> GetAsync(int comboId, CancellationToken ct) =>
        await Project(db.Combos.AsNoTracking().Where(c => c.Id == comboId)).FirstOrDefaultAsync(ct)
            ?? throw ComboNotFound();

    private IQueryable<AdminComboDto> Project(IQueryable<Combo> combos) =>
        combos.Select(c => new AdminComboDto(
            c.Id,
            c.Name,
            c.Description,
            c.PriceVnd,
            c.ImageUrl,
            c.IsActive,
            db.BookingCombos.Where(x => x.ComboId == c.Id).Sum(x => (int?)x.Quantity) ?? 0));

    private static SaveComboRequest Normalize(SaveComboRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var name = Optional(request.Name);
        if (name is null)
        {
            errors["name"] = ["Name is required."];
        }

        var imageUrl = Optional(request.ImageUrl);
        if (imageUrl is not null
            && !(Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        {
            errors["imageUrl"] = ["ImageUrl must be an absolute https URL."];
        }

        return errors.Count == 0
            ? new SaveComboRequest(name!, Optional(request.Description), request.PriceVnd, imageUrl)
            : throw Invalid(errors);
    }

    private static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Apply(Combo combo, SaveComboRequest input, DateTime now)
    {
        combo.Name = input.Name;
        combo.Description = input.Description;
        combo.PriceVnd = input.PriceVnd;
        combo.ImageUrl = input.ImageUrl;
        combo.UpdatedAt = now;
    }

    private static AppException ComboNotFound() => new(ErrorCodes.NotFound, "Combo not found.");

    private static AppException ComboInUse() =>
        new(ErrorCodes.ResourceInUse, "The combo has been sold and cannot be deleted.");

    private static AppException Invalid(Dictionary<string, string[]> errors) =>
        new(ErrorCodes.ValidationFailed, "One or more validation errors occurred.") { FieldErrors = errors };
}
