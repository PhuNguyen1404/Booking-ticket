---
id: task-101
title: Movie detail fields, cast table, migration and seed mapping
group: 1
depends_on: []
files:
  - src/Domain/Entities/Movie.cs
  - src/Domain/Entities/MovieCastMember.cs   # new
  - src/Domain/Entities/MovieDescription.cs   # new
  - src/Application/Abstractions/IAppDbContext.cs
  - src/Infrastructure/Persistence/AppDbContext.cs
  - src/Infrastructure/Persistence/Configurations/MovieConfiguration.cs
  - src/Infrastructure/Persistence/Configurations/MovieCastMemberConfiguration.cs   # new
  - src/Infrastructure/Persistence/Seed/TopMovies.cs   # new
  - src/Infrastructure/Persistence/DbSeeder.cs
  - src/Infrastructure/Persistence/Migrations/
  - docs/design-docs/erd.md
  - tests/Tests/Persistence/DatabaseInitializerTests.cs
  - tests/Tests/Persistence/MovieDescriptionMigrationTests.cs   # new
  - src/Application/Movies/MovieQueries.cs
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Mở rộng model phim (tên gốc, năm, đạo diễn, điểm IMDb, dàn nhân vật/diễn viên), đổi `Description` thành object lưu dạng JSON, tạo migration `AddMovieDetails` (kèm chuyển dữ liệu mô tả cũ), và cho
seeder lấy danh mục phim từ `TopMovies.All` thay vì 4 phim hư cấu viết cứng.

## Definition of Done
- [x] `Movie`, `MovieDescription`, `MovieCastMember` đúng chữ ký ở SYSTEM-CONTEXT.md § Shared names; `IAppDbContext`/`AppDbContext` có `MovieCastMembers`.
- [x] Migration `AddMovieDetails`: thêm 4 cột nullable vào `Movies`, bảng `MovieCastMembers` (unique `(MovieId, BillingOrder)`, FK Restrict), đổi `Description` sang `nvarchar(max)` chứa JSON và **chuyển dữ liệu cũ** (xem § Context); `Down` chuyển ngược; `has-pending-model-changes` báo không đổi (TC-104). `InitialCreate` không bị sửa.
- [x] `MovieDescriptionMigrationTests` (dùng `[SqlServerFact]` có sẵn, Skip khi thiếu `CINEMABOOKING_TEST_SQLSERVER`) chứng minh TC-116 bằng `IMigrator.MigrateAsync("InitialCreate")`, chèn phim bằng SQL thô, migrate lên rồi xuống.
- [x] Cả bộ test `dotnet test` xanh sau khi đổi kiểu `Description` (chỉ sửa `MovieQueries` đúng chỗ ghi ở § Context).
- [x] `TopMovies.cs` có 3 record `SeedMovie`, `SeedDescription`, `SeedCastMember` và `All` chứa **đúng 1 phim mẫu**: The Shawshank Redemption với dữ kiện ở § Context (task-102 điền 9 phim còn lại).
- [x] `DbSeeder` tạo `Movie` + `Cast` từ `TopMovies.All` (BillingOrder = vị trí trong list, bắt đầu 1); 4 phim hư cấu bị xóa khỏi code; lịch suất chiếu giữ nguyên thuật toán xoay vòng.
- [x] `DatabaseInitializerTests` không còn số 4 viết cứng: số phim = `TopMovies.All.Count`; mỗi phim seed có đủ field mới và cast với `BillingOrder` 1..n liên tục; seed lần hai không tăng số dòng `MovieCastMembers` (TC-102); mỗi phim có ≥ 1 suất và không hai suất cùng phòng chồng giờ tính cả 15 phút dọn phòng (TC-103).
- [x] `docs/design-docs/erd.md`: thêm bảng `MovieCastMembers` vào sơ đồ mermaid và một mục giải thích quan hệ `Movies 1–n MovieCastMembers`; thêm 4 cột mới vào `Movies`.

## Wiring
- Adds: entity `MovieCastMember`, config, migration, `TopMovies`.
- Called from: `DbSeeder.SeedCatalogAsync` dùng `TopMovies.All`; `AppDbContext` áp cấu hình tự động (`ApplyConfigurationsFromAssembly`).
- Reachable from: seed khi DB rỗng; migration chạy bằng `dotnet-ef` hoặc `MigrateOnStartup`.

## Context
- `MovieDescription` (Domain, không attribute EF): như § Shared names. `MovieConfiguration`: bỏ `HasMaxLength(2000)` của `Description`; `builder.OwnsOne(m => m.Description, d => { d.ToJson(); d.Property(x => x.Tagline).HasMaxLength(200); ... })` (EF Core 10 hỗ trợ JSON owned type trên SQL Server và SQLite, kể cả `List<string>` bên trong — nếu build hoặc test SQLite báo không hỗ trợ primitive collection trong owned JSON, dừng và báo `blocked`, không tự đổi thiết kế). Thêm `OriginalTitle` max 200, `Director` max 200, `ImdbRating` `HasPrecision(3, 1)`; `HasMany(m => m.Cast).WithOne(c => c.Movie).HasForeignKey(c => c.MovieId).OnDelete(DeleteBehavior.Restrict)`.
- `MovieCastMemberConfiguration` (`internal sealed`): max length `ActorName` 100, `CharacterName` 150, `CharacterDescription` 500; unique index `(MovieId, BillingOrder)`.
- Tạo migration bằng lệnh ở SYSTEM-CONTEXT.md § Commands, tên `AddMovieDetails`, rồi **sửa tay trong chính migration mới** (chưa áp dụng ở đâu nên được sửa) để chuyển dữ liệu, theo thứ tự trong `Up`:
  1. `AlterColumn` `Description` → `nvarchar(max)` (EF sinh).
  2. `migrationBuilder.Sql(...)` chuyển chuỗi cũ thành JSON, giữ nguyên ký tự đặc biệt nhờ `FOR JSON`:
     `UPDATE Movies SET Description = (SELECT ISNULL(Description, N'') AS Synopsis, N'' AS Tagline, JSON_QUERY(N'[]') AS Themes, JSON_QUERY(N'[]') AS Highlights FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) WHERE Description IS NOT NULL AND ISJSON(Description) = 0;`
  3. Trong `Down`, trước khi đổi cột về `nvarchar(2000)`: `UPDATE Movies SET Description = LEFT(JSON_VALUE(Description, '$.Synopsis'), 2000) WHERE ISJSON(Description) = 1;`
  Ghi comment ngắn trong migration: vì sao sửa tay, và rằng SQLite dev dùng `EnsureCreated` nên không chạy migration này.
- MovieQueries: đổi kiểu `Movie.Description` làm `MovieQueries.ListAsync` không build (truyền object vào tham số `string?`). Trong task này chỉ sửa đúng một chỗ: tham số đó nhận `m.Description == null ? null : m.Description.Synopsis` để build được; task-103 thay bằng `MovieDescriptionDto`.
- `DbSeeder.CreateMovies(now)` → map mỗi `SeedMovie` sang `Movie { Title, OriginalTitle, ReleaseYear, DurationMinutes, AgeRating, Genre, Director, ImdbRating, Description = new MovieDescription { Tagline, Synopsis, Themes = [..], Highlights = [..] }, CreatedAt = now, Cast = [...] }` với `MovieCastMember { ActorName, CharacterName, CharacterDescription, BillingOrder = index + 1 }`. Phần `SeedCatalogAsync`, auditorium, showtime giữ nguyên.
- Phim mẫu trong `TopMovies.All` (dữ kiện, giữ đúng):
  - Title `Nhà tù Shawshank`, OriginalTitle `The Shawshank Redemption`, ReleaseYear 1994, DurationMinutes 142, AgeRating `T18`, Genre `Drama`, Director `Frank Darabont`, ImdbRating `9.3m`.
  - Description (`SeedDescription`): tagline, synopsis 2–3 đoạn ngăn bằng `\n\n`, 3–5 themes, 3–4 highlights — tiếng Việt tự viết theo SYSTEM-CONTEXT.md § Content rules, không tiết lộ kết thúc.
  - Cast (theo thứ tự): Tim Robbins – `Andy Dufresne`; Morgan Freeman – `Ellis "Red" Redding`; Bob Gunton – `Warden Samuel Norton`; William Sadler – `Heywood`; Clancy Brown – `Captain Byron Hadley`; James Whitmore – `Brooks Hatlen`. Mỗi `CharacterDescription` 1–2 câu tiếng Việt tự viết.
- Trong `TopMovies.cs` để comment ngắn: dữ kiện theo IMDb Top 250 ngày 2027-01-02; phần mô tả là nội dung tự viết.

## Rules for this task
- Theo SYSTEM-CONTEXT.md § Content rules.
- Không sửa migration cũ. Chạy `dotnet format whitespace` sau khi sửa file .cs.

## Constraints / Do NOT touch
- Trong `MovieQueries` chỉ sửa đúng một biểu thức ghi ở § Context; không sửa `MovieDto`, controller, web (task-103/104).
- Không đổi auditorium, giá, giờ suất seed.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Persistence"`
- `dotnet test tests/Tests --nologo` (đổi kiểu `Description` có thể chạm test khác; cả bộ phải xanh)
