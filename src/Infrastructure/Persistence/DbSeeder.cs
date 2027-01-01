using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Domain.Rules;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Infrastructure.Persistence;

public sealed class DbSeeder(
    AppDbContext db,
    TimeProvider timeProvider,
    IOptions<SeedOptions> options,
    IPasswordHasher passwordHasher,
    ILogger<DbSeeder> logger)
{
    private const long BasePriceVnd = 90_000;
    private const int SeededDays = 3;

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly int[] StartHoursVietnam = [10, 14, 19];

    public async Task SeedAsync(CancellationToken ct)
    {
        // Before the catalog check: an admin configured later must still be created.
        await SeedAdminAsync(ct);

        if (await db.Movies.AnyAsync(ct))
        {
            logger.LogInformation("Catalog already present, skipping catalog seed.");
            return;
        }

        await SeedCatalogAsync(ct);
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var email = options.Value.AdminEmail?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email))
        {
            return;
        }

        var password = options.Value.AdminPassword;
        if (string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Seed:AdminPassword not set; admin user not created.");
            return;
        }

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return;
        }

        db.Users.Add(new User
        {
            Email = email,
            FullName = "Administrator",
            PasswordHash = passwordHasher.Hash(password),
            Role = UserRole.Admin,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded the admin account.");
    }

    private async Task SeedCatalogAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var movies = CreateMovies(now);
        Auditorium[] auditoriums =
        [
            CreateAuditorium("Phòng 1", rows: "ABCDEFGH", seatsPerRow: 10, vipRows: "GH", now),
            CreateAuditorium("Phòng 2", rows: "ABCDEF", seatsPerRow: 12, vipRows: "F", now),
        ];

        db.Movies.AddRange(movies);
        db.Auditoriums.AddRange(auditoriums);
        db.Showtimes.AddRange(CreateShowtimes(movies, auditoriums, now));

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded the sample catalog.");
    }

    private static Movie[] CreateMovies(DateTime now) =>
    [
        new()
        {
            Title = "Chuyến Tàu Cuối Cùng",
            Description = "Những hành khách trên chuyến tàu đêm cuối cùng phải đối diện với lựa chọn của đời mình.",
            Genre = "Drama",
            DurationMinutes = 118,
            AgeRating = "T13",
            CreatedAt = now,
        },
        new()
        {
            Title = "Bầu Trời Thứ Bảy",
            Description = "Một phi hành đoàn đi tìm tín hiệu lạ phát ra từ rìa hệ mặt trời.",
            Genre = "Sci-Fi",
            DurationMinutes = 142,
            AgeRating = "T13",
            CreatedAt = now,
        },
        new()
        {
            Title = "Mèo Con Phiêu Lưu",
            Description = "Chú mèo nhỏ lạc khỏi nhà và kết bạn trên đường tìm lối về.",
            Genre = "Animation",
            DurationMinutes = 95,
            AgeRating = "P",
            CreatedAt = now,
        },
        new()
        {
            Title = "Đêm Không Ngủ",
            Description = "Cư dân một chung cư cũ không dám nhắm mắt khi tiếng gõ cửa vang lên lúc nửa đêm.",
            Genre = "Horror",
            DurationMinutes = 104,
            AgeRating = "T18",
            CreatedAt = now,
        },
    ];

    private static Auditorium CreateAuditorium(
        string name, string rows, int seatsPerRow, string vipRows, DateTime now) =>
        new()
        {
            Name = name,
            CreatedAt = now,
            Seats = rows
                .SelectMany(row => Enumerable.Range(1, seatsPerRow).Select(number => new Seat
                {
                    Row = row.ToString(),
                    Number = number,
                    Type = vipRows.Contains(row) ? SeatType.Vip : SeatType.Standard,
                }))
                .ToList(),
        };

    private static List<Showtime> CreateShowtimes(Movie[] movies, Auditorium[] auditoriums, DateTime now)
    {
        var todayInVietnam = now.Add(VietnamOffset).Date;
        var showtimes = new List<Showtime>();

        for (var day = 1; day <= SeededDays; day++)
        {
            foreach (var auditorium in auditoriums)
            {
                foreach (var hour in StartHoursVietnam)
                {
                    var movie = movies[showtimes.Count % movies.Length];
                    var startsAt = todayInVietnam.AddDays(day).AddHours(hour) - VietnamOffset;
                    var showtime = new Showtime
                    {
                        Movie = movie,
                        Auditorium = auditorium,
                        StartsAt = startsAt,
                        EndsAt = ShowtimeRules.EndsAt(startsAt, movie.DurationMinutes),
                        BasePriceVnd = BasePriceVnd,
                        CreatedAt = now,
                    };
                    showtime.Seats = ShowtimeRules.CreateSeats(showtime, auditorium.Seats);
                    showtimes.Add(showtime);
                }
            }
        }

        return showtimes;
    }
}
