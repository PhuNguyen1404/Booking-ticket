using CinemaBooking.Infrastructure.Persistence;
using CinemaBooking.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CinemaBooking.Tests.Persistence;

/// <summary>The data conversion is T-SQL, so it is proven against a real SQL Server.</summary>
public sealed class MovieDescriptionMigrationTests
{
    // The second text holds the characters a hand-built JSON string would break on.
    private const string PlainText = "Mô tả cũ";
    private const string AwkwardText = "Dòng \"một\" \\ hai / ba\nDòng sau";

    [SqlServerFact]
    public async Task Add_movie_details_moves_the_old_description_into_the_synopsis_and_back()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionStringVariable)
            + $";Database=cb_test_{Guid.NewGuid():N}";
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options);

        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("InitialCreate");
            foreach (var description in new[] { PlainText, AwkwardText, null })
            {
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO Movies (Title, Description, Genre, DurationMinutes, AgeRating, CreatedAt)
                    VALUES (N'Phim cũ', {description}, N'Drama', 100, N'P', SYSUTCDATETIME())
                    """);
            }

            await migrator.MigrateAsync();

            var movies = await db.Movies.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
            Assert.Equal(3, movies.Count);
            foreach (var (movie, synopsis) in movies.Take(2).Zip([PlainText, AwkwardText]))
            {
                Assert.NotNull(movie.Description);
                Assert.Equal(synopsis, movie.Description.Synopsis);
                Assert.Equal("", movie.Description.Tagline);
                Assert.Empty(movie.Description.Themes);
                Assert.Empty(movie.Description.Highlights);
            }

            Assert.Null(movies[2].Description);

            await migrator.MigrateAsync("InitialCreate");

            var columns = await db.Database
                .SqlQuery<string?>($"SELECT Description AS Value FROM Movies ORDER BY Id")
                .ToListAsync();
            Assert.Equal([PlainText, AwkwardText, null], columns);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
