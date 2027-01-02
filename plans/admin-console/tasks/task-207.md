---
id: task-207
title: Pay a booking with combos
group: 2
depends_on: [task-206]
files:
  - src/Application/Bookings/PayBookingRequest.cs
  - src/Application/Bookings/IBookingPaymentService.cs
  - src/Application/Bookings/BookingPaymentService.cs
  - src/Api/Controllers/BookingPaymentsController.cs
  - src/Application/Bookings/BookingDtos.cs
  - src/Application/Bookings/BookingQueries.cs
  - src/Application/Common/ErrorCodes.cs
  - src/Api/Errors/ErrorStatusMap.cs
  - tests/Tests/Bookings/PayWithCombosTests.cs   # new
  - tests/Tests/Api/ErrorHandlingTests.cs
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Khách gửi combo cùng lệnh thanh toán. Số tiền thu gồm tiền ghế và tiền combo. Combo được lưu với giá chốt trong cùng commit
chuyển booking sang Paid. Hủy vé hoàn đủ vì số tiền hoàn lấy từ `Payment.AmountVnd`.

## Definition of Done
- [x] `PayBookingRequest(PaymentOutcome? SimulateOutcome, [MaxLength(10)] IReadOnlyList<ComboLineRequest>? Combos)`, với `ComboLineRequest` như § Shared names. Thiếu `combos` thì hành vi cũ và `combos` trả về là mảng rỗng (TC-45).
- [x] Pay có combo: gateway thu `TotalVnd + Σ quantity × PriceVnd`. Khi commit: `Booking.TotalVnd` = số đó, có các dòng `BookingCombo`, `Payment.AmountVnd` = số đó (TC-38).
- [x] Combo không tồn tại hoặc `IsActive == false`: 409 `COMBO_UNAVAILABLE`, gateway không được gọi, booking vẫn Pending (TC-39).
- [x] `comboId` trùng: 400 field `combos`. `quantity` 0 hoặc 11, hoặc 11 dòng: 400 (TC-40).
- [x] Bị từ chối: payment Declined ghi số tiền có combo, chưa có `BookingCombo`. Thử lại thành công thì combo lưu đúng một lần (TC-41).
- [x] Hủy vé đã Paid có combo: gateway nhận lệnh hoàn đúng số tiền đã thu (TC-42).
- [x] Đổi giá combo sau khi mua không đổi `unitPriceVnd` và `totalVnd` của booking (TC-43).
- [x] Pay lại booking đã Paid, kèm combo khác: 200, không thu thêm, combo không đổi (TC-44).
- [x] `ErrorCodes.ComboUnavailable = "COMBO_UNAVAILABLE"`, map 409, không retryable.
- [x] `BookingDto` thêm tham số cuối `IReadOnlyList<BookingComboDto> Combos`, sắp theo `Name`. `BookingQueries` nạp nó (cùng truy vấn hoặc một truy vấn phụ, không theo từng dòng).

## Wiring
- Changes: `IBookingPaymentService.PayAsync(int userId, Guid bookingId, PaymentOutcome outcome, IReadOnlyList<ComboLineRequest> combos, CancellationToken ct)`. Controller truyền `request.Combos ?? []`.
- Reachable from: `POST /api/bookings/{id}/pay`. Web dùng ở task-209.

## Context
Thứ tự trong `PayAsync`. Giữ nguyên cấu trúc hiện có: thu tiền ngoài transaction, commit có điều kiện, hoàn tiền bù khi commit không thành.
1. Kiểm dòng combo trùng `ComboId` trước khi đọc DB: lỗi field `combos` "Each combo may appear only once.".
2. Đọc booking như hiện tại. Nếu Paid thì trả luôn như hiện tại, trước khi đụng tới combo.
3. Đọc combo: `db.Combos.AsNoTracking().Where(c => ids.Contains(c.Id) && c.IsActive).Select(c => new { c.Id, c.PriceVnd })`. Số dòng đọc được khác số id thì ném `COMBO_UNAVAILABLE` ("A combo is no longer available."). Đặt kiểm tra này sau kiểm tra hết hạn hoặc NotPending sẵn có.
4. `seatTotal = booking.TotalVnd` (đang Pending nên chỉ có tiền ghế); `amount = seatTotal + Σ`. Thay mọi chỗ đang dùng `booking.TotalVnd` làm số tiền thu, ghi payment Declined hoặc hoàn tiền bằng `amount`.
5. Trong `CommitAsync`:
   - lệnh `ExecuteUpdateAsync` chuyển Pending sang Paid thêm điều kiện `b.TotalVnd == seatTotal` và set `TotalVnd = amount`;
   - sau khi đếm đúng 1 dòng và ghế được xác nhận, `db.BookingCombos.AddRange(...)` với `UnitPriceVnd` = giá đọc ở bước 3, rồi `SaveChangesAsync` trong cùng transaction, trước commit.
   Số dòng 0 thì đi nhánh NotPending sẵn có (hoàn tiền).
6. Trước khi tạo dòng mới, đọc kỹ `IsCommittedAsync` và nhánh "commit whose answer was lost" để bảo đảm khi retry của execution strategy chạy lại thì không thêm `BookingCombo` lần hai (TC-41).
- Cancel: `BookingCancellationService` đã hoàn `payment.AmountVnd`, không phải sửa; chỉ cần test TC-42.
- `BookingComboDto` lấy tên từ `x.Combo.Name`.

## Rules for this task
- Đọc `docs/design-docs/seat-hold.md` và `docs/design-docs/booking-states.md` trước khi sửa.
- Mọi gọi gateway vẫn qua `PaymentGatewayCalls` (lesson).

## Pattern to mirror
`tests/Tests/Bookings/PayBookingTests.cs` và `CancelBookingTests.cs`: `ScriptedPaymentGateway` để kiểm số tiền thu và hoàn, số lần gọi.

## Constraints / Do NOT touch
- Không sửa `BookingCancellationService`, sweeper. Các test thanh toán và hủy cũ phải còn xanh mà không phải sửa, trừ chỗ dựng `BookingDto` bằng tay nếu có.

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Bookings"`
