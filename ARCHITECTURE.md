# Kiến trúc

## System shape
Sản phẩm đặt vé xem phim. Luồng chính: khách duyệt phim → chọn suất và ghế → giữ ghế 10 phút → thanh toán (giả lập) → vé.
Hành vi sản phẩm: `docs/product-specs/requirements.md`.

Runtime:
- Web API `src/Api` (ASP.NET Core, .NET 10): REST dưới `/api`, JWT, background sweeper hết hạn booking (`BackgroundService` do host sở hữu).
- SPA `web/` (React + Vite): chỉ gọi `/api`; dev qua proxy tới API.
- Database: SQL Server là mục tiêu; dev/test dùng SQLite (`Database:Provider`).

## Domain map
| Domain | Sở hữu | Entry point | Spec |
| --- | --- | --- | --- |
| Catalog | phim (kèm mô tả JSON và dàn diễn viên), phòng chiếu, ghế, suất chiếu; cờ ẩn (`IsActive`) của phim và suất | `/api/movies`, `/api/movies/{id}`, `/api/movies/{id}/showtimes`, `/api/showtimes/{id}/seats`, `/api/admin/movies`, `/api/admin/showtimes`, `/api/admin/dashboard`, `/api/admin/*` | `docs/product-specs/requirements.md`, `docs/design-docs/erd.md` |
| Booking | giữ ghế, booking, trạng thái | `/api/bookings` (tạo, xem, danh sách của tôi) | `docs/design-docs/booking-states.md`, `docs/design-docs/seat-hold.md` |
| Payment | thanh toán và hoàn tiền giả lập | `POST /api/bookings/{id}/pay`, `POST /api/bookings/{id}/cancel`, `IPaymentGateway` | `docs/design-docs/booking-states.md` |
| Combo | combo bán kèm vé, giá chốt khi thanh toán (`BookingCombo`) | `/api/combos`, `/api/admin/combos` | `docs/product-specs/requirements.md`, `docs/design-docs/booking-states.md` |
| Identity | người dùng, đăng ký, đăng nhập, JWT | `/api/auth/*` | `docs/SECURITY.md` |
| Web | màn hình khách và khu admin `/admin` | `web/src/pages` | `docs/product-specs/requirements.md` |

## Layer model
```
Domain → Application → Infrastructure → Api
web  ── HTTP /api ──→ Api
```
Ánh xạ sang mô hình `Types → Config → Repo → Service → Runtime → UI`: Domain ≈ Types, Infrastructure ≈ Config/Repo,
Application ≈ Service, Api ≈ Runtime, web ≈ UI.

## Hard dependency rules
- Domain không tham chiếu project nào và không có attribute EF (cấu hình bằng `IEntityTypeConfiguration<T>` trong Infrastructure).
- Application không biết HTTP, SQL Server hay SQLite; chỉ dùng `IAppDbContext` và các interface trong `Abstractions/`.
- Infrastructure cài các interface của Application.
- Controller không chứa logic nghiệp vụ hay truy vấn; chỉ bind request DTO, gọi service, trả kết quả.
- Web không giữ token trong JavaScript; token nằm trong cookie HttpOnly.
- Thêm thư viện phải ghi lý do trong plan.

## Cross-cutting
| Concern | Boundary | Ghi chú |
| --- | --- | --- |
| Thời gian | `TimeProvider` được inject | Không `DateTime.Now/UtcNow` trong `src/`; test dùng `FakeTimeProvider` |
| Lỗi | `AppException` + `ErrorCodes` → `AppExceptionHandler` (`src/Api/Errors/`) | Một dạng ProblemDetails duy nhất; HTTP theo `ErrorStatusMap.cs`; `RESOURCE_IN_USE` (409) cho thao tác bị chặn vì đã có booking |
| Auth | `src/Api/Auth/` | JWT HS256 (issuer/audience cố định), cookie `cb_access`, policy `Admin` |
| Thanh toán | `IPaymentGateway` (Application), bản giả lập ở Infrastructure | Không gọi trong transaction |
| Cấu hình | section `Database`, `Jwt`, `Booking`, `Seed`, `RateLimiting` | Validate lúc khởi động; lỗi nêu đúng tên khóa |
| Truy cập dữ liệu | `IAppDbContext`, `AsNoTracking()` + `Select` ra DTO | Mọi đổi trạng thái là update có điều kiện + đếm dòng |
| Logging | `ILogger` có cấu trúc | Không ghi email, mật khẩu, token |

## Current hot spots
- Giữ ghế, thanh toán, hủy vé: tranh chấp đồng thời (xem `docs/design-docs/seat-hold.md`).
- Khác biệt SQLite (dev/test) và SQL Server (thật): test SQLite không chứng minh được ngữ nghĩa khóa; xem `docs/RELIABILITY.md`.
- Sweeper có thể chạy trên nhiều instance: mọi thao tác phải idempotent.
- Refund thất bại để payment ở `RefundPending`; chưa có job thử lại.

## Change checklist
- Đổi ranh giới giữa domain, tầng hoặc project → cập nhật file này.
- Đổi lý do thiết kế → ghi vào `docs/design-docs/`.
- Luật nên có máy kiểm → thêm test hoặc analyzer.
- Đổi model dữ liệu → migration mới, rồi kiểm `has-pending-model-changes`.
- Thêm mã lỗi → `ErrorCodes`, `ErrorStatusMap`, và thông điệp phía web.
- Thêm thư viện → ghi lý do trong plan.
