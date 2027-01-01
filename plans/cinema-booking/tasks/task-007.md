---
id: task-007
title: "Admin: list auditoriums and create showtime with seats"
group: 2
depends_on: [task-006]
files:
  - src/Application/Admin/AdminDtos.cs   # new
  - src/Application/Admin/IAdminShowtimeService.cs   # new
  - src/Application/Admin/AdminShowtimeService.cs   # new
  - src/Api/Controllers/AdminController.cs   # new
  - tests/Tests/Admin/AdminShowtimeTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Admin xem danh sách phòng và tạo suất chiếu mới; suất được sinh sẵn `ShowtimeSeats` và không được chồng giờ trong cùng phòng.

## Definition of Done
- [x] POST `/api/admin/showtimes` hợp lệ → 201 `AdminShowtimeDto`, `endsAt` = start + duration + 15 phút, 80 `ShowtimeSeats` `Available`, Vip giá 110 000 khi base 90 000 (TC-23).
- [x] Customer → 403 `FORBIDDEN`; anonymous → 401 `UNAUTHORIZED` cho cả hai endpoint (TC-24).
- [x] Bắt đầu trước `endsAt` của suất khác cùng phòng → 409 `SHOWTIME_OVERLAP`; bắt đầu đúng `endsAt` → 201 (TC-25).
- [x] `startsAt <= now` → 400 `VALIDATION_FAILED` (`errors.startsAt`); `basePriceVnd` ngoài [10 000, 1 000 000] → 400; movie/auditorium không có → 404 `NOT_FOUND` (TC-26).
- [x] GET `/api/admin/auditoriums` → 200 `[{ id, name, seatCount }]` sắp theo `name` (80 và 72) (TC-27).

## Wiring
- Adds: `AdminShowtimeService : IAdminShowtimeService, IApplicationService`; `AdminController`.
- Called from: `AdminController` (`[Route("api/admin")]`, `[Authorize(Policy = AuthPolicies.Admin)]` ở class).
- Reachable from: `GET /api/admin/auditoriums`, `POST /api/admin/showtimes`.

## Context
- `CreateShowtimeRequest(int MovieId, int AuditoriumId, DateTimeOffset StartsAt, long BasePriceVnd)` với
  `[Range(10_000, 1_000_000)]` đặt trên tham số constructor của record (KHÔNG dùng target `property:`, MVC ném lỗi) cho giá. `StartsAt` đổi sang UTC: `StartsAt.UtcDateTime`.
- `AuditoriumDto(int Id, string Name, int SeatCount)`, `AdminShowtimeDto` đúng § Contracts.
- Service `CreateAsync(request, ct)`:
  1. `now` từ `TimeProvider`; `startsAt <= now` → `AppException(ValidationFailed, …) { FieldErrors = { ["startsAt"] = ["Start time must be in the future."] } }`.
  2. Đọc phim (`DurationMinutes`) → không có → `NotFound`; đọc phòng và danh sách ghế → không có → `NotFound`.
  3. `endsAt = ShowtimeRules.EndsAt(startsAt, duration)`.
  4. `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`: `ChangeTracker.Clear()`;
     `BeginTransactionAsync(IsolationLevel.Serializable, ct)`; kiểm chồng giờ
     `Showtimes.AnyAsync(s => s.AuditoriumId == a && s.StartsAt < endsAt && s.EndsAt > startsAt)` → có thì rollback và ném
     `ShowtimeOverlap` (ném sau khi ra khỏi delegate, xem bước 5); không thì thêm `Showtime` + `ShowtimeRules.CreateSeats`,
     `SaveChangesAsync`, commit.
     Serializable để hai admin tạo cùng lúc không cùng lọt (C-14): trên SQL Server một bên deadlock và retry strategy chạy lại
     delegate, lần sau thấy chồng giờ.
  5. Delegate trả kết quả (ví dụ `Showtime?` null khi chồng giờ); ném `AppException` bên ngoài delegate để retry strategy không coi đó là lỗi tạm.
- Danh sách phòng: `Select(a => new AuditoriumDto(a.Id, a.Name, a.Seats.Count))`, `AsNoTracking`.
- Test: dùng `AuthHelper.CreateAdminClientAsync` / `CreateCustomerClientAsync`; giờ tính từ `factory.Clock`. Dùng phòng và
  ngày không trùng suất seed (ví dụ now + 20 ngày) để khỏi vướng chồng giờ với dữ liệu seed.

## Constraints / Do NOT touch
- Không sửa `Program.cs`, `DependencyInjection.cs`, Domain. Không thêm endpoint sửa/xóa suất chiếu.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin"`
