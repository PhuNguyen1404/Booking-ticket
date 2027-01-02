---
id: task-203
title: "Admin showtimes API: list, update, visibility, delete"
group: 1
depends_on: [task-201]
files:
  - src/Application/Admin/AdminDtos.cs
  - src/Application/Admin/IAdminShowtimeService.cs
  - src/Application/Admin/AdminShowtimeService.cs
  - src/Api/Controllers/AdminController.cs
  - tests/Tests/Admin/AdminShowtimeManagementTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Thêm vào `api/admin` các thao tác liệt kê, sửa, ẩn hoặc hiện, và xóa suất chiếu. Suất đã có booking thì không sửa và không xóa được.

## Definition of Done
- [x] Các endpoint đúng bảng "Admin: suất chiếu" trong SYSTEM-CONTEXT.md; khách nhận 403 (TC-24).
- [x] `GET showtimes?movieId&page&pageSize`: lọc theo phim khi có `movieId`, có cả suất ẩn, sắp `StartsAt` giảm dần rồi `Id` giảm dần, `BookingCount` và `SoldSeatCount` đúng (TC-17).
- [x] `PUT showtimes/{id}` với suất chưa có booking: tính lại `EndsAt`, xóa `ShowtimeSeat` cũ, sinh lại bằng `ShowtimeRules.CreateSeats` theo phòng và giá mới (Vip = giá + 20000) (TC-18).
- [x] Suất có booking ở bất kỳ trạng thái nào: 409 `RESOURCE_IN_USE` (TC-19).
- [x] Kiểm trùng giờ bỏ qua chính suất đang sửa: dời 10 phút thì được, chồng lên suất khác thì 409 `SHOWTIME_OVERLAP` (TC-20).
- [x] `startsAt` quá khứ trả 400 field `startsAt`; id không tồn tại trả 404 (TC-21).
- [x] `DELETE showtimes/{id}` chưa có booking: 204 và xóa ghế cùng suất. Có booking: 409 (TC-22).
- [x] `PUT showtimes/{id}/visibility` trả 204; suất mất khỏi danh sách công khai nhưng vẫn có trong danh sách admin (TC-23).

## Wiring
- Adds: các method mới trên `IAdminShowtimeService`/`AdminShowtimeService`, action mới trong `AdminController`.
- Called from: HTTP. Web dùng ở task-205.

## Context
- `IAdminShowtimeService` thêm:
  - `ListAsync(int? movieId, int? page, int? pageSize, CancellationToken ct)` trả `PagedResult<AdminShowtimeListItemDto>`;
  - `UpdateAsync(int id, CreateShowtimeRequest request, CancellationToken ct)` trả `AdminShowtimeDto`;
  - `SetVisibilityAsync(int id, bool isActive, CancellationToken ct)`;
  - `DeleteAsync(int id, CancellationToken ct)`.
- Controller:
  - `[HttpGet("showtimes")]` với `[FromQuery] int? movieId, int? page, int? pageSize`;
  - `[HttpPut("showtimes/{id:int}")]`;
  - `[HttpPut("showtimes/{id:int}/visibility")]` nhận `VisibilityRequest` (task-201) và truyền `request.IsActive!.Value`;
  - `[HttpDelete("showtimes/{id:int}")]`.
  Hai action sau trả `NoContent()`.
- `UpdateAsync`: tách phần dùng chung với `CreateAsync` thành helper private (kiểm giờ tương lai, lấy thời lượng phim, lấy ghế phòng, giới hạn `DateTime.MaxValue`) để không chép lại (C-26). Hành vi của `CreateAsync` giữ nguyên.
  - Kiểm suất tồn tại trước để trả 404.
  - Trong transaction Serializable, lặp lại các kiểm tra: suất còn tồn tại; `db.Bookings.Any(b => b.ShowtimeId == id)`; trùng giờ với `s.Id != id`.
  - Rồi `ExecuteDeleteAsync` ghế cũ, cập nhật các field của suất (kể cả `MovieId`), thêm ghế mới, commit.
  - Kết quả dự kiến (not found, in use, overlap) trả ra ngoài strategy rồi mới ném `AppException`, như `CreateAsync` trả `null`; dùng enum nhỏ hoặc record kết quả.
  - Bắt vi phạm FK quanh lời gọi strategy, đổi thành `RESOURCE_IN_USE` (xem task-202 § Context).
- `DeleteAsync`: cùng mẫu. Trong transaction: kiểm tồn tại, kiểm booking, `ExecuteDeleteAsync` `ShowtimeSeats` rồi `Showtimes` theo id.
- `SetVisibilityAsync`: `ExecuteUpdateAsync` theo id; 0 dòng thì 404.
- `SoldSeatCount = db.BookingSeats.Count(bs => bs.Booking.ShowtimeId == s.Id && bs.Booking.Status == BookingStatus.Paid)`. Kiểm tên navigation thật trong `src/Domain/Entities/BookingSeat.cs`.
- `MovieIsActive = s.Movie.IsActive`, `AuditoriumName = s.Auditorium.Name`.

## Pattern to mirror
`AdminShowtimeService.CreateAsync` cho transaction và ném lỗi; `tests/Tests/Admin/AdminShowtimeTests.cs` cho test.

## Constraints / Do NOT touch
- Không đổi route và hành vi của `GET auditoriums` và `POST showtimes`. Không sửa `AdminMoviesController` (task-202).

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin"`
