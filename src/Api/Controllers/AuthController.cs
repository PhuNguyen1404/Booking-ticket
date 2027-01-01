using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Auth;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CinemaBooking.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting(AuthPolicies.AuthRateLimit)]
    public async Task<ActionResult<UserDto>> Register(RegisterRequest request, CancellationToken ct) =>
        Created("/api/auth/me", await auth.RegisterAsync(request, ct));

    [HttpPost("login")]
    [EnableRateLimiting(AuthPolicies.AuthRateLimit)]
    public async Task<ActionResult<LoginResult>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        AuthCookie.Append(Response, result.AccessToken, result.ExpiresAt);

        return result;
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        AuthCookie.Delete(Response);

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct) =>
        await auth.GetMeAsync(User.GetUserId(), ct);
}
