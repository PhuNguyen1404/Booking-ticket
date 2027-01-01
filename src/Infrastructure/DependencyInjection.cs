using CinemaBooking.Application.Abstractions;
using CinemaBooking.Infrastructure.Auth;
using CinemaBooking.Infrastructure.Payments;
using CinemaBooking.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaBooking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var databaseSection = configuration.GetSection("Database");
        var provider = ReadDatabaseOptions(databaseSection).Provider;

        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Configuration 'ConnectionStrings:Default' is required.");
        }

        services.AddDbContext<AppDbContext>(options =>
        {
            if (provider == DatabaseProvider.Sqlite)
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3));
            }
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<DatabaseOptions>(databaseSection);
        services.Configure<SeedOptions>(configuration.GetSection("Seed"));
        services.AddScoped<DbSeeder>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services.AddSingleton<IDbErrorClassifier, DbErrorClassifier>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

        return services;
    }

    private static DatabaseOptions ReadDatabaseOptions(IConfigurationSection section)
    {
        const string invalidProvider = "Configuration 'Database:Provider' must be SqlServer or Sqlite.";

        DatabaseOptions options;
        try
        {
            options = section.Get<DatabaseOptions>() ?? new DatabaseOptions();
        }
        catch (InvalidOperationException ex)
            when (ex.Message.Contains("Database:Provider", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(invalidProvider, ex);
        }

        // The binder also accepts numbers such as "7", which name no provider.
        return Enum.IsDefined(options.Provider) ? options : throw new InvalidOperationException(invalidProvider);
    }
}
