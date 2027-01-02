using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using CinemaBooking.Domain.Entities;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Tests.Api;

public sealed class CombosEndpointsTests
{
    private const string CombosUrl = "/api/combos";

    [Fact]
    public async Task Anonymous_callers_get_the_seeded_combos_on_sale_cheapest_first()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        // Cheaper than every seeded combo, so it would come first if hidden combos were listed.
        await AddAsync(factory, "Hidden", 1_000, isActive: false);

        var response = await client.GetAsync(CombosUrl);
        var combos = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            DbSeeder.Combos.OrderBy(c => c.PriceVnd)
                .Select(c => (c.Name, (string?)c.Description, c.PriceVnd, (string?)null)),
            combos.EnumerateArray().Select(c => (
                c.GetProperty("name").GetString()!,
                c.GetProperty("description").GetString(),
                c.GetProperty("priceVnd").GetInt64(),
                c.GetProperty("imageUrl").GetString())));
        Assert.All(combos.EnumerateArray(), c => Assert.True(c.GetProperty("id").GetInt32() > 0));
    }

    [Fact]
    public async Task List_orders_equal_prices_by_id_and_stops_at_fifty()
    {
        using var factory = new CinemaApiFactory();
        var client = factory.CreateClient();
        await factory.ExecuteDbAsync(async db =>
        {
            // Names run backwards, so that ordering by name would differ from ordering by id.
            for (var i = 60; i > 0; i--)
            {
                db.Combos.Add(new Combo { Name = $"Cheap {i:D2}", PriceVnd = 1_000 });
                await db.SaveChangesAsync();
            }
        });
        var expected = await factory.ExecuteDbAsync(db => db.Combos
            .Where(c => c.PriceVnd == 1_000)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .Take(50)
            .ToListAsync());

        var combos = await client.GetFromJsonAsync<JsonElement>(CombosUrl);

        Assert.Equal(expected, combos.EnumerateArray().Select(c => c.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task Seeding_again_adds_combos_only_when_there_are_none_even_with_movies_present()
    {
        using var factory = new CinemaApiFactory();
        _ = factory.CreateClient();
        var movies = await factory.ExecuteDbAsync(db => db.Movies.CountAsync());

        await SeedAsync(factory);
        var afterSecondSeed = await factory.ExecuteDbAsync(db => db.Combos.CountAsync());
        await factory.ExecuteDbAsync(db => db.Combos.ExecuteDeleteAsync());
        await SeedAsync(factory);

        Assert.Equal(DbSeeder.Combos.Length, afterSecondSeed);
        var stored = await factory.ExecuteDbAsync(db => db.Combos.AsNoTracking().ToListAsync());
        Assert.Equal(
            DbSeeder.Combos.Select(c => c.Name).Order(StringComparer.Ordinal),
            stored.Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.All(stored, c =>
        {
            Assert.True(c.IsActive);
            Assert.Equal(factory.Clock.GetUtcNow().UtcDateTime, c.CreatedAt);
            Assert.Equal(c.CreatedAt, c.UpdatedAt);
        });
        Assert.Equal(movies, await factory.ExecuteDbAsync(db => db.Movies.CountAsync()));
    }

    private static async Task SeedAsync(CinemaApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(CancellationToken.None);
    }

    private static Task AddAsync(CinemaApiFactory factory, string name, long priceVnd, bool isActive) =>
        factory.ExecuteDbAsync(async db =>
        {
            db.Combos.Add(new Combo { Name = name, PriceVnd = priceVnd, IsActive = isActive });
            await db.SaveChangesAsync();
        });
}
