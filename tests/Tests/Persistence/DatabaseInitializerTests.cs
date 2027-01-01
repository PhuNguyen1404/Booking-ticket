using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure;
using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Infrastructure.Persistence.Seed;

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

        var movies = await db.Movies.AsNoTracking().Include(m => m.Cast).ToListAsync();
        Assert.Equal(TopMovies.All.Count, movies.Count);
        foreach (var seed in TopMovies.All)
        {
            var movie = Assert.Single(movies, m => m.OriginalTitle == seed.OriginalTitle);
            Assert.Equal(
                (seed.Title, seed.ReleaseYear, seed.DurationMinutes, seed.AgeRating, seed.Genre),
                (movie.Title, movie.ReleaseYear, movie.DurationMinutes, movie.AgeRating, movie.Genre));
            Assert.Equal(seed.Director, movie.Director);
            Assert.Equal(seed.ImdbRating, movie.ImdbRating);

            Assert.NotNull(movie.Description);
            Assert.Equal(seed.Description.Tagline, movie.Description.Tagline);
            Assert.Equal(seed.Description.Synopsis, movie.Description.Synopsis);
            Assert.Equal(seed.Description.Themes, movie.Description.Themes);
            Assert.Equal(seed.Description.Highlights, movie.Description.Highlights);

            var cast = movie.Cast.OrderBy(c => c.BillingOrder).ToList();
            Assert.NotEmpty(cast);
            Assert.Equal(Enumerable.Range(1, seed.Cast.Count), cast.Select(c => c.BillingOrder));
            Assert.Equal(
                seed.Cast.Select(c => (c.ActorName, c.CharacterName, c.CharacterDescription)),
                cast.Select(c => (c.ActorName, c.CharacterName, c.CharacterDescription)));
        }

        Assert.Equal(TopMovies.All.Sum(m => m.Cast.Count), await db.MovieCastMembers.CountAsync());

        string[] fictionalTitles =
            ["Chuyến Tàu Cuối Cùng", "Bầu Trời Thứ Bảy", "Mèo Con Phiêu Lưu", "Đêm Không Ngủ"];
        Assert.DoesNotContain(movies, m => fictionalTitles.Contains(m.Title));

        var shawshank = Assert.Single(movies, m => m.OriginalTitle == "The Shawshank Redemption");
        Assert.Equal(
            (1994, 142, "Frank Darabont"),
            (shawshank.ReleaseYear, shawshank.DurationMinutes, shawshank.Director));
        var lead = shawshank.Cast.OrderBy(c => c.BillingOrder).First();
        Assert.Equal(("Tim Robbins", "Andy Dufresne"), (lead.ActorName, lead.CharacterName));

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

        Assert.All(movies, m => Assert.Contains(showtimes, s => s.MovieId == m.Id));
        var durations = movies.ToDictionary(m => m.Id, m => m.DurationMinutes);
        foreach (var room in showtimes.GroupBy(s => s.AuditoriumId))
        {
            var ordered = room.OrderBy(s => s.StartsAt).ToList();
            foreach (var (previous, next) in ordered.Zip(ordered.Skip(1)))
            {
                // Ends after the film and the 15 minutes of cleaning.
                Assert.True(previous.StartsAt.AddMinutes(durations[previous.MovieId] + 15) <= next.StartsAt);
            }
        }

        Assert.Equal(9 * (80 + 72), showtimes.Sum(s => s.Seats.Count));
        Assert.All(showtimes.SelectMany(s => s.Seats), s => Assert.Equal(SeatStatus.Available, s.Status));
        Assert.Equal(
            [90_000L, 110_000L],
            showtimes.SelectMany(s => s.Seats).Select(s => s.PriceVnd).Distinct().Order());
    }

    [Fact]
    public void Seed_data_lists_the_imdb_top_ten_in_rank_order()
    {
        Assert.Equal(
            [
                "The Shawshank Redemption",
                "The Godfather",
                "The Dark Knight",
                "The Godfather Part II",
                "The Lord of the Rings: The Return of the King",
                "12 Angry Men",
                "Schindler's List",
                "The Lord of the Rings: The Fellowship of the Ring",
                "Pulp Fiction",
                "The Lord of the Rings: The Two Towers",
            ],
            TopMovies.All.Select(m => m.OriginalTitle));
    }

    [Fact]
    public void Seed_data_follows_the_content_limits()
    {
        Assert.All(TopMovies.All, movie =>
        {
            var description = movie.Description;
            AssertText(description.Tagline, 160);
            AssertText(description.Synopsis, 2000);

            var paragraphs = description.Synopsis.Split("\n\n");
            Assert.InRange(paragraphs.Length, 2, 3);
            Assert.All(paragraphs, p => Assert.False(string.IsNullOrWhiteSpace(p)));

            Assert.InRange(description.Themes.Count, 3, 5);
            Assert.All(description.Themes, theme =>
            {
                AssertText(theme, 30);
                Assert.Equal(theme.ToLowerInvariant(), theme);
            });

            Assert.InRange(description.Highlights.Count, 3, 4);
            Assert.All(description.Highlights, highlight => AssertText(highlight, 160));

            Assert.True(movie.Cast.Count >= 5);
            Assert.All(movie.Cast, member => AssertText(member.CharacterDescription, 500));
        });

        static void AssertText(string text, int maxLength)
        {
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.InRange(text.Length, 1, maxLength);
        }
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
