# Booking states — Cinema Booking

Sơ đồ trạng thái của `Booking` và bảng chuyển trạng thái. Trạng thái trong API là **trạng thái hiệu lực** (`Booking.EffectiveStatus(now)`): một booking `Pending` có `ExpiresAt` đã qua được hiển thị là `Expired` ngay cả khi sweeper chưa chạy.

```mermaid
stateDiagram-v2
    [*] --> Pending : POST /api/bookings (giữ ghế 10 phút)
    Pending --> Paid : pay (ghế còn thuộc booking, chưa hết hạn)
    Pending --> Expired : quá 10 phút (sweeper hoặc đọc hiệu lực)
    Pending --> Cancelled : cancel
    Paid --> Cancelled : cancel trước giờ chiếu 30 phút, hoàn tiền toàn bộ
    Paid --> [*]
    Expired --> [*]
    Cancelled --> [*]
```

`Paid`, `Expired` và `Cancelled` là trạng thái cuối, riêng `Paid` còn có thể chuyển sang `Cancelled` như bảng dưới.

## Bảng chuyển trạng thái

| Từ | Sang | Kích hoạt bởi | Điều kiện |
| --- | --- | --- | --- |
| (khởi tạo) | `Pending` | `POST /api/bookings` | Ghế được giữ thành công bằng `UPDATE` có điều kiện; `ExpiresAt` = now + 10 phút |
| `Pending` | `Paid` | `POST /api/bookings/{id}/pay` | Mọi ghế vẫn thuộc booking (`BookingId` khớp) và `HeldUntil` chưa qua; cổng thanh toán báo thành công |
| `Pending` | `Expired` | Sweeper (`BookingExpiryService`) hoặc đọc hiệu lực | `ExpiresAt` < now; ghế của booking được nhả về `Available` |
| `Pending` | `Cancelled` | `POST /api/bookings/{id}/cancel` | Chỉ cần booking đang `Pending`; ghế được nhả về `Available` |
| `Paid` | `Cancelled` | `POST /api/bookings/{id}/cancel` | Còn ít nhất 30 phút trước giờ chiếu; payment chuyển sang `RefundPending` rồi `Refunded` sau khi hoàn tiền; ghế về `Available` |

Cancel lặp lại trên booking đã `Cancelled` trả 200 với booking hiện tại; pay lặp lại trên booking đã `Paid` trả 200 mà không charge lại. Cancel `Paid` sau cutoff 30 phút bị từ chối với `CANCEL_WINDOW_CLOSED` (409).

## Số tiền thu khi thanh toán

Khi `Pending` chuyển sang `Paid`, số tiền thu = tiền ghế (`TotalVnd` hiện tại) + Σ `quantity × PriceVnd` của các combo khách chọn, với giá lấy tại lúc thanh toán. `TotalVnd` được cập nhật thành số tiền thu trong cùng commit chuyển sang `Paid`, và các dòng `BookingCombos` được lưu trong commit đó với giá chốt. Pay lặp lại trên booking đã `Paid` trả booking như cũ và bỏ qua combo gửi kèm.

## Trạng thái ghế (`ShowtimeSeat`)

Một dòng `ShowtimeSeats` chuyển như sau: `Available → Held` khi giữ ghế; `Held → Booked` khi thanh toán thành công; `Held → Available` khi booking bị hủy hoặc hết hạn; `Booked → Available` khi hủy vé `Paid`. Trạng thái `Held` có hiệu lực tới `HeldUntil`; khi `HeldUntil` đã qua, ghế được coi là `Available` ngay cả khi chưa được cập nhật.
