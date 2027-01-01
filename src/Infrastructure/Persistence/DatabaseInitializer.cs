using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        var database = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        if (database.Provider == DatabaseProvider.Sqlite)
        {
            // The migrations are written for SQL Server, so SQLite builds its schema from the model.
            await db.Database.EnsureCreatedAsync(ct);
        }
        else if (database.MigrateOnStartup)
        {
            await db.Database.MigrateAsync(ct);
        }

        if (provider.GetRequiredService<IOptions<SeedOptions>>().Value.Enabled)
        {
            await provider.GetRequiredService<DbSeeder>().SeedAsync(ct);
        }
    }
}
