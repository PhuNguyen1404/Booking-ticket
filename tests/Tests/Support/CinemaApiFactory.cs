using CinemaBooking.Infrastructure.Persistence;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace CinemaBooking.Tests.Support;

/// <summary>The real API on a private in-memory SQLite database with a controllable clock.</summary>
public sealed class CinemaApiFactory : WebApplicationFactory<Program>
{
    private readonly List<Action<Dictionary<string, string?>>> _settingActions = [];
    private readonly List<Action<IServiceCollection>> _serviceActions = [];
    private SqliteConnection? _keepAlive;
    private bool _hostCreated;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public void Configure(Action<Dictionary<string, string?>> settings)
    {
        ThrowIfHostCreated();
        _settingActions.Add(settings);
    }

    public void ConfigureServices(Action<IServiceCollection> services)
    {
        ThrowIfHostCreated();
        _serviceActions.Add(services);
    }

    public async Task ExecuteDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<T> ExecuteDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _hostCreated = true;

        var settings = new Dictionary<string, string?>
        {
            ["Database:Provider"] = "Sqlite",
            ["ConnectionStrings:Default"] = $"Data Source=file:cb-{Guid.NewGuid():N}?mode=memory&cache=shared",
            ["Seed:Enabled"] = "true",
            ["Seed:AdminEmail"] = "admin@test.local",
            ["Seed:AdminPassword"] = "Admin#12345",
            // Not a secret: a throwaway key that only tests use.
            ["Jwt:SigningKey"] = "test-signing-key-only-for-automated-tests-0123456789",
            ["RateLimiting:AuthPermitPerMinute"] = "1000",
            ["Booking:ExpirySweepEnabled"] = "false",
        };
        foreach (var configure in _settingActions)
        {
            configure(settings);
        }

        // UseSetting makes the values visible to Program while it is still registering services.
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.UseEnvironment("Testing");

        // The in-memory database lives as long as one connection stays open.
        _keepAlive = new SqliteConnection(settings["ConnectionStrings:Default"]);
        _keepAlive.Open();

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            foreach (var configure in _serviceActions)
            {
                configure(services);
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        // The host goes first because it may still be using the database.
        base.Dispose(disposing);

        if (disposing && _keepAlive is not null)
        {
            SqliteConnection.ClearPool(_keepAlive);
            _keepAlive.Dispose();
        }
    }

    private void ThrowIfHostCreated()
    {
        if (_hostCreated)
        {
            throw new InvalidOperationException("Configure the factory before the host is created.");
        }
    }
}
