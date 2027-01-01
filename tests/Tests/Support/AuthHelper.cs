using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CinemaBooking.Tests.Support;

public static class AuthHelper
{
    private const string CustomerPassword = "Passw0rd!";

    /// <summary>Registers a customer and returns a client that sends its bearer token.</summary>
    public static async Task<HttpClient> CreateCustomerClientAsync(CinemaApiFactory f, string? email = null)
    {
        email ??= $"u-{Guid.NewGuid():N}@test.local";
        var client = f.CreateClient();

        var registered = await client.PostAsJsonAsync(
            "/api/auth/register", new { email, password = CustomerPassword, fullName = "Test Customer" });
        registered.EnsureSuccessStatusCode();

        return await SignInAsync(client, email, CustomerPassword);
    }

    /// <summary>A client that sends the bearer token of the admin seeded by the factory settings.</summary>
    public static Task<HttpClient> CreateAdminClientAsync(CinemaApiFactory f) =>
        SignInAsync(f.CreateClient(), "admin@test.local", "Admin#12345");

    private static async Task<HttpClient> SignInAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());

        return client;
    }
}
