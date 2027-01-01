using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaBooking.Tests.Bookings;

/// <summary>SQLite cannot show how SQL Server locks rows, so the race is run against the real server.</summary>
public sealed class SqlServerConcurrencyTests
{
    private const int Contenders = 20;

    [SqlServerFact]
    public async Task Parallel_holds_of_one_seat_have_exactly_one_winner()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionStringVariable)
            + $";Database=cb_test_{Guid.NewGuid():N}";

        try
        {
            using var factory = new CinemaApiFactory();
            UseSqlServer(factory, connectionString);

            var clients = new List<HttpClient>();
            for (var i = 0; i < Contenders; i++)
            {
                clients.Add(await AuthHelper.CreateCustomerClientAsync(factory));
            }

            var showtimeId = (await TestData.CreateShowtimeAsync(
                factory, factory.Clock.GetUtcNow().UtcDateTime.AddDays(5))).Id;
            var seatIds = await TestData.SeatIdsAsync(factory, showtimeId, SeatType.Standard, 1);

            var responses = await Task.WhenAll(clients.Select(
                client => client.PostAsJsonAsync("/api/bookings", new { showtimeId, seatIds })));

            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
            var losers = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
            Assert.Equal(Contenders - 1, losers.Count);
            foreach (var loser in losers)
            {
                var problem = await loser.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("SEAT_UNAVAILABLE", problem.GetProperty("code").GetString());
            }

            Assert.Equal(1, await factory.ExecuteDbAsync(db => db.Bookings.CountAsync()));
            Assert.Equal(1, await factory.ExecuteDbAsync(db => db.BookingSeats.CountAsync()));
        }
        finally
        {
            // A context of its own, so that the database is dropped even if the host failed to start.
            await using var db = new AppDbContext(
                new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options);
            await db.Database.EnsureDeletedAsync();
        }
    }

    // CinemaApiFactory needs a SQLite connection string of its own, so the provider is swapped in the services.
    private static void UseSqlServer(CinemaApiFactory factory, string connectionString) =>
        factory.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(
                options => options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3)));
            services.Configure<DatabaseOptions>(options =>
            {
                options.Provider = DatabaseProvider.SqlServer;
                options.MigrateOnStartup = true;
            });
        });
}
