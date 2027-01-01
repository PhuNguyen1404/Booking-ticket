---
id: task-005
title: "Read endpoints: movies, showtimes, seat map"
group: 1
depends_on: [task-004]
files:
  - src/Application/Movies/MovieDto.cs   # new
  - src/Application/Movies/IMovieQueries.cs   # new
  - src/Application/Movies/MovieQueries.cs   # new
  - src/Application/Showtimes/ShowtimeDtos.cs   # new
  - src/Application/Showtimes/IShowtimeQueries.cs   # new
  - src/Application/Showtimes/ShowtimeQueries.cs   # new
  - src/Api/Controllers/MoviesController.cs   # new
  - src/Api/Controllers/ShowtimesController.cs   # new
  - tests/Tests/Api/MoviesEndpointsTests.cs   # new
  - tests/Tests/Api/SeatMapEndpointsTests.cs   # new
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Ba endpoint đọc công khai: danh sách phim (phân trang), suất chiếu sắp tới của một phim, sơ đồ ghế của một suất.

## Definition of Done
- [x] GET `/api/movies?page=1&pageSize=2` → 200, 2 phim sắp theo `title` rồi `id`, `totalCount` 4 (TC-6).
- [x] GET `/api/movies?pageSize=51` và `?page=0` → 400 `VALIDATION_FAILED` có `traceId` (TC-7).
- [x] GET `/api/movies/{id}/showtimes` → chỉ suất có `startsAt > now` và `startsAt <= now + 14 ngày`, sắp theo `startsAt` rồi `id` (TC-8).
- [x] Phim/suất không tồn tại → 404 `NOT_FOUND` (TC-9).
- [x] GET `/api/showtimes/{id}/seats` → mọi ghế của phòng, sắp theo `row` rồi `number`, trạng thái hiệu lực (Held hết hạn → `Available`); JSON không có `bookingId` (TC-10).

## Wiring
- Adds: `MovieQueries : IMovieQueries, IApplicationService`, `ShowtimeQueries : IShowtimeQueries, IApplicationService`, hai controller.
- Called from: controller inject interface; đăng ký tự động bởi `AddApplication` (task-004).
- Reachable from: `GET /api/movies`, `/api/movies/{id}/showtimes`, `/api/showtimes/{id}/seats`.

## Context
- `IMovieQueries`: `Task<PagedResult<MovieDto>> ListAsync(int? page, int? pageSize, CancellationToken ct)`;
  `Task<IReadOnlyList<ShowtimeDto>> ListShowtimesAsync(int movieId, CancellationToken ct)` — phim không có → `AppException(NotFound, "Movie not found.")`.
- `IShowtimeQueries`: `Task<SeatMapDto> GetSeatMapAsync(int showtimeId, CancellationToken ct)` — không có → `NotFound`.
- DTO là `record` đúng tên field ở SYSTEM-CONTEXT.md § Contracts (`MovieDto`, `ShowtimeDto`, `SeatMapDto`, `SeatDto`).
- Paging: `Paging.Normalize(page, pageSize)`; `TotalCount` bằng `CountAsync` cùng điều kiện; `Skip/Take` sau `OrderBy(Title).ThenBy(Id)`.
- Sơ đồ ghế: query `AsNoTracking` chọn `SeatId, Row, Number, Type, PriceVnd, Status, HeldUntil` vào kiểu tạm, rồi
  trong bộ nhớ dựng `new ShowtimeSeat { Status = x.Status, HeldUntil = x.HeldUntil }` (đủ các member `required`) và gọi
  `EffectiveStatus(now)`. Không tự viết lại điều kiện hết hạn (C-26), không sửa Domain.
- `now` = `timeProvider.GetUtcNow().UtcDateTime`.
- Controller: `[ApiController]`, `[Route("api/movies")]` / `[Route("api/showtimes")]`, `[AllowAnonymous]` không cần
  (chưa có auth), query `[FromQuery] int? page, [FromQuery] int? pageSize`, id `{id:int}`.
- Test TC-8: tạo 3 suất bằng `TestData.CreateShowtimeAsync` ở now−1h, now+2d, now+15d (phòng 2 để khỏi vướng suất seed) cho phim seed đầu tiên; kiểm suất now+2d có mặt, hai suất kia không có, danh sách đã sắp.
- Test TC-10: tạo suất, sửa trực tiếp qua `ExecuteDbAsync`: 1 ghế `Booked`, 1 ghế `Held` `HeldUntil` = now+5m, 1 ghế `Held` `HeldUntil` = now−1m (BookingId để null là được cho test đọc); kiểm trạng thái trả về và `Assert.DoesNotContain("bookingId", json)`.

## Pattern to mirror
`src/Api/Errors/AppExceptionHandler.cs` (task-004) cho cách ném `AppException`; controller mỏng theo SYSTEM-CONTEXT.md § Conventions.

## Constraints / Do NOT touch
- Không sửa Domain, `Program.cs`, `DependencyInjection.cs`.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Api.MoviesEndpointsTests|FullyQualifiedName~CinemaBooking.Tests.Api.SeatMapEndpointsTests"`
