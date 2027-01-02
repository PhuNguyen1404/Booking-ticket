---
id: task-204
title: "Web: admin navigation, movies list and movie form"
group: 1
depends_on: []
files:
  - web/src/api/types.ts
  - web/src/App.tsx
  - web/src/components/Layout.tsx
  - web/src/components/AdminNav.tsx   # new
  - web/src/components/AdminNav.module.css   # new
  - web/src/pages/AdminMoviesPage.tsx   # new
  - web/src/pages/AdminMoviesPage.module.css   # new
  - web/src/pages/AdminMoviesPage.test.tsx   # new
  - web/src/pages/AdminMovieFormPage.tsx   # new
  - web/src/pages/AdminMovieFormPage.module.css   # new
  - web/src/pages/AdminMovieFormPage.test.tsx   # new
  - web/src/pages/AdminShowtimePage.tsx
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Tạo khu quản trị trên web: thanh điều hướng admin, trang danh sách phim (ẩn, hiện, xóa) và form thêm hoặc sửa phim, nối vào
API của task-202.

## Definition of Done
- [x] `types.ts` có `AdminMovieListItemDto`, `AdminMovieDetailDto`, `AdminCastMemberDto`, `SaveMovieRequest`, `SaveCastMember`, `SaveMovieDescription` (camelCase, như § Shared names).
- [x] `AdminNav` là `<nav aria-label="Quản trị">` có `NavLink` `Phim` (`/admin/movies`) và `Suất chiếu` (`/admin/showtimes`). Mỗi trang admin render nó ở đầu trang.
- [x] `Layout`: link `Tạo suất chiếu` đổi thành `Quản trị`, dẫn tới `/admin/movies`, chỉ hiện khi `user?.role === 'Admin'`.
- [x] `App.tsx` có các route `/admin/movies`, `/admin/movies/new`, `/admin/movies/:movieId/edit`, bọc `RequireAuth role="Admin"`.
- [x] `/admin/movies` (TC-25):
  - bảng có các cột `Tên phim`, `Thể loại`, `Thời lượng`, `Suất`, `Booking`, `Trạng thái`, và cột thao tác;
  - phim ẩn hiện chữ `Đang ẩn`;
  - nút `Ẩn`/`Hiện` gọi `PUT /api/admin/movies/{id}/visibility`;
  - link `Sửa` và nút `+ Thêm phim`;
  - phân trang `Trang trước`/`Trang sau` theo `totalCount`;
  - có `Loading`, `ErrorState` (kèm thử lại) và dòng rỗng `Chưa có phim nào`.
- [x] `Xóa` hỏi `window.confirm('Xóa phim "<title>"?')`. Đồng ý thì gọi `DELETE` rồi invalidate. Lỗi (ví dụ 409) hiện `errorMessage(err)` trong `role="alert"`. Hủy confirm thì không gọi API (TC-26).
- [x] `/admin/movies/new` và `/admin/movies/:movieId/edit` (TC-27, TC-28):
  - các ô `Tên phim`*, `Tên gốc`, `Năm phát hành`, `Đạo diễn`, `Điểm IMDb`, `Thể loại`*, `Thời lượng (phút)`*, `Độ tuổi`*, `Khẩu hiệu`, `Tóm tắt`;
  - `Chủ đề` và `Điểm nổi bật`, mỗi dòng một mục;
  - danh sách diễn viên có các ô `Diễn viên`, `Vai`, `Mô tả vai`, nút `+ Thêm diễn viên` và `Bỏ` từng dòng.
- [x] Ô bắt buộc trống thì hiện `Bắt buộc` dưới ô và không gọi API. Lỗi field của server (`ApiError.fieldErrors`) hiện dưới ô tương ứng. Lỗi chung hiện `errorMessage`. Dữ liệu đã nhập được giữ khi lỗi. Nút `Lưu` bị khóa khi đang gửi.
- [x] Lưu thành công: invalidate `['admin-movies']`, `['admin-movie', id]`, `['movies']`, `['movie', id]`, rồi `navigate('/admin/movies')`. Chế độ sửa nạp `GET /api/admin/movies/{id}`; id sai định dạng hoặc 404 hiện `NotFoundPage`, như các trang khác dùng `parseId`.
- [x] `AdminShowtimePage` lấy danh sách phim từ `GET /api/admin/movies?page=1&pageSize=50` (kiểu `Paged<AdminMovieListItemDto>`), không dùng `/api/movies` nữa; query key `['admin-movies', 1]`. Sửa test hiện có nếu nó mock URL cũ.

## Wiring
- Adds: `AdminNav`, `AdminMoviesPage`, `AdminMovieFormPage`.
- Called from: `web/src/App.tsx` (route), `web/src/components/Layout.tsx` (link `Quản trị`).

## Context
- Payload gửi đi: số rỗng gửi `null`; `Chủ đề`/`Điểm nổi bật` tách theo dòng, trim, bỏ dòng rỗng. Nếu mọi ô mô tả đều rỗng thì gửi `description: null`.
- `Điểm IMDb` là `<input type="number" step="0.1" min="0" max="10">`.
- Không kiểm trùng ở client những gì server đã kiểm. Client chỉ kiểm ô bắt buộc.
- `AdminShowtimePage.test.tsx` có `refetchQueries({ queryKey: ['admin-movies'] })`. Giữ khớp theo prefix.

## Pattern to mirror
`web/src/pages/AdminShowtimePage.tsx` và `AdminShowtimePage.test.tsx`: cấu trúc form, `useMutation`, lỗi field, `renderPage` trong test. `web/src/pages/MyBookingsPage.tsx`: phân trang.

## Constraints / Do NOT touch
- Không thêm thư viện. Không đổi route `/admin/showtimes/new`.

## Self-check
- In `.`: `npm --prefix web run typecheck`
- In `.`: `npm --prefix web run lint`
- In `.`: `npm --prefix web run test -- src/pages/AdminMoviesPage.test.tsx src/pages/AdminMovieFormPage.test.tsx src/pages/AdminShowtimePage.test.tsx`

### UI check
- App under test: `dotnet run --project src/Api` và `npm --prefix web run dev` → http://localhost:5173
- Steps:
  1. Đăng nhập bằng tài khoản khách, nhìn thanh trên cùng, rồi mở http://localhost:5173/admin/movies.
  2. Đăng xuất, đăng nhập admin, bấm **Quản trị**.
  3. Bấm **+ Thêm phim**, nhập `Phim thử`, thể loại `Drama`, thời lượng `100`, độ tuổi `T13`, bấm **Lưu**.
  4. Mở trang chủ http://localhost:5173/.
  5. Quay lại **Quản trị**, bấm **Ẩn** ở dòng `Phim thử`, rồi mở lại trang chủ.
- Expected:
  - Sau 1: không có link **Quản trị**, trang báo `Bạn không có quyền truy cập` (TC-31).
  - Sau 2: thấy thanh `Phim`, `Suất chiếu` và bảng phim (TC-31).
  - Sau 3 và 4: `Phim thử` có trong bảng và ở trang chủ (TC-32).
  - Sau 5: dòng có chữ `Đang ẩn`; trang chủ không còn `Phim thử` (TC-32).
