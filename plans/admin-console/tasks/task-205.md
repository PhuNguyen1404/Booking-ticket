---
id: task-205
title: "Web: admin showtimes list and edit mode of the showtime form"
group: 1
depends_on: [task-204]
files:
  - web/src/api/types.ts
  - web/src/App.tsx
  - web/src/pages/AdminShowtimesPage.tsx   # new
  - web/src/pages/AdminShowtimesPage.module.css   # new
  - web/src/pages/AdminShowtimesPage.test.tsx   # new
  - web/src/pages/AdminShowtimePage.tsx
  - web/src/pages/AdminShowtimePage.test.tsx
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Trang `/admin/showtimes` liệt kê suất (lọc theo phim) với các thao tác ẩn, hiện, sửa, xóa. Trang tạo suất sẵn có thêm chế
độ sửa tại `/admin/showtimes/:showtimeId/edit`.

## Definition of Done
- [x] `types.ts` có `AdminShowtimeListItemDto` (như § Shared names).
- [x] `App.tsx` có route `/admin/showtimes` và `/admin/showtimes/:showtimeId/edit` (cùng component `AdminShowtimePage`), bọc `RequireAuth role="Admin"`.
- [x] `/admin/showtimes` (TC-29):
  - `AdminNav` ở đầu trang;
  - ô chọn `Phim` (`Tất cả` + danh sách phim từ `['admin-movies', 1]`); đổi lựa chọn thì về trang 1, query `['admin-showtimes', movieId ?? null, page]`;
  - bảng có các cột `Phim`, `Phòng`, `Bắt đầu`, `Giá gốc`, `Đã bán`, `Trạng thái`, và cột thao tác;
  - suất ẩn, hoặc phim của suất ẩn, hiện `Đang ẩn`;
  - nút `Ẩn`/`Hiện`; link `+ Tạo suất chiếu` tới `/admin/showtimes/new`; phân trang; có trạng thái đang tải, lỗi và rỗng `Chưa có suất chiếu nào`.
- [x] Suất có `bookingCount > 0`: `Sửa` và `Xóa` bị vô hiệu, cạnh đó có chữ `Đã có vé`. `Xóa` hỏi `window.confirm`; 409 hiện `errorMessage` (TC-29).
- [x] `AdminShowtimePage` ở chế độ sửa (có `showtimeId` hợp lệ qua `parseId`) (TC-30):
  - tiêu đề `Sửa suất chiếu`;
  - tìm suất để điền sẵn bằng `GET /api/admin/showtimes?page=1&pageSize=50` rồi lọc theo id; không thấy thì hiện `NotFoundPage` (hạn chế đã biết: chỉ điền sẵn được suất nằm trong 50 suất mới nhất, ghi comment);
  - giờ hiển thị theo giờ địa phương trong `datetime-local`;
  - lưu gọi `PUT /api/admin/showtimes/{id}`; thành công chuyển về `/admin/showtimes`; lỗi 409 hiện thông điệp.
  Chế độ tạo giữ hành vi cũ và có thêm `AdminNav`.
- [x] Sau mọi mutation: invalidate `['admin-showtimes']` và `['movie-showtimes']`.

## Wiring
- Adds: `AdminShowtimesPage`; chế độ sửa trong `AdminShowtimePage`.
- Called from: `App.tsx`; `AdminNav` (task-204) đã trỏ `/admin/showtimes`.

## Context
- Ưu tiên một endpoint đọc một suất để điền form. Plan không có endpoint đó, nên dùng danh sách như trên thay vì thêm endpoint.
- Đổi ISO (UTC) sang giá trị `datetime-local`: dùng `Date` với giờ địa phương, định dạng `YYYY-MM-DDTHH:mm`. Viết thành hàm thuần, cục bộ trong `AdminShowtimePage.tsx`.

## Pattern to mirror
`web/src/pages/AdminMoviesPage.tsx` (task-204) cho bảng, ẩn/hiện, xóa, phân trang. `AdminShowtimePage.tsx` hiện có cho form.

## Constraints / Do NOT touch
- Không sửa `AdminNav`, `Layout` (task-204 đã xong phần này).

## Self-check
- In `.`: `npm --prefix web run typecheck`
- In `.`: `npm --prefix web run lint`
- In `.`: `npm --prefix web run test -- src/pages/AdminShowtimesPage.test.tsx src/pages/AdminShowtimePage.test.tsx`

### UI check
- App under test: `dotnet run --project src/Api` và `npm --prefix web run dev` → http://localhost:5173 (đăng nhập admin)
- Steps:
  1. Vào **Quản trị** → **Suất chiếu** → **+ Tạo suất chiếu**. Chọn `Phim thử` (từ task-204, nếu đang ẩn thì bấm **Hiện** trước), chọn một phòng, giờ ngày mai 20:00, rồi lưu.
  2. Về **Suất chiếu**, chọn phim `Phim thử` ở ô **Phim**, bấm **Sửa** ở suất vừa tạo, đổi giờ thành 21:00, rồi lưu.
  3. Mở trang phim `Phim thử` ở phía khách.
- Expected:
  - Sau 1 và 2: bảng hiện suất 21:00 (TC-30).
  - Sau 3: suất 21:00 có trong danh sách (TC-32).
