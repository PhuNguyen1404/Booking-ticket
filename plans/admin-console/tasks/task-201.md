---
id: task-201
title: Add movie and showtime visibility, RESOURCE_IN_USE and FK violation detection
group: 1
depends_on: []
files:
  - src/Domain/Entities/Movie.cs
  - src/Domain/Entities/Showtime.cs
  - src/Infrastructure/Persistence/Configurations/MovieConfiguration.cs
  - src/Infrastructure/Persistence/Configurations/ShowtimeConfiguration.cs
  - src/Infrastructure/Persistence/Migrations/<timestamp>_AddCatalogVisibility.cs   # new
  - src/Infrastructure/Persistence/Migrations/<timestamp>_AddCatalogVisibility.Designer.cs   # new
  - src/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
  - src/Application/Abstractions/IDbErrorClassifier.cs
  - src/Infrastructure/Persistence/DbErrorClassifier.cs
  - src/Application/Common/ErrorCodes.cs
  - src/Api/Errors/ErrorStatusMap.cs
  - src/Application/Admin/AdminDtos.cs
  - src/Application/Movies/MovieQueries.cs
  - src/Application/Showtimes/ShowtimeQueries.cs
  - src/Application/Bookings/BookingService.cs
  - web/src/lib/errorMessages.ts
  - tests/Tests/Admin/CatalogVisibilityTests.cs   # new
  - tests/Tests/Api/ErrorHandlingTests.cs
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Thêm cờ `IsActive` cho phim và suất chiếu. Phim hoặc suất bị ẩn không hiện với khách và không giữ ghế được. Thêm mã lỗi
`RESOURCE_IN_USE` và cách nhận diện lỗi khóa ngoại; các task admin của group 1 dựa trên những thứ này.

## Definition of Done
- [x] `Movie.IsActive`, `Showtime.IsActive` (`bool`). Migration `AddCatalogVisibility` thêm cột với `defaultValue: true`, nên dữ liệu cũ vẫn hiện (TC-5).
- [x] `GET /api/movies` bỏ phim ẩn. `GET /api/movies/{id}` và `GET /api/movies/{id}/showtimes` của phim ẩn trả 404 `NOT_FOUND`. `GET /api/movies/{id}/showtimes` bỏ suất ẩn (TC-1, TC-2).
- [x] `GET /api/showtimes/{id}/seats` trả 404 khi suất ẩn hoặc phim của suất ẩn (TC-2).
- [x] `POST /api/bookings` trên suất ẩn hoặc suất của phim ẩn trả 409 `SHOWTIME_CLOSED`, không ghế nào đổi trạng thái (TC-3).
- [x] Booking Pending của suất bị ẩn sau đó vẫn thanh toán được (TC-4).
- [x] `ErrorCodes.ResourceInUse = "RESOURCE_IN_USE"`, được map sang 409 trong `ErrorStatusMap`, không retryable.
- [x] `IDbErrorClassifier.IsForeignKeyViolation(Exception ex)` được cài trong `DbErrorClassifier`. Test trên SQLite thật xác nhận `ExecuteDeleteAsync` xóa một suất có booking thì ném lỗi, và lỗi đó được nhận là vi phạm FK, không phải unique (TC-6).
- [x] `VisibilityRequest` có trong `AdminDtos.cs`.
- [x] `errorMessages.ts` có `['RESOURCE_IN_USE', 'Dữ liệu đã có người đặt vé nên không thể thay đổi hoặc xóa. Hãy ẩn thay vì xóa.']`.

## Wiring
- Migration không có call site; app áp migration khi khởi động như hiện nay.
- `IsForeignKeyViolation`, `ResourceInUse`, `VisibilityRequest` được dùng ở task-202 và task-203 cùng group.
- Các bộ lọc nằm trong `MovieQueries.ListAsync`, `GetAsync`, `ListShowtimesAsync`, `ShowtimeQueries.GetSeatMapAsync` và ở chỗ `BookingService` đang kiểm `ShowtimeClosed`.

## Context
- Tạo migration bằng lệnh trong SYSTEM-CONTEXT.md, tên `AddCatalogVisibility`.
- Entity: `public bool IsActive { get; set; } = true;`, để seed và test tạo entity vẫn hiện.
- Không gọi `HasDefaultValue` trong cấu hình EF: với `bool`, EF sẽ không ghi `false` khi insert. Thay vào đó, sửa file migration vừa sinh ra (file mới, chưa áp dụng ở đâu nên được sửa): trong `AddColumn<bool>` đặt `defaultValue: true`, để dòng cũ nhận `true`. Snapshot không đổi, nên `has-pending-model-changes` vẫn sạch. Ghi comment lý do ngay tại chỗ đó.
- `BookingService`: tìm chỗ đọc suất rồi ném `ShowtimeClosed` ("This showtime has already started."). Thêm điều kiện `!showtime.IsActive || !showtime.Movie.IsActive` (đọc trong cùng truy vấn), dùng cùng code `SHOWTIME_CLOSED` với message "This showtime is not available.".
- SQLite: `SqliteException.SqliteErrorCode == 19` (SQLITE_CONSTRAINT) và `SqliteExtendedErrorCode == 787` (SQLITE_CONSTRAINT_FOREIGNKEY). SQL Server: `SqlException.Number == 547`. Duyệt `InnerException` như `IsUniqueViolation` đang làm.
- Test TC-6: tạo suất và booking bằng `TestData`/luồng giữ ghế, rồi trong `f.ExecuteDbAsync` gọi `db.Showtimes.Where(s => s.Id == id).ExecuteDeleteAsync()`, bắt exception và kiểm bằng `DbErrorClassifier`. Nếu không ném lỗi thì giả định "SQLite bật FK" ở SYSTEM-CONTEXT sai: dừng và báo lại.

## Pattern to mirror
`tests/Tests/Api/MoviesEndpointsTests.cs` và `tests/Tests/Bookings/HoldSeatsTests.cs`: cách dựng `CinemaApiFactory`, tạo suất bằng `TestData.CreateShowtimeAsync`, đổi dữ liệu trực tiếp qua `f.ExecuteDbAsync`.

## Constraints / Do NOT touch
- Không sửa migration cũ. Không đổi hình dạng DTO công khai.
- Thanh toán và hủy không lọc `IsActive`.

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin.CatalogVisibilityTests|FullyQualifiedName~CinemaBooking.Tests.Api|FullyQualifiedName~CinemaBooking.Tests.Bookings.HoldSeatsTests"`
- In `.`: `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
