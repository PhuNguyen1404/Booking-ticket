---
id: task-103
title: Movie detail endpoint and extended movie list DTO
group: 1
depends_on: [task-101]
files:
  - src/Application/Movies/MovieDto.cs
  - src/Application/Movies/MovieDetailDto.cs   # new
  - src/Application/Movies/MovieDescriptionDto.cs   # new
  - src/Application/Movies/IMovieQueries.cs
  - src/Application/Movies/MovieQueries.cs
  - src/Api/Controllers/MoviesController.cs
  - tests/Tests/Api/MoviesEndpointsTests.cs
  - tests/Tests/Api/MovieDetailEndpointsTests.cs   # new
  - web/src/api/types.ts
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Thêm GET `/api/movies/{id}` trả chi tiết phim kèm nhân vật/diễn viên; đổi `description` thành object `MovieDescriptionDto` và
thêm `originalTitle`, `releaseYear`, `imdbRating` vào `MovieDto`; cập nhật kiểu ở web cho khớp (cùng group, để API và web không lệch).

## Definition of Done
- [x] GET `/api/movies/{id}` → 200 `MovieDetailDto` đúng § Contracts; `cast` sắp theo `BillingOrder` (TC-106).
- [x] Phim không có → 404 `NOT_FOUND` (TC-107).
- [x] Phim chỉ có field bắt buộc, không cast → 200 với `originalTitle`, `releaseYear`, `director`, `imdbRating` là `null` và `cast` là `[]` (TC-108).
- [x] `description` trong danh sách và chi tiết là object `{ tagline, synopsis, themes, highlights }` hoặc `null`.
- [x] `web/src/api/types.ts`: `MovieDescription`, `MovieDto` (đổi `description`, thêm 3 field), `MovieDetailDto`, `CastMemberDto` đúng § Contracts; `npm run typecheck` trong `web/` xanh (web chưa đọc `description`, nên chỉ đổi kiểu).
- [x] GET `/api/movies` trả thêm 3 field; `MoviesEndpointsTests` so `totalCount` với `TopMovies.All.Count`, không với số viết cứng (TC-109).
- [x] `MoviesEndpointsTests` không còn giả định seed có 4 phim: test phân trang so trang 2 với `expectedIds.Skip(2).Take(2)` (không dùng `expectedIds[2..]`); test suất chiếu (TC-8) không phụ thuộc số phim seed (tự chèn thêm một phim có suất trong cửa sổ nếu cần). Hai test này đang đỏ sau task-101 và phải xanh khi task-103 xong.
- [x] Chi tiết phim lấy cast trong cùng một truy vấn projection, không vòng lặp truy vấn theo diễn viên (TC-110): test đếm lệnh SQL bằng một `DbCommandInterceptor` đăng ký qua `factory.ConfigureServices` **hoặc**, nếu không gắn được interceptor, kiểm code bằng review; ghi rõ cách đã chọn trong báo cáo.

## Wiring
- Adds: `MovieQueries.GetAsync`, action `GET {id:int}` trong `MoviesController`.
- Reachable from: `GET /api/movies/{id}`.

## Context
- `MovieDto` record: đổi kiểu tham số `Description` thành `MovieDescriptionDto?`; thêm 3 tham số ở **cuối** (`string? OriginalTitle, int? ReleaseYear, decimal? ImdbRating`); cập nhật projection trong `ListAsync` (thay biểu thức tạm `m.Description.Synopsis` của task-101). Projection: `m.Description == null ? null : new MovieDescriptionDto(m.Description.Tagline, m.Description.Synopsis, m.Description.Themes, m.Description.Highlights)`; nếu provider không dịch được projection trên JSON thì đọc entity `AsNoTracking` rồi map trong bộ nhớ, ghi lý do trong báo cáo.
- `MovieDetailDto(int Id, string Title, string? OriginalTitle, int? ReleaseYear, MovieDescriptionDto? Description, string Genre, int DurationMinutes, string AgeRating, string? Director, decimal? ImdbRating, IReadOnlyList<CastMemberDto> Cast)`; `CastMemberDto(string ActorName, string CharacterName, string CharacterDescription)` cùng file.
- `GetAsync`: một query `AsNoTracking().Where(m => m.Id == id).Select(m => new MovieDetailDto(..., m.Cast.OrderBy(c => c.BillingOrder).Select(c => new CastMemberDto(...)).ToList()))`, `FirstOrDefaultAsync`; null → `AppException(ErrorCodes.NotFound, "Movie not found.")`.
- Controller: `[HttpGet("{id:int}")]` trả `Ok(await movies.GetAsync(id, ct))`. Route `{id:int}/showtimes` đã có, không đụng.
- Test TC-106 tìm Shawshank bằng `OriginalTitle == "The Shawshank Redemption"` qua `factory.ExecuteDbAsync`, không dựa vào Id. Nếu task-102 chưa điền đủ thì Shawshank vẫn có (task-101 đã seed).
- TC-108: tạo phim qua `ExecuteDbAsync` với `Title`, `Genre`, `DurationMinutes`, `AgeRating`, `CreatedAt`.

## Constraints / Do NOT touch
- Không sửa `TopMovies.cs`, `DbSeeder.cs`, Domain. Ở web chỉ sửa `types.ts`.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Api.MoviesEndpointsTests|FullyQualifiedName~CinemaBooking.Tests.Api.MovieDetailEndpointsTests"`
- Trong `web/`: `npm run typecheck`
