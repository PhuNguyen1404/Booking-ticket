# Giữ ghế

## Vấn đề
Hai người có thể cùng chọn một ghế trong cùng suất và cùng bấm đặt trong một lúc. Nếu cả hai đều thấy ghế trống rồi ghi,
ghế bị bán hai lần. Ghế đã giữ mà không thanh toán phải được trả lại sau 10 phút, và lúc đó người khác phải giữ được.

## Quyết định
- Giữ ghế là một `UPDATE` có điều kiện trên `ShowtimeSeats`, nằm trong transaction. Điều kiện cho phép ghế `Available`,
  hoặc ghế `Held` có `HeldUntil` đã qua. Cập nhật đặt `Status = Held`, `BookingId`, `HeldUntil = now + 10 phút`.
- Đếm số dòng được cập nhật. Nếu ít hơn số ghế yêu cầu thì rollback và trả 409 `SEAT_UNAVAILABLE`, kèm `unavailableSeatIds`.
  `seatIds` không được trùng lặp.
- Booking được tạo trước ở trạng thái `Pending` và `SaveChangesAsync` (Id là Guid do ứng dụng sinh; cần lưu trước vì khóa ngoại `ShowtimeSeats.BookingId` đòi dòng booking đã tồn tại), rồi mới giữ ghế trong cùng transaction.
- Ghế `Held` đã hết hạn được chiếm lại ngay bởi lần giữ sau, không cần job dọn trước.
- Thanh toán kiểm lại: mọi ghế vẫn thuộc booking đó và `HeldUntil` chưa qua. Nếu không, booking không được thanh toán.
- Thanh toán: charge trước khi commit DB. Commit thất bại thì refund. Không gọi cổng thanh toán trong transaction.
- Mọi bước đổi trạng thái (giữ, thanh toán, hủy, sweeper) đều là update có điều kiện và kiểm số dòng, nên gửi lặp không tạo kết quả lặp.

## Phương án đã loại
- Đọc rồi kiểm rồi ghi trong code: hai request song song đều đọc thấy ghế trống và cùng ghi. Lọt khi chạy song song.
- Khóa bi quan hoặc transaction serializable cho cả luồng: chậm, dễ deadlock khi nhiều người chọn ghế cùng lúc.
- `rowversion`: không chạy giống nhau trên SQLite, nên test không kiểm được cùng một hành vi.

## Vì sao có cả `ShowtimeSeats` và `BookingSeats`
- `ShowtimeSeats` là trạng thái hiện hành của từng ghế trong từng suất (`Status`, `BookingId`, `HeldUntil`, `PriceVnd`).
  Đây là bảng bị tranh chấp và được cập nhật có điều kiện.
- `BookingSeats` là lịch sử ghế của một booking, gồm `PriceVnd` chốt lúc đặt. Dữ liệu này không đổi khi ghế bị người khác giữ lại,
  nên hóa đơn và lịch sử luôn đúng dù ghế đã được bán cho người khác.

## Cách kiểm
- Giữ ghế thành công và đúng giá: TC-28.
- Dữ liệu ghế sai (0 ghế, quá 8 ghế, trùng, ghế không thuộc phòng): TC-29.
- Ghế đã có người giữ, trả 409 với danh sách ghế: TC-30.
- Ghế hết hạn giữ được chiếm lại; booking cũ chuyển `Expired`: TC-31.
- Suất không hợp lệ (đã bắt đầu, không tồn tại, chưa đăng nhập): TC-32.
- Truy cập booking của người khác trả 404: TC-33.
- Tranh chấp thật trên SQL Server, 20 request song song: TC-35. Test này bị Skip cho tới khi có SQL Server
  (biến môi trường `CINEMABOOKING_TEST_SQLSERVER`). Ngữ nghĩa khóa của SQL Server chưa được chứng minh bằng SQLite.
