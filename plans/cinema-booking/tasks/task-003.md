---
id: task-003
title: Domain entities, EF Core persistence, initial migration and seed
group: 1
depends_on: [task-001]
files:
  - src/Domain/Entities/User.cs   # new
  - src/Domain/Entities/Movie.cs   # new
  - src/Domain/Entities/Auditorium.cs   # new
  - src/Domain/Entities/Seat.cs   # new
  - src/Domain/Entities/Showtime.cs   # new
  - src/Domain/Entities/ShowtimeSeat.cs   # new
  - src/Domain/Entities/Booking.cs   # new
  - src/Domain/Entities/BookingSeat.cs   # new
  - src/Domain/Entities/Payment.cs   # new
  - src/Domain/Enums/UserRole.cs   # new
  - src/Domain/Enums/SeatType.cs   # new
  - src/Domain/Enums/SeatStatus.cs   # new
  - src/Domain/Enums/BookingStatus.cs   # new
  - src/Domain/Enums/PaymentStatus.cs   # new
  - src/Domain/Enums/PaymentOutcome.cs   # new
  - src/Domain/Rules/PricingRules.cs   # new
  - src/Domain/Rules/ShowtimeRules.cs   # new
  - src/Application/Abstractions/IAppDbContext.cs   # new
  - src/Infrastructure/DependencyInjection.cs   # new
  - src/Infrastructure/Persistence/AppDbContext.cs   # new
  - src/Infrastructure/Persistence/AppDbContextFactory.cs   # new
  - src/Infrastructure/Persistence/DatabaseOptions.cs   # new
  - src/Infrastructure/Persistence/SeedOptions.cs   # new
  - src/Infrastructure/Persistence/DbSeeder.cs   # new
  - src/Infrastructure/Persistence/DatabaseInitializer.cs   # new
  - src/Infrastructure/Persistence/Configurations/UserConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/MovieConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/AuditoriumConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/SeatConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/ShowtimeConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/ShowtimeSeatConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/BookingConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/BookingSeatConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/PaymentConfiguration.cs   # new
  - src/Infrastructure/Persistence/Migrations/   # new
  - tests/Tests/Domain/DomainRulesTests.cs   # new
  - tests/Tests/Persistence/DatabaseInitializerTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Viết toàn bộ entity và quy tắc thuần của Domain, lớp persistence EF Core chạy được trên SQL Server và SQLite,
migration `InitialCreate` cho SQL Server và seeder dữ liệu mẫu idempotent.

## Definition of Done
- [x] `Booking.EffectiveStatus` và `ShowtimeSeat.EffectiveStatus`, `PricingRules.PriceFor` đúng như TC-1, TC-2 (test trong `DomainRulesTests`).
- [x] Migration `InitialCreate` ở `src/Infrastructure/Persistence/Migrations/` tạo đủ 9 bảng, khóa, unique, index như SYSTEM-CONTEXT.md § Schema; `has-pending-model-changes` báo không có thay đổi (TC-3).
- [x] `DatabaseInitializer.InitializeAsync` với SQLite in-memory + `Seed:Enabled=true` tạo 4 phim, 2 phòng (80 và 72 ghế, có ghế Vip) và suất chiếu 3 ngày tới; gọi lần hai không tạo trùng (TC-4).
- [x] `AddInfrastructure` ném `InvalidOperationException` có chữ `ConnectionStrings:Default` khi Provider=SqlServer mà thiếu connection string; Provider không hợp lệ (`Oracle`) ném lỗi có chữ `Database:Provider` (TC-5).

## Wiring
- Adds: `AddInfrastructure(IServiceCollection, IConfiguration)`, `DatabaseInitializer.InitializeAsync(IServiceProvider, CancellationToken)`.
- Called from: `src/Api/Program.cs` — task-004 (cùng group) gọi cả hai.
- Reachable from: mọi request API; migration không có call site (chạy bằng `dotnet-ef` hoặc `MigrateOnStartup`).

## Context
**Entity** (Domain, không attribute EF; class `sealed` với `{ get; set; }`, string bắt buộc dùng `required`):
- Cột như SYSTEM-CONTEXT.md § Schema. Navigation: `Auditorium.Seats`, `Movie.Showtimes`, `Showtime.Movie`,
  `Showtime.Auditorium`, `Showtime.Seats` (`ICollection<ShowtimeSeat>`), `ShowtimeSeat.Showtime`, `ShowtimeSeat.Seat`,
  `ShowtimeSeat.Booking` (nullable), `Booking.User`, `Booking.Showtime`, `Booking.Seats` (`ICollection<BookingSeat>`),
  `Booking.Payments`, `BookingSeat.Booking`, `BookingSeat.Seat`, `Payment.Booking`. Collection khởi tạo `= []`.
  Navigation bắt buộc khai báo `= null!`.
- `Booking.EffectiveStatus(DateTime utcNow)`: `Status == Pending && ExpiresAt < utcNow` → `Expired`, ngược lại `Status`.
- `ShowtimeSeat.EffectiveStatus(DateTime utcNow)`: `Status == Held && HeldUntil < utcNow` → `Available`, ngược lại `Status`.
- `PricingRules`, `ShowtimeRules` đúng chữ ký ở SYSTEM-CONTEXT.md § Shared names. `CreateSeats` đặt `Showtime = showtime`,
  `Seat = seat`, `SeatId = seat.Id`, `Status = Available`.

**`IAppDbContext`** (Application): đúng chữ ký ở § Shared names; `AppDbContext` cài nó.

**AppDbContext**:
- `OnModelCreating`: `ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly)`.
- `ConfigureConventions`: mọi `enum` → `HaveConversion<string>().HaveMaxLength(20)`; mọi `DateTime` và `DateTime?` →
  converter đọc ra `DateTime.SpecifyKind(v, DateTimeKind.Utc)`, ghi `v` (đã là UTC).
- Mọi FK: `OnDelete(DeleteBehavior.Restrict)`. `ShowtimeSeat.BookingId` là FK tùy chọn tới `Bookings`.
- Khóa: `ShowtimeSeat` `(ShowtimeId, SeatId)`; `BookingSeat` `(BookingId, SeatId)`; `Booking.Id`, `Payment.Id` là Guid
  sinh bởi ứng dụng (`ValueGeneratedNever`).

**DatabaseOptions** (section `Database`): `DatabaseProvider Provider` (`enum DatabaseProvider { SqlServer, Sqlite }`),
`bool MigrateOnStartup`. **SeedOptions** (section `Seed`): `bool Enabled`, `string? AdminEmail`, `string? AdminPassword`
(task-006 dùng hai field admin; task này chỉ khai báo).

**AddInfrastructure** — đọc `DatabaseOptions` ngay (`configuration.GetSection("Database").Get<DatabaseOptions>()`; lỗi
chuyển đổi enum → bọc thành `InvalidOperationException("Configuration 'Database:Provider' must be SqlServer or Sqlite.", inner)`).
Connection string `configuration.GetConnectionString("Default")`; rỗng → `InvalidOperationException("Configuration
'ConnectionStrings:Default' is required.")` (cho cả hai provider).
- SqlServer: `UseSqlServer(cs, o => o.EnableRetryOnFailure(3))`. Sqlite: `UseSqlite(cs)`.
- Đăng ký `AddDbContext<AppDbContext>`, `AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>())`,
  `services.TryAddSingleton(TimeProvider.System)`, `Configure<DatabaseOptions>`, `Configure<SeedOptions>`, `AddScoped<DbSeeder>()`.
  Các task sau thêm dòng đăng ký vào cuối method này.

**DatabaseInitializer.InitializeAsync(sp, ct)**: tạo scope; Sqlite → `Database.EnsureCreatedAsync`; SqlServer →
`MigrateAsync` chỉ khi `MigrateOnStartup`; sau đó nếu `Seed:Enabled` → `DbSeeder.SeedAsync(ct)`.
Migration là của SQL Server, KHÔNG dùng cho SQLite.

**DbSeeder.SeedAsync(ct)** (inject `AppDbContext`, `TimeProvider`, `IOptions<SeedOptions>`, `ILogger<DbSeeder>`):
nếu đã có `Movies` → bỏ qua phần danh mục. Ngược lại tạo trong một `SaveChangesAsync`:
- Phim (tên hư cấu): `Chuyến Tàu Cuối Cùng` (Drama, 118, `T13`), `Bầu Trời Thứ Bảy` (Sci-Fi, 142, `T13`),
  `Mèo Con Phiêu Lưu` (Animation, 95, `P`), `Đêm Không Ngủ` (Horror, 104, `T18`); mô tả một câu.
- `Phòng 1`: hàng A–H × ghế 1–10, hàng G, H là `Vip`. `Phòng 2`: hàng A–F × ghế 1–12, hàng F là `Vip`.
- Suất chiếu: lấy ngày hiện tại theo giờ Việt Nam (UTC+7, cộng 7 giờ vào `GetUtcNow()` rồi lấy `.Date`); với ngày +1, +2, +3,
  mỗi phòng có suất 10:00, 14:00, 19:00 giờ VN (= 03:00, 07:00, 12:00 UTC), phim xoay vòng; `BasePriceVnd = 90_000`;
  `EndsAt = ShowtimeRules.EndsAt(...)`; ghế bằng `ShowtimeRules.CreateSeats`. `CreatedAt` = now.

**AppDbContextFactory** (`IDesignTimeDbContextFactory<AppDbContext>`): SQL Server,
`Server=localhost,1433;Database=CinemaBooking;Integrated Security=false;TrustServerCertificate=true` — không mật khẩu
(chỉ để tạo migration, không kết nối). Tạo migration bằng lệnh ở SYSTEM-CONTEXT.md § Commands, tên `InitialCreate`.

**Test**:
- `DomainRulesTests`: TC-1, TC-2 (thuần, không DB).
- `DatabaseInitializerTests`: dựng `ServiceCollection` + `ConfigurationBuilder().AddInMemoryCollection(...)` với
  Provider `Sqlite`, connection `Data Source=file:init-{Guid}?mode=memory&cache=shared`, giữ một `SqliteConnection` mở
  suốt test; `AddLogging()`; `AddInfrastructure`; gọi `InitializeAsync` hai lần; đếm bản ghi (TC-4). TC-5: hai test gọi
  `AddInfrastructure` với cấu hình thiếu/sai và kiểm message.

## Rules for this task
- Không `DateTime.Now/UtcNow` — chỉ `TimeProvider`.
- Không dùng `HasData` cho dữ liệu mẫu (phụ thuộc ngày hiện tại) — chỉ `DbSeeder`.

## Pattern to mirror
Không có code cũ. Mỗi cấu hình là `internal sealed class XConfiguration : IEntityTypeConfiguration<X>`.

## Constraints / Do NOT touch
- Không đổi `.csproj` (gói đã có từ task-001). Không viết `Program.cs`.
- Không sửa tay file migration sau khi tạo.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Domain|FullyQualifiedName~CinemaBooking.Tests.Persistence"`
