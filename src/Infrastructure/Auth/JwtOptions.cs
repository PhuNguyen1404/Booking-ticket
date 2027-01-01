using System.ComponentModel.DataAnnotations;

namespace CinemaBooking.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required(ErrorMessage = "Jwt:Issuer is required.")]
    public string Issuer { get; set; } = "CinemaBooking";

    [Required(ErrorMessage = "Jwt:Audience is required.")]
    public string Audience { get; set; } = "CinemaBooking.Web";

    // The length rule is enforced where authentication is set up, before the host is built.
    public string? SigningKey { get; set; }

    [Range(1, 1440, ErrorMessage = "Jwt:LifetimeMinutes must be between 1 and 1440.")]
    public int LifetimeMinutes { get; set; } = 60;
}
