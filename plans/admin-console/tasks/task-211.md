---
id: task-211
title: "Web: admin dashboard page"
group: 3
depends_on: []
files:
  - web/src/api/types.ts
  - web/src/App.tsx
  - web/src/components/AdminNav.tsx
  - web/src/components/Layout.tsx
  - web/src/pages/AdminDashboardPage.tsx   # new
  - web/src/pages/AdminDashboardPage.module.css   # new
  - web/src/pages/AdminDashboardPage.test.tsx   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Trang `/admin` (Tổng quan) hiện số vé và doanh thu theo phim trong khoảng ngày chọn được, kèm biểu đồ thanh để thấy phim
nào được xem nhiều nhất.

## Definition of Done
- [x] `types.ts` có `MovieSalesReportDto`, `MovieSalesTotalsDto`, `MovieSalesDto` (camelCase, như § Shared names).
- [x] `App.tsx` có route `/admin` bọc `RequireAuth role="Admin"`. `AdminNav` có mục đầu `Tổng quan` (`/admin`, `end`). Link `Quản trị` trong `Layout` đổi đích thành `/admin`.
- [x] Bộ lọc có `Từ ngày` và `Đến ngày` (`<input type="date">`), mặc định 30 ngày gần nhất theo giờ trình duyệt (ngày cuối là hôm nay), và nút `Xem`. Bấm `Xem` gọi `GET /api/admin/dashboard/movie-sales?from=<ISO>&to=<ISO>` (TC-58):
  - `from` = 00:00 giờ địa phương của `Từ ngày`;
  - `to` = 00:00 giờ địa phương của ngày sau `Đến ngày`;
  - cả hai là `Date.toISOString()`; query key `['movie-sales', from, to]`.
  `Đến ngày` trước `Từ ngày` thì hiện `Ngày kết thúc phải sau ngày bắt đầu` và không gọi API.
- [x] 4 ô tổng: `Vé đã bán`, `Số booking`, `Doanh thu vé`, `Doanh thu combo` (tiền dùng `formatVnd`) (TC-57).
- [x] Bảng xếp hạng có các cột `#`, `Phim` (kèm chữ `Đang ẩn` nếu `isActive` false), `Vé`, `Booking`, `Doanh thu vé`, `Doanh thu combo`, và cột `Tỷ lệ`. Cột `Tỷ lệ` là thanh `div` có `style={{ width: \`${tickets / maxTickets * 100}%\` }}` và `aria-label="<tickets> vé"` (TC-57).
- [x] Rỗng: `Chưa có vé nào được bán trong khoảng này`. Lỗi: `ErrorState` kèm thử lại. Đang tải: `Loading` (TC-59).
- [x] Lỗi 400 của server (ví dụ khoảng quá 366 ngày) hiện `errorMessage` cùng lỗi field nếu có.

## Wiring
- Adds: `AdminDashboardPage`. Called from: `App.tsx` route `/admin`; `AdminNav` `Tổng quan`; `Layout` `Quản trị`.

## Context
- Contract ở SYSTEM-CONTEXT.md § Dashboard; API do task-210 viết song song. Test mock `fetch` theo contract đó.
- Tính ngày mặc định bằng `Date` địa phương; không dùng thư viện ngày. Đặt hàm tính khoảng `from`/`to` trong file trang và export để test.
- Bảng có tối đa 100 dòng nên không cần ảo hóa.

## Pattern to mirror
`web/src/pages/AdminMoviesPage.tsx` (task-204) cho bố cục admin, `AdminNav`, trạng thái tải và lỗi.

## Constraints / Do NOT touch
- Không thêm thư viện biểu đồ.

## Self-check
- In `.`: `npm --prefix web run typecheck`
- In `.`: `npm --prefix web run lint`
- In `.`: `npm --prefix web run test -- src/pages/AdminDashboardPage.test.tsx`

### UI check
- App under test: `dotnet run --project src/Api` và `npm --prefix web run dev` → http://localhost:5173 (đăng nhập admin, đã có vé bán ở UI check của task-209)
- Steps:
  1. Bấm **Quản trị** ở thanh trên cùng.
  2. Giữ khoảng ngày mặc định, bấm **Xem**.
- Expected: trang **Tổng quan** có phim vừa bán với `Vé` = 2, `Doanh thu combo` = 158.000 ₫, và thanh của phim đứng đầu rộng hết cột (TC-60).
