using CinemaBooking.Application.Common;

namespace CinemaBooking.Tests.Api;

public sealed class PagingTests
{
    [Theory]
    [InlineData(null, null, 1, 20)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(3, 50, 3, 50)]
    public void Normalize_returns_the_values_or_the_defaults(
        int? page, int? pageSize, int expectedPage, int expectedPageSize)
    {
        Assert.Equal((expectedPage, expectedPageSize), Paging.Normalize(page, pageSize));
    }

    [Theory]
    [InlineData(0, null, "page")]
    [InlineData(-1, null, "page")]
    [InlineData(null, 0, "pageSize")]
    [InlineData(null, 51, "pageSize")]
    public void Normalize_rejects_values_out_of_range(int? page, int? pageSize, string field)
    {
        var exception = Assert.Throws<AppException>(() => Paging.Normalize(page, pageSize));

        Assert.Equal(ErrorCodes.ValidationFailed, exception.Code);
        Assert.NotNull(exception.FieldErrors);
        Assert.Equal(field, Assert.Single(exception.FieldErrors).Key);
    }
}
