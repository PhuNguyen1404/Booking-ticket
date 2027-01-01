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

## Group 4 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I13 | should-fix | `useAuth().status` gộp "không biết" (lỗi mạng/5xx của `/api/auth/me`) vào `'anonymous'`, và `['me']` không bao giờ được lấy lại → header hiện Đăng nhập, **Giữ ghế** chuyển sang login dù cookie còn hạn | F1 | `web/src/auth/AuthContext.tsx`, `web/src/components/Layout.tsx`, `web/src/pages/SeatMapPage.tsx` | chỉ `'anonymous'` khi `/me` trả 401/null thành công; lỗi khác → `status` `'loading'`-như hoặc thêm cờ `meError` (không đổi tên giá trị hiện có); Layout không hiện nút đăng nhập như chắc chắn khi đang lỗi; SeatMapPage vẫn gửi POST khi trạng thái không rõ (401 đã có nhánh riêng); `['me']` được refetch khi một request khác thành công hoặc khi bấm **Thử lại** của ErrorState | fixed |
| I14 | should-fix | Kiểu id trong query key chưa được chốt: trang lấy id từ `useParams()` (string), nơi invalidate dùng number từ DTO → TanStack so `typeof`, không khớp | F2 | `BookingPage.tsx` (`['seats', …]`), `AdminShowtimePage.tsx` (`['movie-showtimes', …]`), `SeatMapPage.tsx`, `MovieShowtimesPage.tsx` | chốt: id số trong query key luôn là `number` (`Number(param)` ở trang đọc; trang không parse được → NotFound); `['booking', id]` là string (Guid). Ghi quy ước vào SYSTEM-CONTEXT § Query keys; thêm test nhỏ nếu được | fixed |
| I15 | nit | `/bookings/:bookingId` nhận id không phải Guid (vd `/bookings/mine`) → gọi `GET /api/bookings/mine`, nhận `Paged`, `booking.seats.map` ném lỗi, không có error boundary | note | `web/src/pages/BookingPage.tsx` | kiểm định dạng Guid trước khi query; sai → hiện `Không tìm thấy dữ liệu` | fixed |
| I16 | nit | Ghế đã chọn bị lọc khỏi tổng khi refetch thấy Held nhưng vẫn ở state `selected` → tự hiện lại là "đang chọn" khi trống lại | note | `web/src/pages/SeatMapPage.tsx` | khi dữ liệu ghế mới về, bỏ hẳn các ghế không còn `Available` khỏi state | fixed |
| I17 | nit | Refetch nền của trang admin thất bại → cả form bị thay bằng ErrorState dù đã có dữ liệu | note | `web/src/pages/AdminShowtimePage.tsx` | chỉ hiện ErrorState khi chưa có dữ liệu; có dữ liệu thì giữ form và hiện lỗi nhỏ kèm **Thử lại** | fixed |
| I18 | nit | ErrorState có **Thử lại** cả khi lỗi là 404 (id không tồn tại) | note | `SeatMapPage.tsx`, `MovieShowtimesPage.tsx` | 404 `NOT_FOUND` → `Không tìm thấy dữ liệu` + link về **Phim**, không có nút thử lại | fixed |
| I19 | nit | Helper lặp: `parsePage` hai bản với regex khác nhau; `MovieShowtimesPage` tự tạo `Intl.DateTimeFormat` ngoài `lib/format.ts` | note | `MoviesPage.tsx`, `MyBookingsPage.tsx`, `MovieShowtimesPage.tsx`, `web/src/lib/` | một `parsePage` trong `web/src/lib/paging.ts`; định dạng ngày/giờ dùng hàm trong `lib/format.ts` (thêm `formatDate`/`formatTime` nếu cần) | fixed |
| I20 | nit | `SeatGrid.module.css` viết cứng màu thay vì token | note | `web/src/components/SeatGrid.module.css`, `web/src/index.css` | thêm token (vd `--color-vip`, `--color-seat-border`) vào `index.css`, dùng trong SeatGrid | fixed |
| I21 | nit | `apiFetch` không có timeout → API treo làm nút và spinner khóa mãi (C-3) | note | `web/src/api/client.ts`, `client.test.ts`, `web/src/lib/errorMessages.ts` | timeout 15 s (gộp với `signal` của người gọi); hết giờ → `ApiError{code:'TIMEOUT', status:0, retryable:true}`; câu `Máy chủ phản hồi quá lâu, vui lòng thử lại`; test | fixed |
| — | left | Thông báo field của server bằng tiếng Anh; đăng ký thành công nhưng tự đăng nhập lỗi; khóa nút Thanh toán theo đồng hồ máy khách; giới hạn 8 ghế/30 phút viết cứng ở web | notes | — | để lại: đúng spec hoặc cần đổi hợp đồng API; ghi trong báo cáo | left |

## UI check · 2027-01-02 (chạy tay trong trình duyệt tích hợp)

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| U1 | should-fix | Sơ đồ ghế tự tải lại (15 s) bỏ ghế đang chọn mà người khác vừa giữ nhưng không báo → chọn A1+G1, bấm Giữ ghế, nhận booking chỉ có G1 | UI check task-012 bước 5 | `web/src/pages/SeatMapPage.tsx` | khi lần tải lại bỏ ghế đang chọn, hiện `Một số ghế vừa có người giữ, vui lòng chọn lại` (`messageForCode('SEAT_UNAVAILABLE')`), ẩn khi chọn lại; test trong `SeatMapPage.test.tsx` | fixed |
| U2 | should-fix | `isPending` chỉ đổi sau lần render kế → bấm đúp **Thanh toán** gửi 2 request (DB: 1 Succeeded + 1 Refunded); **Giữ ghế** và **Hủy vé** cùng rủi ro | UI check task-013 bước 2 | `web/src/pages/BookingPage.tsx`, `web/src/pages/SeatMapPage.tsx` | cờ `useRef` chặn lần gửi thứ hai tới khi request trước xong; test bấm đúp cho giữ ghế và thanh toán | fixed |
