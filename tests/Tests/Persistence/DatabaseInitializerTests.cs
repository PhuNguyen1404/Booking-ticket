using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure;
using CinemaBooking.Infrastructure.Persistence;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace CinemaBooking.Tests.Persistence;

public sealed class DatabaseInitializerTests
{
    [Fact]
    public async Task Initialize_twice_seeds_the_sample_catalog_once()
    {
        var connectionString = $"Data Source=file:init-{Guid.NewGuid():N}?mode=memory&cache=shared";

        // The shared in-memory database lives as long as one connection stays open.
        await using var keepAlive = new SqliteConnection(connectionString);
        await keepAlive.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        // 20:00 UTC is already the next day in Vietnam, so the seeded days are 3, 4 and 5 January.
        services.AddSingleton<TimeProvider>(
            new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 20, 0, 0, TimeSpan.Zero)));
        services.AddInfrastructure(Configuration(
            ("Database:Provider", "Sqlite"),
            ("ConnectionStrings:Default", connectionString),
            ("Seed:Enabled", "true")));
        await using var provider = services.BuildServiceProvider();

        await DatabaseInitializer.InitializeAsync(provider, CancellationToken.None);
        await DatabaseInitializer.InitializeAsync(provider, CancellationToken.None);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(4, await db.Movies.CountAsync());

        var auditoriums = await db.Auditoriums
            .OrderBy(a => a.Name)
            .Select(a => new
            {
                a.Name,
                Seats = a.Seats.Count,
                Vip = a.Seats.Count(s => s.Type == SeatType.Vip),
            })
            .ToListAsync();
        Assert.Equal(
            [("Phòng 1", 80, 20), ("Phòng 2", 72, 12)],
            auditoriums.Select(a => (a.Name, a.Seats, a.Vip)));

        var showtimes = await db.Showtimes.AsNoTracking().Include(s => s.Seats).ToListAsync();
        var expectedStarts = new[] { 3, 4, 5 }
            .SelectMany(day => new[] { 3, 7, 12 }
                .Select(hour => new DateTime(2030, 1, day, hour, 0, 0, DateTimeKind.Utc)))
            .SelectMany(start => new[] { start, start });
        Assert.Equal(expectedStarts, showtimes.Select(s => s.StartsAt).Order());
        Assert.All(showtimes, s => Assert.Equal(DateTimeKind.Utc, s.StartsAt.Kind));

        Assert.Equal(9 * (80 + 72), showtimes.Sum(s => s.Seats.Count));
        Assert.All(showtimes.SelectMany(s => s.Seats), s => Assert.Equal(SeatStatus.Available, s.Status));
        Assert.Equal(
            [90_000L, 110_000L],
            showtimes.SelectMany(s => s.Seats).Select(s => s.PriceVnd).Distinct().Order());
    }

    [Fact]
    public void Add_infrastructure_requires_a_connection_string()
    {
        var configuration = Configuration(("Database:Provider", "SqlServer"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddInfrastructure(configuration));

        Assert.Contains("ConnectionStrings:Default", exception.Message);
    }

    [Theory]
    [InlineData("Oracle")]
    [InlineData("7")]
    public void Add_infrastructure_rejects_an_unknown_provider(string provider)
    {
        var configuration = Configuration(
            ("Database:Provider", provider),
            ("ConnectionStrings:Default", "Data Source=unused.db"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddInfrastructure(configuration));

        Assert.Contains("Database:Provider", exception.Message);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();
}
