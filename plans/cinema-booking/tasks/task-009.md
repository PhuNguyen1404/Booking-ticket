---
id: task-009
title: Pay a booking with simulated payment
group: 3
depends_on: [task-008]
files:
  - src/Application/Bookings/PayBookingRequest.cs   # new
  - src/Application/Bookings/IBookingPaymentService.cs   # new
  - src/Application/Bookings/BookingPaymentService.cs   # new
  - src/Api/Controllers/BookingPaymentsController.cs   # new
  - tests/Tests/Bookings/PayBookingTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Thanh toán giả lập cho booking `Pending`: chỉ thành công khi mọi ghế vẫn thuộc booking và chưa hết hạn; không bao giờ giữ
tiền của một thanh toán không thành vé; gửi lặp không trừ tiền hai lần.

## Definition of Done
- [x] Thành công → 200 `Paid`, `paidAt` = now; ghế `Booked`, `HeldUntil` null; đúng 1 payment `Succeeded` = `totalVnd` (TC-36).
- [x] `Declined` → 402 `PAYMENT_DECLINED`; booking `Pending`, ghế `Held`; 1 payment `Declined`; trả lại với Success → 200 (TC-37).
- [x] Hết hạn trước khi trả → 409 `BOOKING_EXPIRED`, `ChargeCount` = 0 (TC-38).
- [x] Hết hạn trong lúc charge (ghế bị người khác giữ lại) → 409 `BOOKING_EXPIRED`; `RefundCount` = 1; payment `Refunded`; booking không `Paid` (TC-39).
- [x] Trả lần hai khi đã `Paid` → 200, `ChargeCount` vẫn 1, 1 payment `Succeeded` (TC-40).
- [x] Booking `Cancelled` → 409 `BOOKING_NOT_PENDING`; của người khác → 404 (TC-41).
- [x] Cổng ném lỗi hoặc quá `PaymentTimeoutSeconds` → 502 `PAYMENT_PROVIDER_ERROR`, `retryable` true; booking `Pending`; không payment `Succeeded` (TC-42).

## Wiring
- Adds: `BookingPaymentService : IBookingPaymentService, IApplicationService`; `BookingPaymentsController`.
- Called from: `BookingPaymentsController` `[Route("api/bookings")]`, `[Authorize]`, action `POST {id:guid}/pay`.
- Reachable from: `POST /api/bookings/{id}/pay`.

## Context
`PayBookingRequest(PaymentOutcome? SimulateOutcome)` — thiếu → `Success`. Body rỗng `{}` hợp lệ.

`PayAsync(int userId, Guid bookingId, PaymentOutcome outcome, CancellationToken ct)` — đúng thứ tự:
1. Đọc booking (`AsNoTracking`, lọc `UserId`): `Status`, `ExpiresAt`, `TotalVnd`, `SeatCount = Seats.Count` → không có → `NotFound`.
2. `Status == Paid` → trả `BookingQueries.GetDtoAsync` (không gọi cổng).
3. `Status` là `Cancelled` hoặc `Expired` → `BookingNotPending`; `EffectiveStatus(now) == Expired` → `BookingExpired`.
4. Charge ngoài mọi transaction, với `CancellationTokenSource.CreateLinkedTokenSource(ct)` + `CancelAfter(PaymentTimeoutSeconds)`:
   - `OperationCanceledException` khi `ct` chưa hủy (tức timeout) hoặc exception khác từ cổng → `LogWarning(ex, "Payment charge failed for booking {BookingId}", id)`, ném `PaymentProviderError`.
   - `ct` của request đã hủy → để `OperationCanceledException` lan ra.
   - `!Succeeded` → thêm `Payment { Status = Declined, AmountVnd, ProviderReference, CreatedAt = UpdatedAt = now }`, `SaveChangesAsync`, ném `PaymentDeclined`.
5. `now2` = đọc lại `TimeProvider` (thời gian đã trôi trong lúc charge). `strategy.ExecuteAsync` (delegate trả enum `Paid | NotPending | Expired`):
   `ChangeTracker.Clear()`; transaction;
   a. `Bookings.Where(b => b.Id == id && b.Status == Pending).ExecuteUpdateAsync(Status = Paid, PaidAt = now2, UpdatedAt = now2)` → 0 thì rollback, `NotPending`.
   b. `ShowtimeSeats.Where(s => s.BookingId == id && s.Status == Held && s.HeldUntil >= now2).ExecuteUpdateAsync(Status = Booked, HeldUntil = null)` → khác `SeatCount` thì rollback, `Expired`.
   c. thêm `Payment { Status = Succeeded, … }`, `SaveChangesAsync`, commit, `Paid`.
6. Kết quả khác `Paid` → refund ngoài transaction (cùng cách timeout; lỗi → `LogError` kèm bookingId, payment ghi `RefundPending`
   thay vì `Refunded`), thêm `Payment` với `ProviderReference` của charge, `SaveChangesAsync`. Rồi:
   `NotPending` → đọc lại booking: `Paid` → trả DTO (lần trả song song khác đã thắng; vẫn refund lần này); còn lại → `BookingNotPending`.
   `Expired` → `BookingExpired`.
7. Trả `BookingQueries.GetDtoAsync`.
Lý do thứ tự (đặt comment ngắn): không giữ transaction khi gọi mạng (BE-14); charge trước, commit sau, thất bại thì refund (BE-15).
Hạn chế đã chấp nhận (comment): timeout khi charge có thể đã trừ tiền ở nhà cung cấp thật — cổng giả không gặp.

**Test** (`ScriptedPaymentGateway.Install(factory)` trước `CreateClient`):
- TC-39: đặt clock tới `ExpiresAt` − 3 s trước khi trả; `OnCharge` = advance 4 s (vượt hạn giữ nhưng chưa tới timeout charge), dùng client user khác POST `/api/bookings` giữ cùng ghế (phải 201), rồi trả thành công.
- TC-42: `OnCharge` ném `TimeoutException`; và cổng treo (tôn trọng hoặc bỏ qua token) rồi `factory.Clock.Advance` quá `PaymentTimeoutSeconds` — timeout chạy theo `TimeProvider` qua `PaymentGatewayCalls` (ISSUES I6), không chờ đồng hồ thật.
- Đếm payment bằng `factory.ExecuteDbAsync`.

## Constraints / Do NOT touch
- Không sửa `BookingService.cs`, `BookingQueries.cs`, `BookingsController.cs`, `Program.cs`, `DependencyInjection.cs`.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Bookings.PayBookingTests"`
