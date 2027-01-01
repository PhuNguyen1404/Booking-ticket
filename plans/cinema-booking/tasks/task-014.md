---
id: task-014
title: "Web: admin create showtime page"
group: 4
depends_on: [task-011]
files:
  - web/src/pages/AdminShowtimePage.tsx
  - web/src/pages/AdminShowtimePage.module.css   # new
model: haiku
risk: low
ui_verify: none
status: todo
---

## Objective
Trang cho Admin tạo suất chiếu mới.

## Definition of Done
- [ ] Customer mở `/admin/showtimes/new` thấy `Bạn không có quyền truy cập` (do `RequireAuth role="Admin"` của task-011) (TC-62).
- [ ] Form có **Phim** (select), **Phòng** (select, kèm số ghế), **Giờ bắt đầu** (`datetime-local`), **Giá gốc (₫)** (number, 10 000–1 000 000, mặc định 90 000); tất cả có `<label>`.
- [ ] Gửi thành công → `Đã tạo suất chiếu` kèm giờ bắt đầu–kết thúc (`formatDateTime`) và số ghế; form giữ phim/phòng, xóa giờ (TC-62).
- [ ] 409 `SHOWTIME_OVERLAP` → `Phòng đã có suất chiếu trong khung giờ này`; 400 có `fieldErrors.startsAt` / `basePriceVnd` → hiện dưới ô tương ứng; nút **Tạo suất chiếu** disabled khi đang gửi (TC-62).
- [ ] Không tải được phim/phòng → `<ErrorState />` với **Thử lại**.

## Wiring
- Adds: nội dung `AdminShowtimePage` (thay stub).
- Called from: `App.tsx` (task-011) route `/admin/showtimes/new` trong `RequireAuth role="Admin"` — giữ nguyên tên export.
- Reachable from: nav **Tạo suất chiếu** (chỉ hiện với Admin).

## Context
- Query `['admin-auditoriums']` → GET `/api/admin/auditoriums` (`AuditoriumDto[]`); `['admin-movies']` → GET `/api/movies?page=1&pageSize=50` (dùng `items`).
- Gửi: POST `/api/admin/showtimes` body `{ movieId, auditoriumId, startsAt: new Date(localValue).toISOString(), basePriceVnd }`
  (`datetime-local` hiểu theo giờ của trình duyệt; ghi chú dưới ô: `Theo giờ trên máy của bạn`).
- Kiểm trước khi gửi (chỉ để báo sớm, server vẫn quyết): chưa chọn phim/phòng/giờ → lỗi dưới ô `Bắt buộc`.
- Dùng `apiFetch`, `ApiError`, `errorMessage`, `formatDateTime`, `<Loading />`, `<ErrorState />` từ task-011.
- Sau thành công: `invalidateQueries(['movie-showtimes', movieId])`.

## Constraints / Do NOT touch
- Chỉ hai file trong `files`. Không sửa `App.tsx`, `RequireAuth`.

## Self-check
- Trong `web/`: `npm run typecheck` · `npx eslint src/pages/AdminShowtimePage.tsx`

### UI check
- App under test: gốc repo `dotnet run --project src/Api` (đã đặt `Seed:AdminPassword`); trong `web/` `npm run dev` → http://localhost:5173/login
- Steps:
  1. Đăng nhập bằng tài khoản khách, mở http://localhost:5173/admin/showtimes/new.
  2. Đăng xuất, đăng nhập `admin@cinema.local` với mật khẩu đã đặt, bấm **Tạo suất chiếu** trên nav.
  3. Chọn phim đầu tiên, **Phòng 1**, giờ bắt đầu ngày mai 22:00, giá 90000, bấm **Tạo suất chiếu**.
  4. Bấm **Tạo suất chiếu** lại với cùng phòng và giờ 22:30.
- Expected: sau 1 `Bạn không có quyền truy cập`; sau 3 `Đã tạo suất chiếu` và `80` ghế; sau 4 `Phòng đã có suất chiếu trong khung giờ này` (TC-62).
