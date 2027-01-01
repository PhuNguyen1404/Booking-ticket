# Độ tin cậy

## Dạng lỗi
Mọi lỗi HTTP là ProblemDetails (RFC 9457) với các trường:
`type`, `title`, `status`, `detail`, `code`, `retryable`, `traceId`, và `errors` khi là lỗi validation theo field.
Lỗi nghiệp vụ có thêm extension riêng (ví dụ `unavailableSeatIds` khi ghế không còn).

`code` lấy từ `src/Application/Common/ErrorCodes.cs`; bảng code → HTTP nằm ở `src/Api/Errors/ErrorStatusMap.cs`.
Đó là nguồn sự thật, không sao chép bảng vào tài liệu này.

## Hành vi khi lỗi
- Sai dữ liệu đầu vào: 400 `VALIDATION_FAILED`, kèm `errors` theo field.
- Lỗi nghiệp vụ dự kiến: mã và HTTP theo `ErrorStatusMap`; không bao giờ thành 500.
- Xung đột ghế: 409 `SEAT_UNAVAILABLE`, retryable, kèm danh sách ghế.
- Lỗi không lường trước: 500 `INTERNAL_ERROR`, `detail` chung chung, log Error kèm `traceId`; không lộ message, stack hay SQL.

## Retry và timeout
- SQL Server: `EnableRetryOnFailure(3)` qua execution strategy. Mỗi đơn vị công việc có transaction chạy trong delegate của strategy,
  bắt đầu bằng `ChangeTracker.Clear()` để chạy lại an toàn khi deadlock (1205).
- Cổng thanh toán: timeout theo `Booking:PaymentTimeoutSeconds`; không retry tự động.
- Mutation phía web không tự retry.

## Sweeper hết hạn
- Chạy mỗi `Booking:ExpirySweepSeconds` giây; bật/tắt bằng `Booking:ExpirySweepEnabled`.
- Idempotent: mọi thay đổi là update có điều kiện, chạy nhiều instance vẫn an toàn.
- Lỗi một vòng được log; vòng sau vẫn chạy.

## Refund
- Hủy vé đã thanh toán: commit DB trước (payment `RefundPending`), sau đó mới gọi refund.
- Refund thất bại để payment ở `RefundPending`. Chưa có job thử lại: đây là nợ kỹ thuật đã biết.

## Khởi động
- Cấu hình sai thì dừng ngay, thông báo nêu đúng tên khóa (ví dụ `Booking:HoldMinutes must be between 1 and 60.`).

## Hạn chế đã biết
- Test chạy trên SQLite: không chứng minh được ngữ nghĩa khóa của SQL Server.
- Tranh chấp thật chỉ kiểm được khi có SQL Server: test TC-35 (`[SqlServerFact]`, bật bằng biến môi trường `CINEMABOOKING_TEST_SQLSERVER`).
