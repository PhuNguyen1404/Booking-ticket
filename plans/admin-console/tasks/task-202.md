---
id: task-202
title: "Admin movies API: list, detail, create, update, visibility, delete"
group: 1
depends_on: [task-201]
files:
  - src/Application/Admin/AdminMovieDtos.cs   # new
  - src/Application/Admin/IAdminMovieService.cs   # new
  - src/Application/Admin/AdminMovieService.cs   # new
  - src/Api/Controllers/AdminMoviesController.cs   # new
  - tests/Tests/Admin/AdminMovieTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Cho admin quản lý phim qua `api/admin/movies`: liệt kê (kể cả phim ẩn), xem chi tiết, tạo, sửa (thay cả cast), ẩn hoặc hiện,
và xóa khi chưa có booking.

## Definition of Done
- [x] Các endpoint, mã trạng thái và lỗi đúng bảng "Admin: phim" trong SYSTEM-CONTEXT.md.
- [x] Ẩn danh nhận 401, khách nhận 403 (TC-7).
- [x] Tạo phim có mô tả và cast trả 201 `AdminMovieDetailDto`; phim hiện ở `/api/movies` (TC-8).
- [x] Validation trả 400 đúng field (TC-9):
  - `title` rỗng hoặc chỉ có khoảng trắng;
  - `durationMinutes` ngoài 1..600;
  - `imdbRating` ngoài 0..10 hoặc lẻ hơn 0.1;
  - `cast` quá 30 dòng;
  - `releaseYear` ngoài 1888..2100.
- [x] `PUT` thay toàn bộ field và cast, `BillingOrder` = vị trí + 1 (TC-10). Đổi `durationMinutes` khi phim đã có suất trả 409 `RESOURCE_IN_USE` và không lưu gì (TC-11).
- [x] Id không tồn tại trả 404 ở `GET`, `PUT`, `PUT /visibility`, `DELETE` (TC-12).
- [x] `DELETE` phim chưa có booking trả 204 và xóa cast, `ShowtimeSeat`, suất, phim (TC-13). Có booking ở bất kỳ trạng thái nào trả 409 `RESOURCE_IN_USE` và không xóa gì (TC-14).
- [x] `PUT /visibility` trả 204. Body `{}` trả 400 field `isActive` (TC-15).
- [x] `GET` danh sách có phim ẩn, `showtimeCount` và `bookingCount` đúng; `pageSize=51` trả 400 (TC-16).

## Wiring
- Adds: `AdminMoviesController` (`[ApiController]`, `[Route("api/admin/movies")]`, `[Authorize(Policy = AuthPolicies.Admin)]`), `AdminMovieService : IAdminMovieService, IApplicationService` (đăng ký tự động).
- Called from: HTTP. Web dùng ở task-204.

## Context
DTO (record, attribute ở tham số constructor):
```csharp
public sealed record SaveMovieRequest(
    [Required][StringLength(200)] string? Title,
    [StringLength(200)] string? OriginalTitle,
    [Range(1888, 2100)] int? ReleaseYear,
    [StringLength(200)] string? Director,
    [Range(0d, 10d)] decimal? ImdbRating,
    [Required][StringLength(50)] string? Genre,
    [Required][Range(1, 600)] int? DurationMinutes,
    [Required][StringLength(10)] string? AgeRating,
    SaveMovieDescription? Description,
    [MaxLength(30)] IReadOnlyList<SaveCastMember>? Cast);
public sealed record SaveMovieDescription(
    [StringLength(200)] string? Tagline,
    [StringLength(2000)] string? Synopsis,
    [MaxLength(10)] IReadOnlyList<string>? Themes,
    [MaxLength(10)] IReadOnlyList<string>? Highlights);
public sealed record SaveCastMember(
    [Required][StringLength(100)] string? ActorName,
    [Required][StringLength(150)] string? CharacterName,
    [StringLength(500)] string? CharacterDescription);
```
DTO trả về: xem § Shared names. `Description` trả về dùng `MovieDescriptionDto` sẵn có (`src/Application/Movies/MovieDescriptionDto.cs`); xem cách `MovieQueries` dựng nó.

Quy tắc trong service (lỗi field dùng `VALIDATION_FAILED` với `FieldErrors`, tên field camelCase):
- Trim mọi chuỗi. Chuỗi bắt buộc sau khi trim rỗng thì báo lỗi field đó ("… is required."). Chuỗi không bắt buộc rỗng sau trim thì lưu `null`.
- `ImdbRating` phải là bội của 0.1 (`rating * 10 % 1 == 0`), không thì lỗi field `imdbRating`.
- Mỗi phần tử `Themes` và `Highlights` sau trim phải dài 1..200, bỏ phần tử rỗng. Có phần tử dài quá 200 thì lỗi field `description`.
- `Description == null` thì lưu `null`. `Cast == null` nghĩa là danh sách rỗng. `CharacterDescription` null thì lưu `""`.
- Tạo: `CreatedAt` = `timeProvider.GetUtcNow().UtcDateTime`, `IsActive = true`.
- Sửa: nạp phim kèm cast (tracking). Nếu `DurationMinutes` khác giá trị cũ và `db.Showtimes.Any(s => s.MovieId == id)` thì ném `RESOURCE_IN_USE` ("The duration cannot change while the movie has showtimes."). Xóa cast cũ, thêm cast mới, rồi `SaveChangesAsync`.
  Bẫy: unique index `(MovieId, BillingOrder)`. Xóa và thêm trong một lần `SaveChanges` có thể vi phạm index, tùy thứ tự lệnh EF sinh ra. Nếu vi phạm, hãy `ExecuteDeleteAsync` cast cũ trong một transaction trước rồi mới thêm.
- Visibility: `ExecuteUpdateAsync(s => s.SetProperty(m => m.IsActive, value))` theo id; 0 dòng thì 404.
- Xóa: mẫu transaction của `AdminShowtimeService.CreateAsync` (execution strategy + `IsolationLevel.Serializable`). Trong transaction:
  1. Phim không tồn tại thì trả "not found" ra ngoài.
  2. `db.Bookings.Any(b => b.Showtime.MovieId == id)` thì trả "in use" ra ngoài.
  3. Nếu không, `ExecuteDeleteAsync` lần lượt `ShowtimeSeats` (theo `s.Showtime.MovieId`), `Showtimes`, `MovieCastMembers`, `Movies`; rồi commit.
  Ném `AppException` ở ngoài strategy. Bọc lời gọi strategy trong `try/catch (DbUpdateException or Exception ex) when (dbErrors.IsForeignKeyViolation(ex))` và đổi thành `RESOURCE_IN_USE`: `ExecuteDelete` ném thẳng lỗi provider, không phải `DbUpdateException`.
- Danh sách: `ShowtimeCount = m.Showtimes.Count`, `BookingCount = db.Bookings.Count(b => b.Showtime.MovieId == m.Id)`, tính trong `Select`.
- `IsActive` không có trong `SaveMovieRequest`; chỉ đổi qua `/visibility`.

## Pattern to mirror
- `src/Api/Controllers/AdminController.cs`: controller mỏng, `CancellationToken`, `StatusCode(201, …)`.
- `src/Application/Admin/AdminShowtimeService.cs`: transaction, ném lỗi dự kiến ngoài strategy, `FieldErrors`.
- `src/Application/Movies/MovieQueries.cs`: `Paging.Normalize`, `PagedResult`, dựng `MovieDescriptionDto`.
- `tests/Tests/Admin/AdminShowtimeTests.cs`: `AuthHelper.CreateAdminClientAsync`, `CreateCustomerClientAsync`, kiểm ProblemDetails `code`.

## Constraints / Do NOT touch
- Không sửa `AdminController.cs` (task-203 đang sửa). Không sửa DI.

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin.AdminMovieTests"`
