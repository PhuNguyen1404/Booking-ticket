using System.Globalization;
using System.Security.Claims;

using CinemaBooking.Application.Common;

namespace CinemaBooking.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst("sub")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new AppException(ErrorCodes.Unauthorized, "The token does not identify a user.");
}
