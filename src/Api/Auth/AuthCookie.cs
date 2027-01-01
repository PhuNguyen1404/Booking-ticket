namespace CinemaBooking.Api.Auth;

public static class AuthCookie
{
    public const string Name = "cb_access";

    public static void Append(HttpResponse response, string token, DateTime expiresAt)
    {
        var options = CreateOptions();
        options.Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc));
        response.Cookies.Append(Name, token, options);
    }

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions());

    // Browsers only drop a cookie when the deletion names the attributes it was set with.
    private static CookieOptions CreateOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api",
    };
}
