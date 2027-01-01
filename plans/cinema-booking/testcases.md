# Testcases: Cinema Booking

_Viết TRƯỚC khi code. Từng case phải được đồng ý trước khi bắt đầu._

Giờ trong test luôn là `FakeTimeProvider` của `CinemaApiFactory` (bắt đầu 2030-01-01T00:00Z). "Ghế đang giữ" = `Held` và
`HeldUntil ≥ now`. Mọi lỗi kiểm cả HTTP status lẫn `code` trong ProblemDetails.

## Cases

### Domain & persistence — unit / integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-1 | Trạng thái hiệu lực của booking | Booking `Pending`, `ExpiresAt` = now−1s; booking khác `Pending` hết hạn now+1s; booking `Paid` hết hạn now−1h | `EffectiveStatus(now)` | `Expired`; `Pending`; `Paid` | commands |
| TC-2 | Trạng thái hiệu lực của ghế & giá | Ghế `Held` với `HeldUntil` = now−1s / now+1s; base 90 000 | `ShowtimeSeat.EffectiveStatus`, `PricingRules.PriceFor` | `Available` / `Held`; Standard 90 000, Vip 110 000 | commands |
| TC-3 | Migration khớp model | Sau khi build | `dotnet-ef migrations has-pending-model-changes` | Không có thay đổi chờ (exit 0) | commands |
| TC-4 | Seeder idempotent | DB rỗng, `Seed:Enabled=true` | Gọi `DatabaseInitializer.InitializeAsync` hai lần | 4 phim, 2 phòng (80 + 72 ghế, có ghế Vip), suất chiếu 3 ngày tới; lần hai không tạo bản ghi trùng | commands |
| TC-5 | Cấu hình DB thiếu/sai | `Database:Provider=SqlServer`, không có `ConnectionStrings:Default`; hoặc Provider = `Oracle` | Khởi động host | Khởi động thất bại, thông báo nêu đúng key `ConnectionStrings:Default` / `Database:Provider` | commands |

### Api host & API đọc — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-6 | Danh sách phim, phân trang | Seed 4 phim | GET `/api/movies?page=1&pageSize=2` | 200, 2 phim theo `title`, `totalCount`=4, `page`=1, `pageSize`=2 | commands |
| TC-7 | Tham số phân trang sai | — | GET `/api/movies?pageSize=51`; `?page=0` | 400 `VALIDATION_FAILED`, có `traceId` | commands |
| TC-8 | Suất chiếu của phim | Phim có suất đã chiếu (now−1h), suất +2 ngày, suất +15 ngày | GET `/api/movies/{id}/showtimes` | 200, chỉ suất +2 ngày (và các suất seed trong 14 ngày), sắp theo `startsAt` | commands |
| TC-9 | Phim/suất không tồn tại | — | GET `/api/movies/999999/showtimes`; GET `/api/showtimes/999999/seats` | 404 `NOT_FOUND` dạng ProblemDetails | commands |
| TC-10 | Sơ đồ ghế | Suất có 1 ghế `Booked`, 1 ghế `Held` còn hạn, 1 ghế `Held` hết hạn | GET `/api/showtimes/{id}/seats` | 200, đủ ghế của phòng theo row/number; trạng thái `Booked`, `Held`, `Available`; JSON không có `bookingId` | commands |
| TC-11 | Lỗi không lường trước | Endpoint test-only ném `InvalidOperationException("secret detail")` | Gọi endpoint | 500 `INTERNAL_ERROR`, `retryable`=true, body không chứa `secret detail` hay stack trace | commands |
| TC-12 | Cấu hình Booking sai | `Booking:HoldMinutes=0` | Khởi động host | Khởi động thất bại, thông báo nêu `Booking:HoldMinutes` | commands |

### Auth — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-13 | Đăng ký hợp lệ | — | POST register `{ "  An@Mail.COM ", "Passw0rd!", "An" }` | 201 `UserDto` email `an@mail.com`, role `Customer`; DB lưu hash khác mật khẩu | commands |
| TC-14 | Email trùng (khác hoa thường) | `an@mail.com` đã có | POST register `AN@mail.com` | 409 `EMAIL_TAKEN` | commands |
| TC-15 | Dữ liệu đăng ký sai | — | email `abc`; password 7 ký tự; fullName rỗng | 400 `VALIDATION_FAILED`, `errors` có đúng field | commands |
| TC-16 | Đăng nhập đúng | User tồn tại | POST login | 200 có `accessToken`, `expiresAt`=now+60m; `Set-Cookie: cb_access` có HttpOnly, Secure, SameSite=Strict, Path=/api; GET `/api/auth/me` bằng cookie → 200; bằng Bearer → 200 | commands |
| TC-17 | Đăng nhập sai | — | Sai mật khẩu; email không tồn tại | Cả hai 401 `INVALID_CREDENTIALS`, body giống nhau | commands |
| TC-18 | Rate limit | `RateLimiting:AuthPermitPerMinute=3` | 4 lần POST login trong 1 phút | Lần 4: 429 `TOO_MANY_REQUESTS`, có header `Retry-After` | commands |
| TC-19 | Token hỏng/hết hạn/thiếu | — | Token sửa 1 ký tự; token sau khi clock +61m; không token | 401 `UNAUTHORIZED` ProblemDetails | commands |
| TC-20 | Đăng xuất | Đã đăng nhập bằng cookie | POST logout | 204, `Set-Cookie` xóa `cb_access` (hết hạn trong quá khứ) | commands |
| TC-21 | Cấu hình JWT sai | `Jwt:SigningKey` thiếu hoặc < 32 byte | Khởi động host | Khởi động thất bại, thông báo nêu `Jwt:SigningKey` | commands |
| TC-22 | Seed admin | `Seed:AdminEmail` + `Seed:AdminPassword` có / thiếu password | Khởi động | Có: user role `Admin` đăng nhập được, khởi động lại không tạo trùng. Thiếu: không có admin, log Warning | commands |

### Admin — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-23 | Tạo suất chiếu | Admin; phòng 1 (80 ghế, 20 Vip) trống | POST `/api/admin/showtimes` startsAt now+1d, base 90 000 | 201, `endsAt` = start + duration + 15m; 80 `ShowtimeSeats` `Available`, Vip giá 110 000 | commands |
| TC-24 | Không phải admin | Customer; anonymous | POST `/api/admin/showtimes`, GET `/api/admin/auditoriums` | 403 `FORBIDDEN`; 401 `UNAUTHORIZED` | commands |
| TC-25 | Trùng lịch phòng | Suất A trong phòng 1 | Suất B bắt đầu trước `A.endsAt` 1 phút; suất C bắt đầu đúng `A.endsAt` | B: 409 `SHOWTIME_OVERLAP`; C: 201 | commands |
| TC-26 | Dữ liệu tạo suất sai | Admin | startsAt ≤ now; basePrice 5 000 hoặc 2 000 000; movieId/auditoriumId không có | 400 `VALIDATION_FAILED`; 400; 404 `NOT_FOUND` | commands |
| TC-27 | Danh sách phòng | Admin | GET `/api/admin/auditoriums` | 200, 2 phòng với `seatCount` 80 và 72 | commands |

### Giữ ghế — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-28 | Giữ 2 ghế trống | Customer, suất now+1d | POST `/api/bookings` 2 ghế (1 Standard, 1 Vip) | 201 + `Location`; `Pending`, `expiresAt`=now+10m, `totalVnd`=200 000; 2 ghế `Held` với `BookingId`, 2 dòng `BookingSeats` | commands |
| TC-29 | Số ghế sai | — | 0 ghế; 9 ghế; ghế trùng `[5,5]`; ghế không thuộc phòng của suất | 400 `VALIDATION_FAILED` mỗi trường hợp, không ghế nào đổi | commands |
| TC-30 | Ghế đã có người giữ | User A giữ ghế 1 | User B giữ ghế 1 và 2 | 409 `SEAT_UNAVAILABLE`, `unavailableSeatIds`=[1], `retryable`=true; ghế 2 vẫn `Available` (rollback), không có booking mới của B | commands |
| TC-31 | Chiếm ghế hết hạn giữ | A giữ ghế 1, clock +11m | B giữ ghế 1 | 201; ghế 1 thuộc booking B; GET booking A → `Expired` | commands |
| TC-32 | Suất không hợp lệ | — | Suất đã bắt đầu; showtimeId không có; không đăng nhập | 409 `SHOWTIME_CLOSED`; 404 `NOT_FOUND`; 401 | commands |
| TC-33 | Xem booking | Booking của A | A GET `/api/bookings/{id}`; B GET cùng id | A: 200 đủ ghế và trạng thái hiệu lực; B: 404 `NOT_FOUND` | commands |
| TC-34 | Booking của tôi | A có 3 booking | GET `/api/bookings/mine?pageSize=2` | 200, 2 booking mới nhất trước, `totalCount`=3, không có booking của B | commands |
| TC-35 | Tranh chấp thật trên SQL Server | Chỉ khi có biến `CINEMABOOKING_TEST_SQLSERVER` (không có → test Skip) | 20 request song song giữ cùng ghế | Đúng 1 × 201, 19 × 409 `SEAT_UNAVAILABLE`, không 500 | commands |

### Thanh toán — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-36 | Thanh toán thành công | Booking `Pending` còn hạn | POST `/pay` `{}` | 200 `Paid`, `paidAt`=now; ghế `Booked`; 1 payment `Succeeded` số tiền = `totalVnd` | commands |
| TC-37 | Thẻ bị từ chối | Booking `Pending` | POST `/pay` `{ "simulateOutcome": "Declined" }` | 402 `PAYMENT_DECLINED`; booking vẫn `Pending`, ghế vẫn `Held`; 1 payment `Declined`; thanh toán lại Success → 200 | commands |
| TC-38 | Hết hạn trước khi trả | Clock +11m | POST `/pay` | 409 `BOOKING_EXPIRED`; cổng thanh toán KHÔNG được gọi | commands |
| TC-39 | Hết hạn trong lúc trả | Clock ở `ExpiresAt` − 3 s; cổng giả tăng clock 4 s và cho user khác giữ lại ghế trong `ChargeAsync` | POST `/pay` | 409 `BOOKING_EXPIRED`; `RefundAsync` được gọi đúng 1 lần; payment `Refunded`; booking không `Paid`; ghế thuộc user kia | commands |
| TC-40 | Trả hai lần | Booking đã `Paid` | POST `/pay` lần 2 | 200 `Paid`; vẫn chỉ 1 payment `Succeeded`, cổng không bị gọi lần 2 | commands |
| TC-41 | Trạng thái không cho trả | Booking `Cancelled`; booking của user khác | POST `/pay` | 409 `BOOKING_NOT_PENDING`; 404 `NOT_FOUND` | commands |
| TC-42 | Cổng thanh toán lỗi/timeout | Cổng giả ném `TimeoutException` / quá `PaymentTimeoutSeconds` | POST `/pay` | 502 `PAYMENT_PROVIDER_ERROR`, `retryable`=true; booking vẫn `Pending`; không payment `Succeeded` | commands |

### Hủy vé & hết hạn — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-43 | Hủy booking đang giữ | `Pending` còn hạn | POST `/cancel` | 200 `Cancelled`, `cancelledAt`; ghế về `Available`, `BookingId`/`HeldUntil` null | commands |
| TC-44 | Hủy vé đã thanh toán trước hạn | `Paid`, suất còn 2 giờ | POST `/cancel` | 200 `Cancelled`, `refundStatus`=`Refunded`; ghế `Available`; payment `Refunded`; refund gọi 1 lần | commands |
| TC-45 | Quá hạn hủy | `Paid`, suất còn 29 phút | POST `/cancel` | 409 `CANCEL_WINDOW_CLOSED`, không đổi gì | commands |
| TC-46 | Hủy hai lần | Đã `Cancelled` (từng `Paid`) | POST `/cancel` lần 2 | 200 `Cancelled`; refund vẫn chỉ gọi 1 lần | commands |
| TC-47 | Refund thất bại | Cổng giả trả `Succeeded=false` khi refund | Hủy vé `Paid` | 200 `Cancelled`, `refundStatus`=`Pending`; payment `RefundPending`; log Warning có bookingId | commands |
| TC-48 | Hủy booking đã hết hạn | `Pending`, clock +11m | POST `/cancel` | 409 `BOOKING_EXPIRED` | commands |
| TC-49 | Sweeper dọn hết hạn | Booking X hết hạn (ghế 1,2), booking Y hết hạn nhưng ghế 3 đã bị Z giữ lại | `BookingExpiryService.ExpireOverdueAsync` hai lần | X, Y → `Expired`; ghế 1,2 `Available`; ghế 3 vẫn thuộc Z; lần hai không đổi gì (trả 0) | commands |
| TC-50 | Sweeper gặp lỗi | Service ném exception lần đầu | Chạy `BookingExpirySweeper` 2 vòng | Vòng 1 log Error, vòng 2 vẫn gọi service | commands |

### Web — unit (vitest) / UI
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-51 | API client đổi lỗi | — | `apiFetch` nhận 409 ProblemDetails; `fetch` reject (mất mạng); 401 | `ApiError{code:"SEAT_UNAVAILABLE",status:409,retryable:true}`; `ApiError{code:"NETWORK_ERROR",retryable:true}`; 401 gọi `onUnauthorized` | commands |
| TC-52 | Chọn ghế | 8 ghế đã chọn | Chọn ghế thứ 9; chọn ghế `Held`/`Booked`; bỏ chọn | Ghế 9 không vào, hiện `Tối đa 8 ghế mỗi lần đặt`; ghế Held/Booked không chọn được; bỏ chọn giảm tổng tiền | commands |
| TC-53 | Đồng hồ đếm ngược | `expiresAt` = now+65s | Tính phần còn lại tại now, now+65s | `01:05`; `00:00` và `expired`=true | commands |
| TC-54 | Danh sách phim & lỗi mạng | API chạy / API tắt | Mở `/` | Có thẻ phim; khi API tắt: `Không tải được dữ liệu` + nút **Thử lại** | UI |
| TC-55 | Giữ ghế → trang booking | Đã đăng nhập | Chọn 2 ghế, bấm **Giữ ghế** | Chuyển tới `/bookings/{id}`, thấy đếm ngược ~10:00, tổng tiền dạng `200.000 ₫` | UI |
| TC-56 | Ghế vừa bị giữ | Ghế bị người khác giữ sau khi trang tải | Bấm **Giữ ghế** | Thông báo `Một số ghế vừa có người giữ, vui lòng chọn lại`, sơ đồ tải lại, ghế đó không còn chọn | UI |
| TC-57 | Thanh toán | Booking `Pending` | Bấm **Thanh toán** (nút khóa khi đang gửi); lần khác chọn **Mô phỏng thẻ bị từ chối** | `Thanh toán thành công`, trạng thái `Đã thanh toán`; khi từ chối: `Thanh toán bị từ chối, bạn có thể thử lại` và vẫn trả được | UI |
| TC-58 | Hết giờ trên trang booking | Đếm ngược về 0 | Chờ | `Đã hết thời gian giữ ghế`, nút **Thanh toán** bị khóa | UI |
| TC-59 | Đăng nhập/đăng ký | — | Đăng ký email đã có; đăng nhập sai; đăng nhập đúng từ `/login?returnTo=/me/bookings`; `returnTo=//evil.com` | `Email đã được sử dụng` dưới ô Email; `Email hoặc mật khẩu không đúng`; tới `/me/bookings`; tới `/` | UI |
| TC-60 | Giữ đăng nhập & đăng xuất | Đã đăng nhập | Tải lại trang; bấm **Đăng xuất**; mở `/me/bookings` | Vẫn thấy tên; sau đăng xuất bị chuyển tới `/login` | UI |
| TC-61 | Vé của tôi & hủy | Có booking Paid, Pending | Mở **Vé của tôi**, bấm **Hủy vé** trên vé Paid, xác nhận | Danh sách có trạng thái tiếng Việt; sau hủy thấy `Đã hủy` và `Đã hoàn tiền` | UI |
| TC-62 | Trang admin | Customer / Admin | Customer mở `/admin/showtimes/new`; Admin tạo suất hợp lệ; Admin tạo suất trùng | Customer: `Bạn không có quyền truy cập`; Admin: `Đã tạo suất chiếu`; trùng: `Phòng đã có suất chiếu trong khung giờ này` | UI |

## Failure sweep
| what | fails / times out | null, empty, malformed | twice, or out of order | user leaves / app backgrounds | limits & volume | retry / recovery |
| --- | --- | --- | --- | --- | --- | --- |
| Kết nối DB / cấu hình lúc khởi động | TC-5 | TC-5, TC-12, TC-21 | TC-4 (seed lặp) | n/a — server | n/a | TC-5 (dừng sớm, nêu key) |
| Lỗi không lường trước trong request | TC-11 | TC-11 | n/a | n/a | n/a | TC-11 (`retryable`) |
| GET phim / suất / ghế | TC-9 | TC-7, TC-9 | n/a — chỉ đọc | n/a | TC-6, TC-7, TC-8 (14 ngày) | TC-54 |
| POST register | TC-15 | TC-15 | TC-14 | n/a | TC-18 | TC-14 |
| POST login / token | TC-17, TC-19 | TC-15, TC-19 | TC-18 | TC-20 | TC-18 | TC-19 (đăng nhập lại) |
| POST admin/showtimes | TC-26 | TC-26 | TC-25 (chồng lịch) | n/a | TC-26 (giá trần/sàn) | TC-25 |
| POST bookings (giữ ghế) | TC-32 | TC-29 | TC-30, TC-31, TC-35 | TC-31 (bỏ đi, ghế hết hạn) | TC-29 (tối đa 8) | TC-30 (`retryable`), TC-56 |
| POST pay | TC-37, TC-42 | TC-41 | TC-39, TC-40 | TC-38 | n/a — một booking | TC-37 (trả lại), TC-42 |
| Cổng thanh toán (charge/refund) | TC-42, TC-47 | TC-42 | TC-40, TC-46 | n/a | n/a | TC-39 (refund khi commit thất bại), TC-47 |
| POST cancel | TC-45, TC-48 | TC-41 | TC-46 | n/a | n/a | TC-47 |
| Sweeper hết hạn | TC-50 | n/a — không có input | TC-49 (chạy lặp, nhiều instance) | n/a | TC-49 | TC-50 |
| Web: API client | TC-51 | TC-51 | n/a | TC-60 (401 → login) | n/a | TC-54 |
| Web: sơ đồ ghế & giữ ghế | TC-56 | TC-52 | TC-57 (khóa nút khi gửi) | TC-58 | TC-52 | TC-56 |
| Web: trang booking / thanh toán | TC-57 | TC-53 | TC-57 | TC-58 | n/a | TC-57 |
| Web: đăng nhập, admin | TC-59, TC-62 | TC-59 | TC-59 | TC-60 | n/a | TC-59 |

## Definition of done
- [ ] Mọi case `commands` là test tự động, fail khi hành vi hỏng.
- [ ] Mọi case `UI` đã được chạy: bởi ui-verifier trên task được bật, hoặc bằng tay (PLAN.md § Manual verification queue).
