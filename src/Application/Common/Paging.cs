namespace CinemaBooking.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class Paging
{
    private const int DefaultPage = 1;
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 50;

    public static (int Page, int PageSize) Normalize(int? page, int? pageSize)
    {
        var normalizedPage = page ?? DefaultPage;
        var normalizedPageSize = pageSize ?? DefaultPageSize;

        var errors = new Dictionary<string, string[]>();
        if (normalizedPage < 1)
        {
            errors["page"] = ["page must be at least 1."];
        }

        if (normalizedPageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"pageSize must be between 1 and {MaxPageSize}."];
        }

        return errors.Count == 0
            ? (normalizedPage, normalizedPageSize)
            : throw new AppException(ErrorCodes.ValidationFailed, "Invalid paging parameters.") { FieldErrors = errors };
    }
}
