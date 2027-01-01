using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Tests.Support;

namespace CinemaBooking.Tests.Auth;

public sealed class RateLimitTests
{
    [Fact]
    public async Task The_request_over_the_limit_returns_too_many_requests_with_retry_after()
    {
        using var factory = new CinemaApiFactory();
        factory.Configure(d => d["RateLimiting:AuthPermitPerMinute"] = "3");
        var client = factory.CreateClient();
        var credentials = new { email = "nobody@mail.com", password = "Passw0rd!" };

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", credentials);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var rejected = await client.PostAsJsonAsync("/api/auth/login", credentials);
        var problem = await rejected.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("TOO_MANY_REQUESTS", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.InRange(rejected.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);

        // Register shares the budget of login; the other endpoints are not limited.
        var register = await client.PostAsJsonAsync(
            "/api/auth/register", new { email = "an@mail.com", password = "Passw0rd!", fullName = "An" });
        var logout = await client.PostAsync("/api/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.TooManyRequests, register.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }
}
