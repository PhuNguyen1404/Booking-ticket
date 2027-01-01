---
id: task-012
title: "Web: movies, showtimes, seat map and hold"
group: 4
depends_on: [task-011]
files:
  - web/src/pages/MoviesPage.tsx
  - web/src/pages/MoviesPage.module.css   # new
  - web/src/pages/MovieShowtimesPage.tsx
  - web/src/pages/SeatMapPage.tsx
  - web/src/components/SeatGrid.tsx   # new
  - web/src/components/SeatGrid.module.css   # new
  - web/src/lib/seatSelection.ts   # new
  - web/src/lib/seatSelection.test.ts   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Luồng chọn vé: danh sách phim → suất chiếu của phim → sơ đồ ghế, chọn tối đa 8 ghế và giữ ghế, chuyển tới trang booking.

## Definition of Done
- [x] `seatSelection.toggle` không cho vượt 8 ghế và trả lỗi `Tối đa 8 ghế mỗi lần đặt`; ghế `Held`/`Booked` không chọn được; bỏ chọn giảm tổng (TC-52, test).
- [x] `/` liệt kê phim (tên, thể loại, thời lượng, nhãn tuổi), phân trang **Trang trước** / **Trang sau**; API lỗi → `Không tải được dữ liệu` + **Thử lại** (TC-54).
- [x] `/movies/:movieId` liệt kê suất theo ngày (giờ VN), mỗi suất là link tới `/showtimes/:id`; không có suất → `Chưa có suất chiếu`.
- [x] `/showtimes/:showtimeId` vẽ lưới ghế theo hàng; ghế là `<button>` có `aria-label` (ví dụ `Ghế A5, Vip, 110.000 ₫, còn trống`) và `aria-pressed`; trạng thái không chỉ bằng màu (có chú thích và ký hiệu).
- [x] **Giữ ghế** (disabled khi chưa chọn hoặc đang gửi) → POST `/api/bookings` → chuyển tới `/bookings/{id}` (TC-55). Chưa đăng nhập → chuyển `/login?returnTo=/showtimes/{id}`.
- [x] 409 `SEAT_UNAVAILABLE` → thông báo `Một số ghế vừa có người giữ, vui lòng chọn lại`, bỏ các ghế trong `unavailableSeatIds` khỏi lựa chọn, tải lại sơ đồ (TC-56).

## Wiring
- Adds: nội dung 3 trang (thay stub), `SeatGrid`, `seatSelection`.
- Called from: `App.tsx` (task-011) đã định tuyến `MoviesPage`, `MovieShowtimesPage`, `SeatMapPage` — giữ nguyên tên export.
- Reachable from: http://localhost:5173/ → phim → suất → ghế.

## Context
- Query: `['movies', page]` → `/api/movies?page=&pageSize=12`; `['movie-showtimes', movieId]`; `['seats', showtimeId]` với
  `refetchInterval: 15000`. Trang lưu trong URL (`?page=2`) để tải lại/back giữ được (WEB-13).
- Tiêu đề trang suất chiếu: lấy tên phim từ `ShowtimeDto` không có → hiện `Suất chiếu` và tên phòng; không gọi thêm endpoint.
- `seatSelection.ts` (thuần, để test): `type Selection = number[]`; `toggle(sel, seat: SeatDto, max = 8): { selection; error: string | null }`;
  `total(sel, seats): number`. Ghế không `Available` → trả nguyên `sel`, error null (nút đã disabled).
- `SeatGrid` props: `seats`, `selected: number[]`, `onToggle(seat)`. Nhóm theo `row`, sắp `number`. Ký hiệu: trống `□`, đang chọn `■`,
  đang giữ `◐`, đã bán `✕`, Vip có viền khác màu + chữ `VIP` trong chú thích.
- Mutation giữ ghế: `useMutation` POST `{ showtimeId, seatIds }`; success → `invalidateQueries(['seats', showtimeId])`,
  `navigate('/bookings/' + id)`. Lỗi khác 409 → `errorMessage(err)` trong `role="alert"`. 401 → handler chung của task-011 chỉ đặt `['me']` = null (route này KHÔNG bọc `RequireAuth`), nên chính `SeatMapPage` phải `navigate('/login?returnTo=/showtimes/' + showtimeId)` khi POST trả 401 và khi bấm **Giữ ghế** lúc `useAuth().status === 'anonymous'`.
- Dùng `formatVnd`, `formatDateTime`, `<Loading />`, `<ErrorState />`, `useAuth()` từ task-011. `key` là id, không dùng index (REACT-8).

## Constraints / Do NOT touch
- Không sửa `App.tsx`, `api/*`, `auth/*`, `lib/format.ts`, `lib/errorMessages.ts`, `index.css`.

## Self-check
- Trong `web/`: `npm run typecheck` · `npx eslint src/pages src/components src/lib` · `npx vitest run src/lib/seatSelection.test.ts`

### UI check
- App under test: gốc repo `dotnet run --project src/Api`; trong `web/` `npm run dev` → http://localhost:5173/
- Steps:
  1. Dừng API, tải lại trang.
  2. Chạy lại API, bấm **Thử lại**.
  3. Bấm một phim, bấm một suất chiếu.
  4. Đăng nhập nếu được hỏi; chọn một ghế hàng A và một ghế hàng G; bấm **Giữ ghế**.
  5. Ở tab ẩn danh khác, đăng nhập tài khoản khác, mở cùng suất, chọn đúng ghế hàng A đó (trang cũ đã tải trước khi ghế bị giữ thì dùng tab thứ hai mở sẵn từ trước bước 4), bấm **Giữ ghế**.
  6. Thử chọn 9 ghế trống.
- Expected: sau 1 `Không tải được dữ liệu` và nút **Thử lại** (TC-54); sau 2 danh sách phim hiện ra; sau 4 ở `/bookings/…` thấy
  đếm ngược khoảng `10:00` và tổng `200.000 ₫` (TC-55); sau 5 `Một số ghế vừa có người giữ, vui lòng chọn lại`, ghế A bỏ chọn và hiện
  đang giữ (TC-56); sau 6 ghế thứ 9 không được chọn và hiện `Tối đa 8 ghế mỗi lần đặt` (TC-52).
