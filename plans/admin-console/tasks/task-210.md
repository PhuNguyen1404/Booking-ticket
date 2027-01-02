---
id: task-210
title: "Admin dashboard API: movie sales report"
group: 3
depends_on: []
files:
  - src/Application/Admin/AdminDashboardDtos.cs   # new
  - src/Application/Admin/IAdminDashboardService.cs   # new
  - src/Application/Admin/AdminDashboardService.cs   # new
  - src/Api/Controllers/AdminDashboardController.cs   # new
  - tests/Tests/Admin/AdminDashboardTests.cs   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
`GET /api/admin/dashboard/movie-sales?from&to` trả số vé, số booking, doanh thu vé và doanh thu combo theo phim trong một
khoảng thời gian, xếp phim bán chạy nhất lên đầu.

## Definition of Done
- [x] Response là `MovieSalesReportDto` như § Shared names; chỉ đếm booking `Status == Paid` có `PaidAt` trong `[from, to)` (TC-52).
- [x] Các số liệu (TC-52):
  - `Tickets`: số `BookingSeat`;
  - `Bookings`: số booking;
  - `TicketRevenueVnd`: tổng `BookingSeat.PriceVnd`;
  - `ComboRevenueVnd`: tổng `Quantity × UnitPriceVnd` của `BookingCombo`.
  Booking Pending, Cancelled, Expired và Paid ngoài khoảng không được tính.
- [x] `Movies`: chỉ phim có ít nhất 1 booking trong khoảng, sắp `Tickets` giảm, `TicketRevenueVnd` giảm, `MovieId` tăng, tối đa 100. `Totals` tính trên mọi booking trong khoảng, không chỉ 100 phim đầu (TC-52, TC-53).
- [x] Không tham số: `to` = `timeProvider.GetUtcNow()`, `from` = `to − 30 ngày`. `From` và `To` trong response là UTC. `from >= to`: 400 field `from`. `to − from > 366 ngày`: 400 field `to` (TC-54).
- [x] Phim ẩn vẫn có trong báo cáo với `IsActive = false` (TC-55). Khách nhận 403, ẩn danh nhận 401 (TC-56).
- [x] Test TC-61 đi qua HTTP thật: admin tạo combo (`POST /api/admin/combos`), khách giữ ghế và thanh toán kèm combo, rồi báo cáo có `ComboRevenueVnd` đúng cho phim đó.

## Wiring
- Adds: `AdminDashboardController` (`[Route("api/admin/dashboard")]`, policy Admin, `[HttpGet("movie-sales")]` với `[FromQuery] DateTimeOffset? from, DateTimeOffset? to`), `AdminDashboardService : IAdminDashboardService, IApplicationService`.
- Called from: HTTP; web ở task-211.

## Context
- Tổng hợp trong SQL (BE-22), ba truy vấn nhóm theo `MovieId` trên booking Paid trong khoảng:
  1. bookings: `db.Bookings.Where(paid && in range).GroupBy(b => b.Showtime.MovieId).Select(g => new { MovieId = g.Key, Bookings = g.Count() })`;
  2. seats: `db.BookingSeats.Where(bs => bs.Booking paid && in range).GroupBy(bs => bs.Booking.Showtime.MovieId).Select(g => new { g.Key, Tickets = g.Count(), Revenue = g.Sum(x => x.PriceVnd) })`;
  3. combos: tương tự trên `db.BookingCombos`, `Sum(x => (long)x.Quantity * x.UnitPriceVnd)`.
  Ghép ba kết quả trong bộ nhớ (kích thước bằng số phim), rồi lấy `Title`, `IsActive` của các phim đó bằng một truy vấn `Where(ids.Contains)`. Kiểm tên navigation thật trong `BookingSeat.cs` và `BookingCombo.cs`.
- Bẫy SQLite: `Sum` trên `long` trả `long`. Nhóm rỗng không có dòng nên không có null. Nếu EF không dịch được `GroupBy` theo navigation lồng nhau, chọn trước `MovieId` bằng `Select` rồi mới `GroupBy`.
- So sánh `PaidAt` với `from.UtcDateTime`, `to.UtcDateTime`.
- Dữ liệu test: tạo booking Paid qua `f.ExecuteDbAsync` (đặt `Status`, `PaidAt`, thêm `BookingSeat`, `BookingCombo`) để kiểm soát thời điểm, hoặc qua luồng HTTP cho TC-61. `FakeTimeProvider` của factory bắt đầu ở 2030-01-01.

## Pattern to mirror
`src/Api/Controllers/AdminController.cs`; `tests/Tests/Bookings/BookingReadTests.cs` cho cách dựng booking trong test.

## Constraints / Do NOT touch
- Chỉ đọc, không ghi DB. Không sửa controller admin khác.

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin.AdminDashboardTests"`
