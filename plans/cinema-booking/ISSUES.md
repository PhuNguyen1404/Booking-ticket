# Issues — Cinema Booking

## Group 1 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I1 | must-fix | `.editorconfig` do `dotnet new` sinh không đặt `end_of_line` (dotnet format đòi CRLF trên Windows) và đặt `insert_final_newline = false`, trái với file LF có dòng trống cuối mà agent viết và với `.gitattributes` (`text=auto`, LF) | G1…G91 | `.editorconfig` | đặt `end_of_line = lf`, `insert_final_newline = true` cho `[*]`; chạy `dotnet format whitespace` một lần | open |
| I2 | should-fix | Test TC-8 chỉ kiểm cửa sổ thời gian và thứ tự, không kiểm suất thuộc đúng phim → bỏ điều kiện `MovieId` vẫn xanh | F1 | `tests/Tests/Api/MoviesEndpointsTests.cs` | assert mọi `movieId` bằng phim được hỏi; thêm suất của phim khác trong cửa sổ và ca biên đúng now+14d | fixed |
| I3 | nit | ERD thiếu quan hệ `Showtimes 1–n BookingSeats` dù FK có trong model | review note | `docs/design-docs/erd.md` | thêm đường quan hệ và một dòng giải thích | fixed |
| I4 | nit | `seat-hold.md` nói SaveChanges "để có Id", nhưng Id là Guid do ứng dụng sinh; lý do thật là FK `ShowtimeSeats.BookingId` cần dòng booking tồn tại trước | review note | `docs/design-docs/seat-hold.md` | sửa câu | fixed |
| I5 | nit | Dev SQLite dùng `EnsureCreated` và seed suất chiếu chỉ 3 ngày từ lần chạy đầu; README không nói cách làm mới DB | review note | `README.md` | thêm cách xóa `cinemabooking.dev.db` để tạo lại schema và suất chiếu | fixed |

## Group 1 · round 2

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I1 | must-fix | Round 1 chỉ sửa working tree: `.gitattributes` là `* text=auto` không có `eol`, máy có `core.autocrlf=true` → mọi checkout/clone trên Windows ghi CRLF, trái `end_of_line = lf` → gate `format` đỏ sau khi commit | re-review I1 | `.gitattributes` | cần người dùng cho phép sửa `.gitattributes` thành `* text=auto eol=lf` (SYSTEM-CONTEXT § Constraints đang cấm đụng file này) | fixed |

## Group 3 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I6 | should-fix | Timeout khi gọi cổng thanh toán được viết ba kiểu (charge và refund của pay dùng đồng hồ thật, không `WaitAsync`; refund của cancel dùng `TimeProvider` + `WaitAsync`, link với request) → cổng bỏ qua token làm `/pay` treo; refund sau commit của cancel bị hủy khi client ngắt kết nối | F1, note "client ngắt kết nối sau CancelPaidAsync" | `BookingPaymentService.ChargeAsync`, `BookingPaymentService.TryRefundAsync`, `BookingCancellationService.RefundAsync` | một helper trong `src/Application/Bookings/` (ví dụ `PaymentGatewayCalls`): `TimeProvider`, `PaymentTimeoutSeconds`, `WaitAsync`; charge link với request, mọi refund sau khi đã có tiền thì KHÔNG link với request (giống pay hiện nay). Cả ba chỗ dùng chung. TC-42 timeout chuyển sang `factory.Clock.Advance` (không chờ thật); thêm test charge treo bỏ qua token → 502 | fixed |
| I7 | should-fix | Sweeper lọc `ex is not OperationCanceledException` → một OCE không đến từ `stoppingToken` (timeout DB) lọt ra, mặc định `StopHost` dừng cả API | note sweeper (task-010 và review) | `src/Api/Background/BookingExpirySweeper.cs` | `catch (Exception ex) when (!stoppingToken.IsCancellationRequested)`; thêm test: service ném `OperationCanceledException` ở vòng 1, vòng 2 vẫn chạy | fixed |
| I8 | should-fix | `refundStatus` lấy từ payment mới nhất theo `CreatedAt` → cửa sổ hẹp khi hai lần pay song song, booking `Paid` có thể hiện `Refunded`; bằng `CreatedAt` thì thứ tự không xác định | note refundStatus | `src/Application/Bookings/BookingQueries.cs` (và comment ở `BookingPaymentService.RefundAsync`) | chỉ tính `refundStatus` khi trạng thái hiệu lực là `Cancelled`: có payment `RefundPending` → `"Pending"`, ngược lại có `Refunded` → `"Refunded"`, không có → null; bỏ phụ thuộc vào thứ tự `CreatedAt` và sửa comment cho đúng | fixed |
| I9 | should-fix | Cancel gọi refund với `payment.ProviderReference!`; pay có thể ghi `RefundPending` với reference null → cổng giả trả Succeeded và payment bị đánh `Refunded` dù không hoàn gì | note C-22 | `BookingCancellationService.RefundAsync` | reference null → không gọi cổng, giữ `RefundPending`, `LogWarning` kèm bookingId và paymentId; test cho trường hợp này | fixed |
| I10 | nit | Cancel `Paid`: refund thành công nhưng update `RefundPending → Refunded` ném lỗi → người dùng nhận 500 cho lần hủy đã xong | note | `BookingCancellationService` | bắt lỗi của bước ghi trạng thái refund, `LogError` kèm bookingId/paymentId, vẫn trả DTO 200 (`refundStatus` còn `Pending`) | fixed |
| I11 | nit | Thiếu `showtimeId` trong body giữ ghế → 0 → 404 thay vì 400 (`[Required]` trên `int` vô tác dụng) | note | `src/Application/Bookings/BookingDtos.cs` `HoldSeatsRequest` | `int? ShowtimeId` với `[Required]` (attribute trên tham số constructor, xem § Lessons learned), service dùng `.Value`; test thiếu `showtimeId` → 400 `errors.showtimeId` | fixed |
| I12 | nit | Charge bị từ chối không ghi lại `FailureReason`; log lỗi charge không có thời gian đã chờ (BE-32) | note | `BookingPaymentService` | log Information khi declined kèm bookingId và `FailureReason`; log Warning lỗi charge kèm số ms đã chờ | fixed |
| — | left | Pay không kiểm suất đã bắt đầu; `IsCommittedAsync` lỗi DB → coi như chưa commit và refund (đánh đổi có chủ ý); TC-35 và sweeper trong host thật chưa chạy; test cancel dựng `Paid` trực tiếp thay vì qua `/pay` | notes | — | để lại: ngoài spec hoặc cần SQL Server/chạy tay; ghi trong báo cáo | left |
