---
id: task-010
title: Cancel a booking and sweep expired holds
group: 3
depends_on: [task-008]
files:
  - src/Application/Bookings/IBookingCancellationService.cs   # new
  - src/Application/Bookings/BookingCancellationService.cs   # new
  - src/Application/Bookings/IBookingExpiryService.cs   # new
  - src/Application/Bookings/BookingExpiryService.cs   # new
  - src/Api/Controllers/BookingCancellationsController.cs   # new
  - src/Api/Background/BookingExpirySweeper.cs   # new
  - src/Api/Program.cs
  - tests/Tests/Bookings/CancelBookingTests.cs   # new
  - tests/Tests/Bookings/BookingExpiryTests.cs   # new
  - tests/Tests/Bookings/BookingExpirySweeperTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Hủy booking (đang giữ hoặc đã thanh toán, có hoàn tiền) và dọn định kỳ các booking hết hạn để nhả ghế.

## Definition of Done
- [x] Hủy `Pending` còn hạn → 200 `Cancelled`, `cancelledAt`; ghế `Available`, `BookingId`/`HeldUntil` null (TC-43).
- [x] Hủy `Paid` khi còn ≥ `CancelCutoffMinutes` trước giờ chiếu → 200 `Cancelled`, `refundStatus` `Refunded`; ghế `Available`; payment `Refunded`; `RefundCount` 1 (TC-44).
- [x] Còn 29 phút → 409 `CANCEL_WINDOW_CLOSED`, không đổi gì (TC-45).
- [x] Hủy lần hai → 200 `Cancelled`, `RefundCount` vẫn 1 (TC-46).
- [x] Refund trả `Succeeded=false` → 200 `Cancelled`, `refundStatus` `Pending`; payment `RefundPending`; log Warning có bookingId (TC-47).
- [x] Hủy `Pending` đã hết hạn → 409 `BOOKING_EXPIRED` (TC-48).
- [x] `ExpireOverdueAsync`: booking quá hạn → `Expired`, ghế giữ quá hạn → `Available`, ghế đã bị người khác giữ lại (còn hạn) không đổi; chạy lần hai trả 0 (TC-49).
- [x] Sweeper: vòng 1 service ném → log Error, vòng 2 vẫn gọi service (TC-50).

## Wiring
- Adds: `BookingCancellationService`, `BookingExpiryService` (cả hai `IApplicationService`), `BookingCancellationsController`, `BookingExpirySweeper`.
- Called from: controller `[Route("api/bookings")]`, `[Authorize]`, action `POST {id:guid}/cancel`;
  `Program.cs`: `builder.Services.AddHostedService<BookingExpirySweeper>();` cạnh các đăng ký dịch vụ.
- Reachable from: `POST /api/bookings/{id}/cancel`; sweeper chạy trong host mỗi `ExpirySweepSeconds`.

## Context
**CancelAsync(int userId, Guid id, CancellationToken ct)**:
1. Đọc booking (lọc `UserId`) gồm `Status`, `ExpiresAt`, `Showtime.StartsAt` → không có → `NotFound`.
2. `Cancelled` → trả DTO (`BookingQueries.GetDtoAsync`). `Expired` (lưu trong DB) hoặc `Pending` mà `EffectiveStatus(now) == Expired` → `BookingExpired`.
3. `Pending`: `strategy.ExecuteAsync`, transaction:
   `Bookings.Where(Id == id && Status == Pending).ExecuteUpdate(Status = Cancelled, CancelledAt = now, UpdatedAt = now)` → 0: rollback, báo `Changed`;
   `ShowtimeSeats.Where(BookingId == id && Status == Held).ExecuteUpdate(Status = Available, BookingId = null, HeldUntil = null)`; commit.
4. `Paid`: `now > StartsAt - CancelCutoffMinutes` → `CancelWindowClosed` (đúng 30 phút vẫn được hủy).
   Transaction: booking `Paid → Cancelled` có điều kiện (0 → rollback, `Changed`); ghế `Where(BookingId == id && Status == Booked)` → `Available`, `BookingId = null`;
   `Payments.Where(BookingId == id && Status == Succeeded)` → `RefundPending`, `UpdatedAt`; commit.
   Sau commit (ngoài transaction): với mỗi payment `RefundPending` của booking → `RefundAsync(ProviderReference!, AmountVnd)` với timeout
   `PaymentTimeoutSeconds`; thành công → `Where(Id == p.Id && Status == RefundPending)` → `Refunded`; thất bại/exception (trừ hủy request) →
   `LogWarning("Refund pending for booking {BookingId}", id)`, giữ `RefundPending`. Lý do (comment): DB trước, bước không đảo ngược sau, lặp lại được (BE-15).
5. `Changed` → đọc lại: đã `Cancelled` → trả DTO (hủy song song đã thắng); khác → `BookingNotPending`.
6. Trả DTO.

**ExpireOverdueAsync(CancellationToken ct) → Task<int>**: `strategy.ExecuteAsync`, transaction:
`Bookings.Where(Status == Pending && ExpiresAt < now).ExecuteUpdate(Status = Expired, UpdatedAt = now)` (số dòng là kết quả);
`ShowtimeSeats.Where(Status == Held && HeldUntil < now).ExecuteUpdate(Status = Available, BookingId = null, HeldUntil = null)`; commit.
An toàn khi nhiều instance chạy cùng lúc (điều kiện trong WHERE) — comment một dòng.

**BookingExpirySweeper : BackgroundService** (inject `IServiceScopeFactory`, `IOptions<BookingOptions>`, `TimeProvider`, `ILogger<…>`):
- `ExpirySweepEnabled == false` → `LogInformation` và return.
- `using var timer = new PeriodicTimer(TimeSpan.FromSeconds(ExpirySweepSeconds), timeProvider);`
  `while (await timer.WaitForNextTickAsync(stoppingToken))` { tạo scope, `ExpireOverdueAsync(stoppingToken)`; > 0 → `LogInformation`;
  `catch (Exception ex) when (!stoppingToken.IsCancellationRequested)` (ISSUES I7) → `LogError(ex, …)` và tiếp tục }.

**Test**:
- Cancel: dùng `ScriptedPaymentGateway.Install`; tạo suất now+2h (TC-44) và now+29m… (TC-45: tạo suất now+1d, trả tiền, rồi `Clock.Advance` tới còn 29 phút). TC-47: `OnRefund` trả `new PaymentResult(false, null, "refund_failed")`.
- Expiry (TC-49): gọi service qua scope của factory (`factory.Services.CreateScope()`); dựng X (ghế 1,2), Y (ghế 3) bằng API, `Clock.Advance(11m)`, Z giữ ghế 3 bằng API, rồi gọi `ExpireOverdueAsync` hai lần.
- Sweeper (TC-50): không dùng factory; `ServiceCollection` với `IBookingExpiryService` giả (lần 1 ném, lần 2 đếm), `FakeTimeProvider`,
  `Options.Create(new BookingOptions { ExpirySweepSeconds = 10 })`, `NullLogger` hoặc logger ghi lại; `StartAsync`, `Advance(10s)` hai lần,
  chờ tối đa 5 s bằng vòng lặp kiểm số lần gọi (không `Thread.Sleep` cố định), `StopAsync`.

## Constraints / Do NOT touch
- Không sửa `BookingService.cs`, `BookingQueries.cs`, `BookingsController.cs`, `DependencyInjection.cs`, Domain.
- Trong `Program.cs` chỉ thêm đúng một dòng `AddHostedService`.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Bookings.CancelBookingTests|FullyQualifiedName~CinemaBooking.Tests.Bookings.BookingExpiryTests|FullyQualifiedName~CinemaBooking.Tests.Bookings.BookingExpirySweeperTests"`
