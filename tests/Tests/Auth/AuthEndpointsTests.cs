using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using CinemaBooking.Api.Auth;
using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Auth;
using CinemaBooking.Tests.Support;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaBooking.Tests.Auth;

public sealed class AuthEndpointsTests
{
    private const string Password = "Passw0rd!";

    [Fact]
    public async Task Register_creates_a_customer_with_a_normalized_email_and_a_hashed_password()
    {
        using var factory = new CinemaApiFactory();

        var response = await RegisterAsync(factory.CreateClient(), "  An@Mail.COM ", Password, " An ");
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/auth/me", response.Headers.Location?.ToString());
        Assert.Equal("an@mail.com", body.GetProperty("email").GetString());
        Assert.Equal("An", body.GetProperty("fullName").GetString());
        Assert.Equal("Customer", body.GetProperty("role").GetString());
        Assert.False(body.TryGetProperty("passwordHash", out _));
        var user = await factory.ExecuteDbAsync(db => db.Users.SingleAsync(u => u.Email == "an@mail.com"));
        Assert.Equal(body.GetProperty("id").GetInt32(), user.Id);
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.True(factory.Services.GetRequiredService<IPasswordHasher>().Verify(user.PasswordHash, Password));
    }

    [Fact]
    public async Task Register_with_a_taken_email_in_another_case_returns_email_taken()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        (await RegisterAsync(client, "an@mail.com", Password, "An")).EnsureSuccessStatusCode();

        var response = await RegisterAsync(client, "AN@mail.com", Password, "An");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "EMAIL_TAKEN");
        Assert.Equal(1, await factory.ExecuteDbAsync(db => db.Users.CountAsync(u => u.Email == "an@mail.com")));
    }

    [Theory]
    [InlineData("abc", Password, "An", "email")]
    [InlineData("an@mail.com", "Pass0r!", "An", "password")]
    [InlineData("an@mail.com", Password, "", "fullName")]
    [InlineData("an@mail.com", Password, "   ", "fullName")]
    public async Task Register_with_invalid_data_names_the_field(
        string email, string password, string fullName, string field)
    {
        using var factory = new CinemaApiFactory();

        var response = await RegisterAsync(factory.CreateClient(), email, password, fullName);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = problem.GetProperty("errors").EnumerateObject().Select(e => e.Name);
        Assert.Equal([field], errors);
    }

    [Fact]
    public async Task Login_returns_a_token_and_a_cookie_that_both_authenticate_me()
    {
        using var factory = new CinemaApiFactory();
        var client = CreateCookielessClient(factory);
        (await RegisterAsync(client, "an@mail.com", Password, "An")).EnsureSuccessStatusCode();

        var response = await LoginAsync(client, " AN@mail.com ", Password);
        var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = body.GetProperty("accessToken").GetString()!;
        Assert.Equal(
            factory.Clock.GetUtcNow().UtcDateTime.AddMinutes(60), body.GetProperty("expiresAt").GetDateTime());
        Assert.Equal("an@mail.com", body.GetProperty("user").GetProperty("email").GetString());

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.StartsWith($"cb_access={token.ToLowerInvariant()};", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api", cookie);
        Assert.Contains("expires=tue, 01 jan 2030 01:00:00 gmt", cookie);

        var byCookie = await GetMeAsync(client, cookie: token);
        var byBearer = await GetMeAsync(client, bearer: token);

        Assert.Equal(HttpStatusCode.OK, byCookie.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byBearer.StatusCode);
        Assert.Equal("an@mail.com", (await ReadJsonAsync(byCookie)).GetProperty("email").GetString());
        Assert.Equal("an@mail.com", (await ReadJsonAsync(byBearer)).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_the_same_invalid_credentials()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        (await RegisterAsync(client, "an@mail.com", Password, "An")).EnsureSuccessStatusCode();

        var wrongPassword = await LoginAsync(client, "an@mail.com", "Wrong-password");
        var unknownEmail = await LoginAsync(client, "nobody@mail.com", "Wrong-password");

        var first = await AssertProblemAsync(wrongPassword, HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        var second = await AssertProblemAsync(unknownEmail, HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        Assert.Equal(WithoutTraceId(first), WithoutTraceId(second));
        Assert.False(wrongPassword.Headers.Contains("Set-Cookie"));
        Assert.False(unknownEmail.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Login_with_an_unknown_email_still_verifies_a_password_hash()
    {
        var hasher = new CountingPasswordHasher();
        using var factory = new CinemaApiFactory();
        factory.ConfigureServices(s =>
        {
            s.RemoveAll<IPasswordHasher>();
            s.AddSingleton<IPasswordHasher>(hasher);
        });

        var response = await LoginAsync(factory.CreateClient(), "nobody@mail.com", Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, hasher.VerifyCount);
    }

    [Fact]
    public async Task Me_without_a_token_returns_unauthorized()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/auth/me");

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task A_tampered_token_returns_unauthorized()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;

        // The first signature character, because the last one also carries unused padding bits.
        var index = token.LastIndexOf('.') + 1;
        var tampered = token[..index] + (token[index] == 'A' ? 'B' : 'A') + token[(index + 1)..];
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tampered);
        var response = await client.GetAsync("/api/auth/me");

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task A_token_expires_by_the_application_clock()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);

        factory.Clock.Advance(TimeSpan.FromMinutes(59));
        var beforeExpiry = await client.GetAsync("/api/auth/me");
        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var afterExpiry = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, beforeExpiry.StatusCode);
        await AssertProblemAsync(afterExpiry, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task A_bad_authorization_header_is_not_rescued_by_a_valid_cookie()
    {
        using var factory = new CinemaApiFactory();
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);
        var token = customer.DefaultRequestHeaders.Authorization!.Parameter!;

        var response = await GetMeAsync(CreateCookielessClient(factory), bearer: "not-a-token", cookie: token);

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Me_for_a_deleted_account_returns_unauthorized()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory, "gone@mail.com");
        await factory.ExecuteDbAsync(db => db.Users.Where(u => u.Email == "gone@mail.com").ExecuteDeleteAsync());

        var response = await client.GetAsync("/api/auth/me");

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Admin_policy_accepts_only_the_admin_role()
    {
        using var factory = new CinemaApiFactory();
        factory.ConfigureServices(s => s.AddControllers().AddApplicationPart(typeof(AdminProbeController).Assembly));
        var admin = await AuthHelper.CreateAdminClientAsync(factory);
        var customer = await AuthHelper.CreateCustomerClientAsync(factory);

        var asAdmin = await admin.GetAsync("/__test/admin");
        var asCustomer = await customer.GetAsync("/__test/admin");
        var anonymous = await factory.CreateClient().GetAsync("/__test/admin");

        Assert.Equal(HttpStatusCode.NoContent, asAdmin.StatusCode);
        await AssertProblemAsync(asCustomer, HttpStatusCode.Forbidden, "FORBIDDEN");
        await AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Logout_clears_the_cookie()
    {
        using var factory = new CinemaApiFactory();
        var client = await AuthHelper.CreateCustomerClientAsync(factory);
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add("Cookie", $"cb_access={token}");

        var response = await CreateCookielessClient(factory).SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.StartsWith("cb_access=;", cookie);
        Assert.Contains("expires=thu, 01 jan 1970", cookie);
        Assert.Contains("path=/api", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    private static HttpClient CreateCookielessClient(CinemaApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static Task<HttpResponseMessage> RegisterAsync(
        HttpClient client, string email, string password, string fullName) =>
        client.PostAsJsonAsync("/api/auth/register", new { email, password, fullName });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<HttpResponseMessage> GetMeAsync(
        HttpClient client, string? bearer = null, string? cookie = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"cb_access={cookie}");
        }

        return await client.SendAsync(request);
    }

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadJsonAsync(response);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.False(problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));

        return problem;
    }

    private static string WithoutTraceId(JsonElement problem)
    {
        var node = JsonNode.Parse(problem.GetRawText())!.AsObject();
        node.Remove("traceId");

        return node.ToJsonString();
    }

    private sealed class CountingPasswordHasher : IPasswordHasher
    {
        private readonly PasswordHasher _inner = new();
        private int _verifyCount;

        public int VerifyCount => _verifyCount;

        public string Hash(string password) => _inner.Hash(password);

        public bool Verify(string hash, string password)
        {
            Interlocked.Increment(ref _verifyCount);

            return _inner.Verify(hash, password);
        }
    }
}

/// <summary>Only registered by the admin policy test.</summary>
[ApiController]
[Route("__test/admin")]
public sealed class AdminProbeController : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthPolicies.Admin)]
    public IActionResult Get() => NoContent();
}
