namespace CinemaBooking.Api.Auth;

public static class AuthPolicies
{
    public const string Admin = "Admin";

    /// <summary>Rate limiting policy of the anonymous credential endpoints.</summary>
    public const string AuthRateLimit = "auth";
}
