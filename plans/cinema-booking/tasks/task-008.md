---
id: task-008
title: Hold seats, booking reads and fake payment gateway
group: 3
depends_on: [task-007]
files:
  - src/Application/Abstractions/IPaymentGateway.cs   # new
  - src/Application/Bookings/BookingDtos.cs   # new
  - src/Application/Bookings/BookingQueries.cs   # new
  - src/Application/Bookings/IBookingService.cs   # new
  - src/Application/Bookings/BookingService.cs   # new
  - src/Infrastructure/Payments/FakePaymentGateway.cs   # new
  - src/Infrastructure/DependencyInjection.cs
  - src/Api/Controllers/BookingsController.cs   # new
  - tests/Tests/Support/ScriptedPaymentGateway.cs   # new
  - tests/Tests/Support/SqlServerFactAttribute.cs   # new
  - tests/Tests/Bookings/HoldSeatsTests.cs   # new
  - tests/Tests/Bookings/BookingReadTests.cs   # new
  - tests/Tests/Bookings/SqlServerConcurrencyTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Giữ ghế 10 phút một cách an toàn khi nhiều người tranh cùng ghế, xem một booking và danh sách booking của mình; thêm cổng
thanh toán giả lập mà task-009 và task-010 dùng.

## Definition of Done
- [x] Giữ 2 ghế trống → 201 + `Location: /api/bookings/{id}`; `Pending`, `expiresAt` = now + `HoldMinutes`, `totalVnd` = tổng giá; ghế `Held` có `BookingId`, `HeldUntil`; 2 dòng `BookingSeats` (TC-28).
- [x] 0 ghế, > `MaxSeatsPerBooking`, id trùng, ghế không thuộc suất → 400 `VALIDATION_FAILED` (`errors.seatIds`), không ghế nào đổi (TC-29).
- [x] Có ghế đang bị giữ → 409 `SEAT_UNAVAILABLE`, `retryable` true, `unavailableSeatIds` đúng; các ghế còn lại không đổi; không còn booking nào được tạo (TC-30).
- [x] Ghế giữ đã hết hạn thì người khác giữ được; booking cũ đọc ra `Expired` (TC-31).
- [x] Suất đã bắt đầu → 409 `SHOWTIME_CLOSED`; suất không có → 404; không đăng nhập → 401 (TC-32).
- [x] GET `/api/bookings/{id}`: chủ → 200 đủ ghế và trạng thái hiệu lực; người khác → 404 (TC-33).
- [x] GET `/api/bookings/mine` phân trang, mới nhất trước, chỉ của mình (TC-34).
- [x] `[SqlServerFact]` 20 request song song giữ cùng ghế: đúng 1 × 201, 19 × 409, không 500; Skip khi thiếu `CINEMABOOKING_TEST_SQLSERVER` (TC-35).

## Wiring
- Adds: `BookingService : IBookingService, IApplicationService`; `BookingQueries`; `IPaymentGateway` + `FakePaymentGateway`; `BookingsController`.
- Called from: `BookingsController`; `AddInfrastructure` thêm `services.AddSingleton<IPaymentGateway, FakePaymentGateway>();`.
- Reachable from: `POST /api/bookings`, `GET /api/bookings/{id:guid}`, `GET /api/bookings/mine`. `IPaymentGateway` được task-009/010 dùng trong cùng group.

## Context
**DTO** (`BookingDtos.cs`): `HoldSeatsRequest(int ShowtimeId, int[] SeatIds)` (`[Required]` cả hai);
`BookingDto`, `BookingSeatDto(int SeatId, string Row, int Number, long PriceVnd)`, `BookingSummaryDto` đúng § Contracts;
`RefundStatus` là `string?`, chỉ có giá trị khi trạng thái hiệu lực là `Cancelled`: còn payment `RefundPending` → `"Pending"`, có `Refunded` → `"Refunded"`, còn lại null (không dựa vào thứ tự `CreatedAt`; ISSUES I8).

**BookingQueries.GetDtoAsync** (một chỗ duy nhất dựng `BookingDto`): lọc `Id == bookingId && UserId == userId`,
`AsNoTracking`, project `Showtime.Movie.Title`, `Showtime.Auditorium.Name`, `Showtime.StartsAt`, ghế từ `BookingSeats`
(join `Seat` lấy Row/Number, sắp Row rồi Number), payment mới nhất theo `CreatedAt`; `status` = `EffectiveStatus(utcNow)`
(dựng entity tạm như task-005). Không có → null.

**BookingService.HoldAsync(int userId, HoldSeatsRequest req, CancellationToken ct)** — đúng thứ tự:
1. Validate: `SeatIds` không null, 1..`MaxSeatsPerBooking`, không trùng → sai thì `ValidationFailed` với `FieldErrors["seatIds"]`.
2. `now`; showtime (`AuditoriumId`, `StartsAt`) không có → `NotFound`; `StartsAt <= now` → `ShowtimeClosed`.
3. `ShowtimeSeats.CountAsync(s => s.ShowtimeId == id && ids.Contains(s.SeatId))` khác `ids.Length` → `ValidationFailed` (`seatIds`).
4. `strategy.ExecuteAsync` (delegate trả `Guid?`):
   `ChangeTracker.Clear()`; `BeginTransactionAsync`; tạo `Booking { Id = Guid.CreateVersion7(), UserId, ShowtimeId, Status = Pending, ExpiresAt = now + HoldMinutes, CreatedAt = UpdatedAt = now, TotalVnd = 0 }`, `SaveChangesAsync`;
   `ExecuteUpdateAsync` đúng như spec gốc:
   ```csharp
   .Where(s => s.ShowtimeId == showtimeId && ids.Contains(s.SeatId)
       && (s.Status == SeatStatus.Available || (s.Status == SeatStatus.Held && s.HeldUntil < now)))
   .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SeatStatus.Held)
       .SetProperty(s => s.BookingId, booking.Id)
       .SetProperty(s => s.HeldUntil, booking.ExpiresAt), ct);
   ```
   `updated != ids.Length` → `RollbackAsync`, trả null. Ngược lại đọc `PriceVnd` của ghế vừa giữ (`BookingId == booking.Id`),
   thêm `BookingSeat` cho từng ghế, `booking.TotalVnd = sum`, `SaveChangesAsync`, `CommitAsync`, trả `booking.Id`.
5. null → tính `unavailableSeatIds` = ghế trong `ids` mà KHÔNG (`Available` hoặc (`Held` và `HeldUntil < now`)), sắp tăng;
   ném `AppException(SeatUnavailable, "Some seats are no longer available.") { Extensions = { ["unavailableSeatIds"] = arr } }`
   — ném ngoài delegate.
6. Trả `BookingQueries.GetDtoAsync(...)`.
Ghi chú (đặt thành comment ngắn trong code): điều kiện WHERE + đếm dòng là thứ chống giữ trùng; SQL Server đánh giá lại
điều kiện sau khi chờ khóa hàng; deadlock được retry strategy chạy lại cả delegate.

**ListMineAsync(userId, page, pageSize)**: `Paging.Normalize`; `OrderByDescending(CreatedAt).ThenByDescending(Id)`;
`BookingSummaryDto` với `SeatCount = b.Seats.Count`; status hiệu lực tính trong bộ nhớ sau khi lấy trang.
**GetAsync(userId, id)**: `BookingQueries` → null thì `NotFound`.

**IPaymentGateway** đúng § Shared names. **FakePaymentGateway** (stateless, thread-safe): charge `Success` →
`PaymentResult(true, "FAKE-" + Guid.NewGuid().ToString("N"), null)`; `Declined` → `PaymentResult(false, null, "card_declined")`;
refund → `PaymentResult(true, providerReference, null)`. Không delay.

**Controller** `[Route("api/bookings")]`, `[Authorize]` ở class: `POST` → `CreatedAtAction(nameof(Get), new { id }, dto)`;
`GET {id:guid}`; `GET mine` (`[FromQuery] int? page, int? pageSize`). userId = `User.GetUserId()`.

**Test support**:
- `ScriptedPaymentGateway` đúng § Shared names (task-009/010 dùng).
- `SqlServerFactAttribute : FactAttribute` — constructor đặt `Skip = "Set CINEMABOOKING_TEST_SQLSERVER to a SQL Server connection string to run."` khi biến môi trường rỗng.
- `SqlServerConcurrencyTests`: factory với `Database:Provider=SqlServer`, `ConnectionStrings:Default` = biến môi trường + `;Database=cb_test_{Guid:N}`
  và `Database:MigrateOnStartup=true`; tạo 20 customer client, `Task.WhenAll` 20 POST cùng 1 ghế; kiểm đếm; cuối test `EnsureDeletedAsync`.
  (Factory dùng `SqliteConnection` giữ DB chỉ khi provider là Sqlite — nếu `CinemaApiFactory` không cho phép, xử lý bằng cách
  tạo factory con trong file test này; KHÔNG sửa `CinemaApiFactory.cs`.)
- TC-31: A giữ ghế, `factory.Clock.Advance(11 phút)`, B giữ cùng ghế → 201; A GET → `Expired`.
- TC-32 suất đã bắt đầu: tạo suất now+1h rồi `Clock.Advance(2h)`.

## Constraints / Do NOT touch
- Không sửa `Program.cs`, Domain, `CinemaApiFactory.cs`. Không gọi cổng thanh toán ở task này.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Bookings.HoldSeatsTests|FullyQualifiedName~CinemaBooking.Tests.Bookings.BookingReadTests|FullyQualifiedName~CinemaBooking.Tests.Bookings.SqlServerConcurrencyTests"`
