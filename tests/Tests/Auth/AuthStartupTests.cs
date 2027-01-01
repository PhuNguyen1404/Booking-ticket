using System.Collections.Concurrent;
using System.Net;

using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Tests.Support;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CinemaBooking.Tests.Auth;

public sealed class AuthStartupTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789012345678901234567890")]
    public void A_missing_or_short_signing_key_stops_the_host(string? signingKey)
    {
        using var factory = new CinemaApiFactory();
        factory.Configure(d =>
        {
            if (signingKey is null)
            {
                d.Remove("Jwt:SigningKey");
            }
            else
            {
                d["Jwt:SigningKey"] = signingKey;
            }
        });

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Jwt:SigningKey", exception.Message);
    }

    [Fact]
    public void A_signing_key_of_32_bytes_is_accepted()
    {
        using var factory = new CinemaApiFactory();
        factory.Configure(d => d["Jwt:SigningKey"] = "01234567890123456789012345678901");

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Theory]
    [InlineData("Jwt:LifetimeMinutes", "0")]
    [InlineData("Jwt:LifetimeMinutes", "1441")]
    [InlineData("RateLimiting:AuthPermitPerMinute", "0")]
    public void An_out_of_range_auth_setting_stops_the_host(string key, string value)
    {
        using var factory = new CinemaApiFactory();
        factory.Configure(d => d[key] = value);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(key, exception.Message);
    }

    [Fact]
    public async Task The_configured_admin_is_created_once_and_can_sign_in()
    {
        using var factory = new CinemaApiFactory();
        var admin = await AuthHelper.CreateAdminClientAsync(factory);

        // What a restart against the same database runs.
        await DatabaseInitializer.InitializeAsync(factory.Services, CancellationToken.None);

        var users = await factory.ExecuteDbAsync(db => db.Users.AsNoTracking().ToListAsync());
        var user = Assert.Single(users);
        Assert.Equal("admin@test.local", user.Email);
        Assert.Equal("Administrator", user.FullName);
        Assert.Equal(UserRole.Admin, user.Role);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Without_an_admin_password_no_admin_is_created_and_a_warning_is_logged()
    {
        using var logs = new CapturingLoggerProvider();
        using var factory = new CinemaApiFactory();
        factory.Configure(d => d["Seed:AdminPassword"] = "");
        factory.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(logs));

        var userCount = await factory.ExecuteDbAsync(db => db.Users.CountAsync());

        Assert.Equal(0, userCount);
        Assert.Contains(
            (LogLevel.Warning, "Seed:AdminPassword not set; admin user not created."), logs.Entries);
    }

    [Theory]
    [InlineData(19, 2067, true)]
    [InlineData(19, 1555, true)]
    [InlineData(19, 787, false)]
    [InlineData(5, 5, false)]
    public void Only_unique_and_primary_key_violations_are_unique_violations(
        int errorCode, int extendedErrorCode, bool expected)
    {
        var classifier = new DbErrorClassifier();
        var exception = new SqliteException("failed", errorCode, extendedErrorCode);

        Assert.Equal(expected, classifier.IsUniqueViolation(exception));
        Assert.Equal(expected, classifier.IsUniqueViolation(new DbUpdateException("save failed", exception)));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<(LogLevel, string)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }
}
