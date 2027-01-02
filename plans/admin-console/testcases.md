# Testcases: Admin console

_Viết TRƯỚC khi code. Mỗi case phải được đồng ý trước khi bắt đầu._

## Cases

### API: ẩn phim và suất (task-201), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-1 | Phim ẩn biến khỏi trang công khai | phim A `IsActive = false` | `GET /api/movies`, `GET /api/movies/{A}`, `GET /api/movies/{A}/showtimes` | A không có trong danh sách; hai lệnh sau trả 404 `NOT_FOUND` | commands |
| TC-2 | Suất ẩn biến khỏi trang công khai | suất S của phim hiện, `S.IsActive = false` | `GET /api/movies/{m}/showtimes`, `GET /api/showtimes/{S}/seats` | S không có trong danh sách; sơ đồ ghế trả 404 | commands |
| TC-3 | Không giữ ghế được ở suất không công khai | S ẩn; hoặc S hiện nhưng phim ẩn | `POST /api/bookings` | 409 `SHOWTIME_CLOSED`, không ghế nào đổi trạng thái | commands |
| TC-4 | Booking đã có vẫn thanh toán được | booking Pending, sau đó suất bị ẩn | `POST /api/bookings/{id}/pay` | 200, booking `Paid` | commands |
| TC-5 | Dữ liệu cũ vẫn hiện sau migration | DB vừa migrate và seed | `GET /api/movies` | đủ `TopMovies.All.Count` phim; `has-pending-model-changes` không báo gì | commands |
| TC-6 | Nhận diện vi phạm khóa ngoại | SQLite thật | xóa một suất đang có booking bằng `ExecuteDeleteAsync` | ném lỗi; `IsForeignKeyViolation` trả true; `IsUniqueViolation` trả false | commands |

### API: admin phim (task-202), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-7 | Phân quyền | | gọi `GET /api/admin/movies`, `POST`, `DELETE /{id}` khi ẩn danh, rồi khi là khách | 401 rồi 403 | commands |
| TC-8 | Tạo phim đầy đủ | admin | `POST` có mô tả và 2 diễn viên | 201; `GET /{id}` trả đúng dữ liệu, cast theo thứ tự gửi; phim có trong `GET /api/movies` | commands |
| TC-9 | Dữ liệu phim không hợp lệ | admin | title rỗng hoặc chỉ khoảng trắng; duration 0 và 601; rating 10.5 và 7.25; 31 diễn viên; năm 1800 | 400 `VALIDATION_FAILED`, lỗi đúng field (`title`, `durationMinutes`, `imdbRating`, `cast`, `releaseYear`) | commands |
| TC-10 | Sửa phim, thay cast | phim có 3 diễn viên | `PUT` đổi title và gửi 1 diễn viên | 200; chi tiết công khai có title mới và đúng 1 diễn viên | commands |
| TC-11 | Đổi thời lượng khi đã có suất | phim có 1 suất | `PUT` đổi `durationMinutes` | 409 `RESOURCE_IN_USE`; không field nào thay đổi | commands |
| TC-12 | Id không tồn tại | | `GET`, `PUT`, `PUT /visibility`, `DELETE` với id 999999 | 404 `NOT_FOUND` | commands |
| TC-13 | Xóa phim chưa có booking | phim có 2 suất chưa ai đặt | `DELETE` | 204; phim, cast, suất và `ShowtimeSeat` của nó không còn trong DB | commands |
| TC-14 | Xóa phim đã có booking | một suất có booking `Expired` | `DELETE` | 409 `RESOURCE_IN_USE`; phim và suất còn nguyên | commands |
| TC-15 | Ẩn và hiện phim | | `PUT /visibility` `{isActive:false}`, rồi `{isActive:true}`; gửi `{}` | ẩn: mất khỏi `/api/movies`; hiện: có lại; `{}` trả 400 field `isActive` | commands |
| TC-16 | Danh sách admin | có phim ẩn | `GET ?page=1&pageSize=50`; `pageSize=51` | có cả phim ẩn với `isActive=false`, đúng `showtimeCount`, `bookingCount`; `pageSize=51` trả 400 | commands |

### API: admin suất chiếu (task-203), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-17 | Danh sách suất | 3 suất của 2 phim, 1 suất ẩn, 1 suất có booking Paid 2 ghế | `GET /api/admin/showtimes?movieId=…` | chỉ suất của phim đó, sắp `StartsAt` giảm dần, có suất ẩn; `bookingCount`, `soldSeatCount = 2` | commands |
| TC-18 | Sửa suất chưa có booking | | `PUT` đổi giờ, phòng, giá 100000 | 200; `EndsAt` tính lại; ghế là của phòng mới, ghế Vip giá 120000 | commands |
| TC-19 | Sửa suất đã có booking | có booking Cancelled | `PUT` | 409 `RESOURCE_IN_USE`, suất không đổi | commands |
| TC-20 | Trùng giờ khi sửa | suất X và Y cùng phòng | dời X 10 phút (vẫn chồng giờ cũ của chính nó); dời X vào giờ của Y | lần 1: 200; lần 2: 409 `SHOWTIME_OVERLAP` | commands |
| TC-21 | Sửa với giờ quá khứ hoặc id sai | | `startsAt` quá khứ; id 999999 | 400 field `startsAt`; 404 | commands |
| TC-22 | Xóa suất | A chưa có booking; B có booking | `DELETE` A, `DELETE` B | A: 204, ghế của A không còn; B: 409 `RESOURCE_IN_USE` | commands |
| TC-23 | Ẩn suất | | `PUT /visibility {isActive:false}` | 204; suất mất khỏi `/api/movies/{m}/showtimes` nhưng vẫn có trong danh sách admin với `isActive=false` | commands |
| TC-24 | Phân quyền suất | khách | `GET`, `PUT`, `DELETE` showtimes | 403 | commands |

### Web: admin phim và suất (task-204, task-205), unit
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-25 | Trang danh sách phim | API trả 2 phim, 1 ẩn | mở `/admin/movies` | 2 dòng; phim ẩn có nhãn chữ `Đang ẩn`; nút `Ẩn`/`Hiện` gọi `PUT /visibility` | commands |
| TC-26 | Xóa phim | | bấm `Xóa`, xác nhận; lần khác API trả 409 | gọi `DELETE` rồi tải lại danh sách; 409 hiện thông điệp `RESOURCE_IN_USE`; hủy confirm thì không gọi API | commands |
| TC-27 | Form phim | | để trống tiêu đề rồi lưu; server trả lỗi field `imdbRating`; lưu thành công | `Bắt buộc` dưới tiêu đề, không gọi API; lỗi server hiện dưới ô IMDb; thành công chuyển về `/admin/movies` | commands |
| TC-28 | Sửa phim nạp dữ liệu cũ | | mở `/admin/movies/5/edit` | các ô điền sẵn, cast đủ dòng; thêm hoặc bớt dòng diễn viên; lưu gọi `PUT /api/admin/movies/5` | commands |
| TC-29 | Danh sách suất | API trả 2 suất, 1 có `bookingCount > 0` | mở `/admin/showtimes`, chọn phim ở bộ lọc | suất có booking: nút `Sửa`, `Xóa` bị vô hiệu kèm chữ `Đã có vé`; lọc theo phim đổi query | commands |
| TC-30 | Sửa suất | | mở `/admin/showtimes/7/edit` | form điền sẵn phim, phòng, giờ (giờ địa phương), giá; lưu gọi `PUT /api/admin/showtimes/7`; 409 hiện thông điệp | commands |
| TC-31 | Chỉ admin thấy khu quản trị | | đăng nhập khách rồi admin | khách không thấy link `Quản trị`, mở `/admin/movies` thấy `Bạn không có quyền truy cập`; admin thấy link và `AdminNav` | UI |
| TC-32 | Luồng admin đầu cuối | admin | tạo phim mới, tạo suất cho phim đó, rồi ẩn phim | phim mới hiện ở trang chủ; sau khi ẩn thì biến mất | UI |

### API: combo (task-206), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-33 | Danh sách combo công khai | seed 3 combo, thêm 1 combo ẩn | `GET /api/combos` ẩn danh | 200, đúng 3 combo đang bán, sắp theo giá tăng dần | commands |
| TC-34 | Tạo và sửa combo | admin | `POST` hợp lệ; `PUT` đổi giá | 201, rồi 200 với giá mới | commands |
| TC-35 | Combo không hợp lệ | admin | tên trùng; giá 500; `imageUrl` `http://x`, `javascript:alert(1)`, `abc` | 400 field `name`, `priceVnd`, `imageUrl` | commands |
| TC-36 | Xóa và ẩn combo | combo A chưa bán, B đã bán | `DELETE` A, `DELETE` B, ẩn B | A: 204; B: 409 `RESOURCE_IN_USE`; B ẩn mất khỏi `/api/combos` | commands |
| TC-37 | Phân quyền combo | khách | `GET /api/admin/combos` | 403 | commands |

### API: thanh toán kèm combo (task-207), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-38 | Thanh toán có combo | booking Pending 2 ghế thường (2 × 90000) | pay với `[{A,2},{B,1}]`, A 79000, B 109000 | 200; gateway thu 447000; `totalVnd = 447000`; `combos` có 2 dòng; `Payment.AmountVnd = 447000` | commands |
| TC-39 | Combo ngừng bán hoặc không tồn tại | A bị ẩn | pay với A; pay với id 999999 | 409 `COMBO_UNAVAILABLE`; gateway không được gọi; booking vẫn Pending | commands |
| TC-40 | Dòng combo sai | | comboId trùng; quantity 0 và 11; 11 dòng | 400 `VALIDATION_FAILED` | commands |
| TC-41 | Bị từ chối rồi thử lại | | pay có combo với `simulateOutcome=Declined`, rồi pay lại | lần 1: 402, payment Declined ghi số tiền có combo, chưa lưu `BookingCombo`; lần 2: 200, combo được lưu một lần | commands |
| TC-42 | Hủy vé có combo hoàn đủ | booking Paid có combo | `POST /cancel` | gateway hoàn đúng số tiền đã thu (gồm combo) | commands |
| TC-43 | Giá chốt | booking Paid có combo A | admin đổi giá A | `GET /api/bookings/{id}` vẫn trả `unitPriceVnd` cũ và `totalVnd` cũ | commands |
| TC-44 | Gọi pay lặp | booking đã Paid có combo | pay lại với combo khác | 200, combo và tổng không đổi, không thu thêm | commands |
| TC-45 | Không có combo như cũ | | pay không có `combos` | hành vi cũ; `combos` là mảng rỗng | commands |

### Web: combo (task-208, task-209), unit
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-46 | Trang quản lý combo | | mở `/admin/combos`; thêm combo; sửa; ẩn; xóa nhận 409 | danh sách hiện giá bằng `formatVnd`; form gửi đúng body; 409 hiện thông điệp; lỗi field `name` hiện dưới ô Tên | commands |
| TC-47 | Chọn combo ở trang booking | booking Pending, API combo trả 2 combo | tăng A lên 2, B lên 1 | `Tạm tính combo` và `Tổng thanh toán` = tiền ghế + combo; bấm thanh toán gửi `combos` đúng số lượng, bỏ dòng số lượng 0 | commands |
| TC-48 | Combo lỗi khi thanh toán | | API pay trả 409 `COMBO_UNAVAILABLE` | hiện thông điệp, tải lại danh sách combo, xóa lựa chọn | commands |
| TC-49 | Không tải được combo | API combo lỗi | mở trang booking | vẫn thanh toán được, có dòng `Không tải được combo` và nút `Thử lại` | commands |
| TC-50 | Booking đã thanh toán có combo | booking Paid có 1 combo | mở trang booking | hiện tên, số lượng, giá combo đã mua; không còn bộ chọn | commands |
| TC-51 | Khách mua combo | khách, suất đang mở | giữ ghế, chọn combo, thanh toán | trang booking và `Vé của tôi` hiện tổng đã gồm combo | UI |

### API: dashboard (task-210), integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-52 | Thống kê theo phim | phim A: 2 booking Paid (3 ghế, 1 combo); phim B: 1 Paid (1 ghế); thêm Pending, Cancelled, Expired, và 1 Paid ngoài khoảng | `GET /movie-sales?from&to` | A trước B; A `tickets=3`, `bookings=2`, doanh thu vé và combo đúng; các booking khác không tính; `totals` đúng | commands |
| TC-53 | Thứ tự khi hòa | A và B cùng số vé, B doanh thu cao hơn | `GET` | B trước A; hòa cả hai thì `movieId` nhỏ trước | commands |
| TC-54 | Tham số ngày | | không tham số; `from >= to`; khoảng 367 ngày | mặc định 30 ngày tính từ `FakeTimeProvider`; 400 field `from`; 400 field `to` | commands |
| TC-55 | Phim ẩn vẫn có trong báo cáo | phim A ẩn, có vé Paid | `GET` | A có với `isActive=false` | commands |
| TC-56 | Phân quyền dashboard | khách | `GET` | 403 | commands |

### Web: dashboard (task-211), unit
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-57 | Hiển thị dashboard | API trả 2 phim | mở `/admin` | 4 ô tổng (vé, booking, doanh thu vé, doanh thu combo); bảng xếp hạng; thanh của phim đầu rộng 100%, phim sau theo tỷ lệ số vé | commands |
| TC-58 | Đổi khoảng ngày | | đổi `Từ ngày` và `Đến ngày` rồi bấm `Xem` | gọi API với `from` là 00:00 ngày đầu và `to` là 00:00 ngày sau ngày cuối, giờ địa phương, ISO | commands |
| TC-59 | Rỗng và lỗi | | API trả `movies: []`; API lỗi | `Chưa có vé nào được bán trong khoảng này`; lỗi có nút `Thử lại` | commands |
| TC-60 | Dashboard thật | admin, đã có vé bán ở TC-51 | mở `/admin` | phim vừa bán đứng trong bảng với số vé đúng | UI |

### Integration
| # | Flow | Scenario | Expected end-to-end result | Verified by |
| --- | --- | --- | --- | --- |
| TC-61 | admin → khách → dashboard | admin tạo combo; khách mua vé kèm combo; admin mở dashboard | doanh thu combo của phim tăng đúng số tiền combo | commands |

## Failure sweep
| what | fails / times out | null, empty, malformed | twice, or out of order | user leaves / app backgrounds | limits & volume | retry / recovery |
| --- | --- | --- | --- | --- | --- | --- |
| `POST/PUT /api/admin/movies` | TC-27 (lỗi server ở field) | TC-9 | n/a: nút bị khóa khi đang gửi (TC-27); hai admin sửa cùng lúc thì lần cuối thắng, chấp nhận | n/a: request đã gửi sẽ chạy xong | TC-9 (31 cast, độ dài) | TC-27 (giữ dữ liệu đã nhập) |
| `DELETE /api/admin/movies/{id}` | TC-26 | TC-12 | TC-14, TC-6 (booking chen vào giữa thì FK chặn) | n/a | n/a: một phim | TC-26 |
| `PUT /api/admin/showtimes/{id}` | TC-30 | TC-21 | TC-20, TC-19 | n/a | n/a | TC-30 |
| `DELETE /api/admin/showtimes/{id}` | TC-29 | TC-12 tương tự, TC-22 | TC-22, TC-6 | n/a | n/a | TC-29 |
| `PUT …/visibility` | TC-25 | TC-15 (`{}`) | n/a: đặt giá trị tuyệt đối, lặp lại vô hại | n/a | n/a | TC-25 |
| `GET` danh sách admin | TC-25 (`ErrorState` + thử lại) | TC-16 | n/a: đọc | n/a | TC-16 (pageSize) | TC-25 |
| admin combos CRUD | TC-46 | TC-35 | TC-35 (tên trùng, unique index) | n/a | n/a: tối đa 50 ở danh sách công khai | TC-46 |
| `GET /api/combos` từ `BookingPage` | TC-49 | TC-33 | n/a: đọc | n/a | TC-33 (tối đa 50) | TC-49 |
| `POST /pay` có combo | TC-41 | TC-40 | TC-44; combo bị ẩn giữa lúc chọn và lúc trả: TC-39, TC-48 | n/a: cơ chế hiện có (booking hết hạn) | TC-40 (10 dòng, số lượng 10) | TC-41, TC-48 |
| hủy vé có combo | cơ chế refund hiện có | n/a | cơ chế hiện có | n/a | n/a | TC-42 |
| `GET /api/admin/dashboard/movie-sales` | TC-59 | TC-54 | n/a: đọc | n/a | TC-54 (≤366 ngày), 100 phim | TC-59 |
| giữ ghế ở suất vừa bị ẩn | TC-3 | n/a | TC-3 | n/a | n/a | n/a |

## Definition of done
- [ ] Mọi case `commands` là test tự động, sẽ đỏ khi hành vi sai.
- [ ] Mọi case `UI` đã được chạy, bằng ui-verifier hoặc bằng tay (PLAN.md § Manual verification queue).
