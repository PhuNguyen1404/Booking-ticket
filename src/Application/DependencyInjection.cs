using CinemaBooking.Application.Common;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        AddApplicationServices(services);

        services.AddOptions<BookingOptions>()
            .Bind(configuration.GetSection(BookingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    private static void AddApplicationServices(IServiceCollection services)
    {
        var implementations = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                && type.IsAssignableTo(typeof(IApplicationService)));

        foreach (var implementation in implementations)
        {
            services.AddScoped(implementation);

            foreach (var contract in implementation.GetInterfaces().Where(i => i != typeof(IApplicationService)))
            {
                // Resolved through the class so that one scope holds a single instance.
                services.AddScoped(contract, sp => sp.GetRequiredService(implementation));
            }
        }
    }
}
