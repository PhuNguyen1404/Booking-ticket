# Booking ticket

Hệ thống đặt vé xem phim trực tuyến: khách xem phim đang chiếu, chọn suất, chọn ghế trên sơ đồ phòng, giữ ghế trong
10 phút để thanh toán, rồi nhận vé hoặc hủy vé. Quản trị viên tạo suất chiếu cho từng phòng.

Dự án được xây như một bài thực hành backend nghiêm túc: trọng tâm là làm cho **việc đặt ghế đúng khi nhiều người
cùng tranh một ghế**, thanh toán không bao giờ "mất tiền mà không có vé", và mọi lỗi đều trả về một dạng thống nhất.

## Tính năng

**Khách hàng**
- Đăng ký, đăng nhập, đăng xuất; phiên đăng nhập giữ bằng cookie an toàn (JWT, HttpOnly).
- Xem danh sách phim và trang giới thiệu từng phim: thông tin, tóm tắt, chủ đề, điểm nổi bật, nhân vật và diễn viên,
  các suất chiếu trong 14 ngày tới.
- Xem sơ đồ ghế của một suất: ghế trống, đang được giữ, đã bán; ghế thường và ghế VIP với giá riêng.
- Giữ tối đa 8 ghế trong 10 phút, có đồng hồ đếm ngược.
- Thanh toán (giả lập), có thể mô phỏng thẻ bị từ chối để thử lại.
- Hủy vé: hủy lúc đang giữ ghế bất kỳ lúc nào; hủy vé đã thanh toán tới 30 phút trước giờ chiếu và được hoàn tiền.
- Xem lại toàn bộ vé của mình.

**Quản trị viên**
- Xem danh sách phòng chiếu và số ghế.
- Tạo suất chiếu: hệ thống tự sinh ghế và giá cho suất đó, và chặn hai suất chồng giờ trong cùng một phòng
  (tính cả 15 phút dọn phòng).

**Hệ thống**
- Booking quá hạn giữ ghế tự chuyển sang "hết hạn" và nhả ghế cho người khác.
- Dữ liệu mẫu: 10 phim đứng đầu IMDb Top 250 kèm tagline, tóm tắt, chủ đề, điểm nổi bật và dàn nhân vật/diễn viên
  (mô tả tự viết bằng tiếng Việt), 2 phòng (80 và 72 ghế), suất chiếu 3 ngày tới, một tài khoản admin.

## Những điểm kỹ thuật đáng chú ý

- **Không giữ trùng ghế**: giữ ghế là một câu `UPDATE` có điều kiện trên bảng ghế của suất chiếu, rồi đếm số dòng
  được cập nhật; thiếu một ghế là hủy cả lần giữ và trả 409. Chi tiết: [docs/design-docs/seat-hold.md](docs/design-docs/seat-hold.md).
- **Thanh toán an toàn**: gọi cổng thanh toán bên ngoài transaction; nếu ghế hết hạn ngay trong lúc trừ tiền thì tự
  hoàn tiền; bấm thanh toán hai lần không bị trừ hai lần.
- **Một dạng lỗi duy nhất**: mọi lỗi API là ProblemDetails có `code` ổn định, `retryable` và `traceId`, web dựa vào
  `code` để hiện thông báo tiếng Việt.
- **Thời gian kiểm soát được**: mọi chỗ lấy giờ qua `TimeProvider`, nên test giả lập được việc hết hạn giữ ghế mà
  không phải chờ thật.

## Công nghệ

| Phần | Công nghệ |
| --- | --- |
| API | ASP.NET Core Web API (.NET 10), kiến trúc Domain / Application / Infrastructure / Api |
| Dữ liệu | EF Core; SQL Server (migration), SQLite khi dev và test |
| Xác thực | JWT HS256 trong cookie HttpOnly, rate limit đăng nhập theo IP |
| Web | React + TypeScript (Vite), React Router, TanStack Query |
| Test | xUnit + WebApplicationFactory (API), Vitest + Testing Library (web) |

## Cấu trúc thư mục

| Thư mục | Nội dung |
| --- | --- |
| `src/Domain` | Entity và quy tắc nghiệp vụ thuần (giá ghế, trạng thái booking) |
| `src/Application` | Use case: giữ ghế, thanh toán, hủy vé, tài khoản, quản trị |
| `src/Infrastructure` | EF Core, migration, dữ liệu mẫu, JWT, cổng thanh toán giả lập |
| `src/Api` | Controller, xác thực, xử lý lỗi, tiến trình nền dọn booking hết hạn |
| `tests/Tests` | Unit test và integration test |
| `web` | Giao diện React |
| `docs` | Yêu cầu, ERD, sơ đồ trạng thái, thiết kế, độ tin cậy, bảo mật |
| `plans` | Kế hoạch và lịch sử triển khai theo từng nhóm việc |

## Tài liệu

- [Chạy dự án](docs/getting-started.md): cài đặt, chạy API, web và test.
- [Kiến trúc](ARCHITECTURE.md): các tầng và luật phụ thuộc.
- [Mục lục tài liệu](docs/README.md): yêu cầu, ERD, sơ đồ trạng thái booking, độ tin cậy, bảo mật.
